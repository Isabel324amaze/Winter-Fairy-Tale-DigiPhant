// Winter Fairy Tale environment builder - reusable prefabs (nature, props, architecture, castle).
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        static void BuildPrefabs()
        {
            // ---- nature
            BuildPine("Pine_Tall", 13f, 7, 3.4f, "M_PineFoliage", 11, 12);
            BuildPine("Pine_Mid", 9f, 6, 3.0f, "M_PineFoliage", 12, 12);
            BuildPine("Pine_Small", 5.5f, 4, 2.2f, "M_PineFoliage", 13, 11);
            BuildPine("Pine_Slender", 15f, 9, 2.4f, "M_PineFoliage", 14, 11);
            BuildPine("Pine_Frost", 10f, 6, 3.0f, "M_PineFoliageFrost", 15, 12);
            BuildPine("Pine_Pink", 8f, 5, 2.6f, "M_PineFoliagePink", 16, 12);
            BuildPine("Pine_Far", 11f, 3, 3.3f, "M_FarPine", 17, 7, true);
            BuildPine("Pine_FarFrost", 10f, 3, 3.0f, "M_PineFoliageFrost", 18, 7, true);
            BuildBlossomTree("Tree_Pink", "M_BlossomPink", 7f, 21);
            BuildBlossomTree("Tree_PinkSmall", "M_BlossomPink", 4.5f, 22);
            BuildBlossomTree("Tree_Lavender", "M_BlossomLavender", 8f, 23);
            BuildBlossomTree("Tree_Golden", "M_GoldenLeaves", 7.5f, 24);
            BuildBush("Bush_A", 31); BuildBush("Bush_B", 32);
            BuildRock("Rock_A", 41, new Vector3(1.4f, 0.8f, 1.1f));
            BuildRock("Rock_B", 42, new Vector3(0.9f, 0.7f, 0.8f));
            BuildRock("Rock_C", 43, new Vector3(2.2f, 1.1f, 1.6f));
            BuildSnowMound("SnowMound", 51);
            BuildFrostGrass("FrostGrass", 61);
            // ---- props
            BuildLamppost("Lamppost");
            BuildBench("Bench");
            BuildDecorColumn("DecorColumn");
            BuildStarTopper("StarTopper");
            BuildPlanter("Planter");
            // ---- architecture
            BuildEntranceArch("EntranceArch");
            BuildPlaza("PlazaPlatform");
            BuildBridge("ArchBridge");
            BuildCourtyard("CircleCourtyard");
            BuildPalaceHouse("PalaceHouse");
            BuildPalaceInterior("PalaceHouse_Interior");
            BuildGardenStatue("GardenStatue");
            for (int i = 0; i < 4; i++) BuildMountain("Mountain_" + (char)('A' + i), 300 + i * 7, i % 2 == 1);
            // ---- castle
            BuildCastle();
            // ---- bosses at the coaster stations
            BuildBossPrefabs();
            AssetDatabase.SaveAssets();
            Log("  prefabs: " + prefabs.Count);
        }

        // =============================================================== nature

        static void BuildPine(string name, float height, int tiers, float baseR, string foliageMat, int seed, int seg, bool far = false)
        {
            var mats3 = new[] { "M_Bark", foliageMat, "M_SnowBright" };
            if (PastelLook)
            {
                // Pastel dream forest: snow-laden white firs, plus two fantasy trees from the reference art
                if (name == "Pine_Pink")
                {
                    var mcc = new[] { "M_Bark", foliageMat, "M_PineFoliage" }; // pink beads + white beads
                    SaveLODPrefab("Nature", name, CottonCandyTreeMesh(height, baseR, seed, 2), mcc, CottonCandyTreeMesh(height, baseR, seed, 1), mcc, 0.09f, 0.006f, true);
                    return;
                }
                if (name == "Pine_Frost")
                {
                    var mo = new[] { "M_Gold", "M_PineFoliageFrost", "M_SnowBright" }; // golden trunk (crystal-leaf tree reference)
                    SaveLODPrefab("Nature", name, OpalTreeMesh(height, seed, 2), mo, OpalTreeMesh(height, seed, 1), mo, 0.09f, 0.006f, true);
                    return;
                }
                if (far) mats3 = new[] { "M_Bark", "M_FarPine", "M_SnowBright" };
                if (far)
                    SaveLODPrefab("Nature", name, CloudPineMesh(height, tiers, baseR, seed, 9, true), mats3, null, null, 0f, 0.006f, false);
                else
                    SaveLODPrefab("Nature", name, CloudPineMesh(height, tiers, baseR, seed, 20, false), mats3,
                        CloudPineMesh(height, Mathf.Max(3, (tiers + 1) / 2), baseR, seed, 10, true), mats3, 0.09f, 0.006f, true);
                return;
            }
            if (far)
                SaveLODPrefab("Nature", name, PineMesh(height, tiers, baseR, seed, seg), mats3, null, null, 0f, 0.006f, false);
            else
                SaveLODPrefab("Nature", name, PineMesh(height, tiers, baseR, seed, seg), mats3,
                    PineMesh(height, Mathf.Max(3, (tiers + 1) / 2), baseR, seed, 6), mats3, 0.09f, 0.006f, true);
        }

        static MeshBuilder PineMesh(float height, int tiers, float baseR, int seed, int seg)
        {
            var mb = new MeshBuilder(3); // 0 bark, 1 foliage, 2 snow
            var rnd = new System.Random(seed);
            float trunkH = height * 0.2f;
            float trunkR = baseR * 0.09f + 0.1f;
            mb.Lathe(0, new[] { V2(trunkR * 1.3f, -0.5f), V2(trunkR, trunkH * 0.5f), V2(trunkR * 0.55f, trunkH * 2.2f), V2(0.02f, trunkH * 3f) }, 7);

            float y0 = trunkH * 0.8f;
            float span = height - y0;
            for (int k = 0; k < tiers; k++)
            {
                float t = k / (float)tiers;
                float yb = y0 + span * t * 0.84f;
                float th = (k == tiers - 1) ? height - yb : span / tiers * 1.9f;
                float r = baseR * Mathf.Lerp(1f, 0.26f, Mathf.Pow(t, 0.9f));
                int lobes = 6 + (k % 3);
                float ph = (float)rnd.NextDouble() * 6.28f;
                int nseed = seed * 31 + k;
                float[] fw = { 0.6f, 1f, 0.45f, 0.12f, 0f };
                MeshBuilder.Disp foliage = (ring, theta, p) =>
                {
                    float w = fw[Mathf.Clamp(ring, 0, 4)];
                    float lobe = 0.5f + 0.5f * Mathf.Sin(theta * lobes + ph);
                    float nz = WNoise.Fbm(new Vector3(Mathf.Cos(theta) * 2f, p.y * 0.5f, Mathf.Sin(theta) * 2f), 2, nseed);
                    float f = 1f + w * (0.26f * (lobe - 0.5f) + 0.1f * nz);
                    p.x *= f; p.z *= f;
                    p.y -= w * th * 0.08f * lobe;
                    return p;
                };
                var prof = new[]
                {
                    V2(r * 0.5f, yb + th * 0.16f), V2(r, yb), V2(r * 0.62f, yb + th * 0.42f),
                    V2(r * 0.24f, yb + th * 0.8f), V2(0f, yb + th)
                };
                mb.Lathe(1, prof, seg, true, false, foliage);

                float[] sw = { 0.75f, 0.45f, 0.12f, 0f };
                MeshBuilder.Disp snow = (ring, theta, p) =>
                {
                    float w = sw[Mathf.Clamp(ring, 0, 3)];
                    float lobe = 0.5f + 0.5f * Mathf.Sin(theta * lobes + ph);
                    float nz = WNoise.Fbm(new Vector3(Mathf.Cos(theta) * 2f, p.y * 0.5f, Mathf.Sin(theta) * 2f), 2, nseed);
                    float f = 1f + w * (0.26f * (lobe - 0.5f) + 0.1f * nz);
                    p.x *= f; p.z *= f;
                    p.y -= w * th * 0.08f * lobe;
                    if (ring == 0) p.y -= th * 0.05f * (0.5f + 0.5f * Mathf.Sin(theta * lobes * 2f + ph * 1.7f));
                    return p;
                };
                var sprof = new[]
                {
                    V2(r * 0.83f * 1.06f, yb + th * 0.19f + th * 0.035f), V2(r * 0.62f * 1.06f, yb + th * 0.42f + th * 0.035f),
                    V2(r * 0.24f * 1.06f, yb + th * 0.8f + th * 0.035f), V2(0f, yb + th + th * 0.04f)
                };
                mb.Lathe(2, sprof, seg, false, false, snow);
            }
            return mb;
        }

        /// <summary>Pastel fir: stacked soft, pillowy snow tiers with scalloped, drooping lobes and small billows
        /// (a snow-laden tree from a winter painting / cotton candy). Smooth lathe surfaces, so it stays low-poly.</summary>
        static MeshBuilder CloudPineMesh(float height, int tiers, float baseR, int seed, int seg, bool sparse)
        {
            var mb = new MeshBuilder(3); // 0 bark, 1 foliage, 2 bright snow tuft
            var rnd = new System.Random(seed);
            float trunkH = height * 0.2f;
            float trunkR = baseR * 0.09f + 0.1f;
            mb.Lathe(0, new[] { V2(trunkR * 1.3f, -0.5f), V2(trunkR, trunkH * 0.5f), V2(trunkR * 0.55f, trunkH * 2.2f), V2(0.02f, trunkH * 3f) }, sparse ? 5 : 7);
            float y0 = trunkH * 0.8f, span = height - y0;
            float[] fw = { 0.2f, 0.8f, 1f, 0.8f, 0.45f, 0.18f, 0.05f, 0f };
            for (int k = 0; k < tiers; k++)
            {
                float t = k / (float)tiers;
                float yb = y0 + span * t * 0.86f;
                bool top = k == tiers - 1;
                float th = top ? height - yb : span / tiers * 1.75f;
                float r = baseR * Mathf.Lerp(1f, 0.28f, Mathf.Pow(t, 0.85f));
                int lobes = 5 + (k % 3);
                float ph = (float)rnd.NextDouble() * 6.28f;
                int nseed = seed * 31 + k;
                MeshBuilder.Disp puff = (ring, theta, p) =>
                {
                    float w = fw[Mathf.Clamp(ring, 0, fw.Length - 1)];
                    float lobe = 0.5f + 0.5f * Mathf.Sin(theta * lobes + ph);
                    float billow = 0.5f + 0.5f * Mathf.Sin(theta * lobes * 3f + ph * 1.7f + ring * 0.9f);
                    float nz = WNoise.Fbm(new Vector3(Mathf.Cos(theta) * 2f, p.y * 0.4f, Mathf.Sin(theta) * 2f), 2, nseed);
                    float f = 1f + w * (0.22f * (lobe - 0.5f) + 0.1f * (billow - 0.5f) + 0.06f * nz);
                    p.x *= f; p.z *= f;
                    p.y -= w * th * 0.14f * lobe; // heavy snow lobes droop at their tips
                    return p;
                };
                // drooping skirt: the outer edge hangs lowest, then a soft rounded shoulder (snow-laden branch layer)
                var prof = new List<Vector2>
                {
                    V2(r * 0.2f, yb + th * 0.30f), V2(r * 0.85f, yb + th * 0.02f), V2(r, yb + th * 0.10f), V2(r * 0.8f, yb + th * 0.32f),
                    V2(r * 0.5f, yb + th * 0.52f), V2(r * 0.22f, yb + th * 0.70f)
                };
                if (top) { prof.Add(V2(r * 0.16f, height - th * 0.12f)); prof.Add(V2(0f, height - th * 0.02f)); }
                else prof.Add(V2(0f, yb + th * 0.78f));
                mb.Lathe(1, prof, seg, false, false, puff);
            }
            return mb;
        }

        static void BuildBlossomTree(string name, string leafMat, float h, int seed)
        {
            if (PastelLook)
            {
                // crystal tree: cotton-candy crown with glitter and a few clear crystals hanging underneath
                var mc = new[] { "M_Bark", leafMat, "M_SnowBright", "M_CrystalDrop" };
                SaveLODPrefab("Nature", name, BlossomMesh(h, seed, 2, 8, true), mc, BlossomMesh(h, seed, 1, 5, false), mc, 0.12f, 0.007f, true);
                return;
            }
            var m = new[] { "M_Bark", leafMat, "M_SnowBright" };
            SaveLODPrefab("Nature", name, BlossomMesh(h, seed, 2, 8), m, BlossomMesh(h, seed, 1, 5), m, 0.12f, 0.007f, true);
        }

        /// <summary>Cotton-candy tree (reference: rows of fluffy pastel trees with dense bead-like crowns on forked
        /// pink trunks): a pearl trunk splitting into a Y fork, and a round crown made of many soft beads on an
        /// ellipsoid shell around a core (pink beads with white ones mixed in).</summary>
        static MeshBuilder CottonCandyTreeMesh(float h, float baseR, int seed, int detail)
        {
            var mb = new MeshBuilder(3); // bark, pink beads, white beads
            var rnd = new System.Random(seed * 3 + detail);
            float tr = h * 0.032f + 0.1f;
            mb.Lathe(0, new[] { V2(tr * 1.6f, -0.4f), V2(tr * 1.1f, h * 0.1f), V2(tr, h * 0.24f), V2(tr * 0.8f, h * 0.3f), V2(0.02f, h * 0.33f) }, detail > 1 ? 8 : 5);
            float a0 = (float)rnd.NextDouble() * 6.28f;
            for (int b = 0; b < 2; b++)
            {
                float a = a0 + b * Mathf.PI;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                mb.Tube(0, new List<Vector3> { new Vector3(0, h * 0.26f, 0), d * h * 0.06f + Vector3.up * h * 0.4f, d * h * 0.1f + Vector3.up * h * 0.55f }, tr * 0.62f, detail > 1 ? 6 : 4);
            }
            float W = baseR * 1.05f;
            Vector3 cc = new Vector3(0f, h * 0.72f, 0f), shell = new Vector3(W * 0.85f, W * 0.7f, W * 0.85f);
            mb.Sphere(1, cc, shell * 0.82f, 1, 0.08f, 1.6f, seed * 13);
            int beads = detail > 1 ? 30 : 14;
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < beads; i++)
            {
                float yy = 1f - (i + 0.5f) / beads * 2f;          // Fibonacci sphere
                float rr = Mathf.Sqrt(Mathf.Max(0f, 1f - yy * yy));
                float th = i * golden + a0;
                Vector3 dir = new Vector3(Mathf.Cos(th) * rr, yy, Mathf.Sin(th) * rr);
                float br = W * (0.2f + 0.08f * (float)rnd.NextDouble()) * (detail > 1 ? 1f : 1.35f);
                Vector3 c = cc + Vector3.Scale(dir, shell) * 0.9f;
                mb.Sphere(i % 3 == 2 ? 2 : 1, c, new Vector3(br, br * 0.92f, br), 1, 0.06f, 2f, seed * 17 + i);
            }
            return mb;
        }

        /// <summary>Opal tree (references: iridescent layered "cloud plate" canopy, crystal-leaf tree with a golden
        /// trunk): a curving golden trunk with short limbs holding three layers of flat cloud-cluster plates
        /// (each plate = a few overlapping flattened puffs, so the outline is scalloped), plus a crown plate.</summary>
        static MeshBuilder OpalTreeMesh(float h, int seed, int detail)
        {
            var mb = new MeshBuilder(3); // golden trunk, opal plates, (unused)
            var rnd = new System.Random(seed * 5 + detail);
            float tr = h * 0.028f + 0.1f;
            var trunk = new List<Vector3> { new Vector3(0, -0.4f, 0), new Vector3(0.18f, h * 0.25f, 0.05f), new Vector3(-0.12f, h * 0.5f, -0.05f), new Vector3(0f, h * 0.8f, 0f) };
            mb.Tube(0, trunk, tr, detail > 1 ? 8 : 5);
            mb.Lathe(0, new[] { V2(tr * 2.2f, -0.3f), V2(tr * 1.4f, 0.25f), V2(tr, 0.8f) }, detail > 1 ? 8 : 5);
            float[] ly = { 0.55f, 0.68f, 0.80f }, lr = { 0.30f, 0.24f, 0.16f };
            int[] ln = { 3, 3, 2 };
            var plates = new List<Vector4>();
            for (int L = 0; L < 3; L++)
            {
                float ph = (float)rnd.NextDouble() * 6.28f;
                for (int k = 0; k < ln[L]; k++)
                {
                    float a = ph + k * Mathf.PI * 2f / ln[L];
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float w = h * lr[L] * (0.85f + 0.3f * (float)rnd.NextDouble());
                    Vector3 c = d * w * 0.75f + Vector3.up * h * ly[L];
                    mb.Tube(0, new List<Vector3> { new Vector3(0, c.y - h * 0.09f, 0), d * w * 0.4f + Vector3.up * (c.y - h * 0.03f), c }, tr * 0.42f, detail > 1 ? 5 : 4);
                    plates.Add(new Vector4(c.x, c.y, c.z, w));
                }
            }
            plates.Add(new Vector4(0f, h * 0.88f, 0f, h * 0.17f));
            for (int i = 0; i < plates.Count; i++)
            {
                var p = plates[i];
                Vector3 c = new Vector3(p.x, p.y, p.z);
                int puffs = detail > 1 ? 4 : 1;
                for (int j = 0; j < puffs; j++)
                {
                    float a = (float)rnd.NextDouble() * 6.28f;
                    float off = puffs > 1 ? p.w * 0.45f : 0f;
                    float rr = p.w * (puffs > 1 ? 0.55f + 0.2f * (float)rnd.NextDouble() : 0.95f);
                    Vector3 pc = c + new Vector3(Mathf.Cos(a) * off, ((float)rnd.NextDouble() - 0.5f) * p.w * 0.08f, Mathf.Sin(a) * off);
                    mb.Sphere(1, pc, new Vector3(rr, rr * 0.32f, rr), 1, 0.18f, 2.2f, seed * 23 + i * 7 + j);
                }
            }
            return mb;
        }

        static MeshBuilder BlossomMesh(float h, int seed, int detail, int trunkSeg, bool crystals = false)
        {
            var mb = new MeshBuilder(PastelLook ? 4 : 3); // bark, leaves, snow (+ hanging crystals in the pastel look)
            var rnd = new System.Random(seed);
            float tr = h * 0.045f + 0.08f;
            mb.Lathe(0, new[] { V2(tr * 1.5f, -0.4f), V2(tr, h * 0.15f), V2(tr * 0.8f, h * 0.45f), V2(tr * 0.4f, h * 0.62f), V2(0.02f, h * 0.7f) }, trunkSeg);
            int branches = 3;
            for (int b = 0; b < branches; b++)
            {
                float a = b * Mathf.PI * 2f / branches + (float)rnd.NextDouble();
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var pts = new List<Vector3> { new Vector3(0, h * 0.38f, 0), dir * h * 0.12f + Vector3.up * h * 0.5f, dir * h * 0.22f + Vector3.up * h * 0.62f };
                mb.Tube(0, pts, tr * 0.38f, 5);
            }
            int puffs = 6 + rnd.Next(3);
            var centers = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i < puffs; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float d = (i == 0) ? 0f : h * (0.12f + 0.12f * (float)rnd.NextDouble());
                float y = h * (0.66f + 0.18f * (float)rnd.NextDouble()) + (i == 0 ? h * 0.08f : 0f);
                float rr = h * (0.17f + 0.08f * (float)rnd.NextDouble());
                var c = new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d);
                centers.Add(c); radii.Add(rr);
                mb.Sphere(1, c, new Vector3(rr, rr * 0.85f, rr), detail, 0.14f, 1.6f, seed * 7 + i);
            }
            for (int i = 0; i < puffs; i++)
            {
                if (centers[i].y < h * 0.72f || PastelLook) continue; // pastel crowns stay clean cotton candy
                float rr = radii[i];
                mb.Sphere(2, centers[i] + Vector3.up * rr * 0.6f, new Vector3(rr * 0.78f, rr * 0.36f, rr * 0.78f), detail - 1, 0.12f, 1.8f, seed * 11 + i);
            }
            if (crystals)
            {
                // clear crystal drops hanging on fine threads below the crown (reference: crystal-hung fairy trees)
                for (int i = 1; i < puffs; i++)
                {
                    Vector3 c = centers[i];
                    float rr = radii[i];
                    Vector3 hang = new Vector3(c.x * 1.15f, c.y - rr * 0.8f, c.z * 1.15f);
                    for (int q = 0; q < 2; q++)
                    {
                        Vector3 hp = hang + new Vector3(Mathf.Cos(i * 2.1f + q * 3f), 0f, Mathf.Sin(i * 2.1f + q * 3f)) * rr * 0.35f * q;
                        float len = 0.5f + 0.5f * (float)rnd.NextDouble();
                        mb.Tube(0, new List<Vector3> { hp + Vector3.up * 0.3f, hp - Vector3.up * len }, 0.014f, 3);
                        mb.Push(hp - Vector3.up * (len + 0.42f), Quaternion.Euler(0f, i * 37f + q * 20f, 0f), Vector3.one);
                        mb.LatheHard(3, new[] { V2(0f, -0.55f), V2(0.15f, -0.14f), V2(0.15f, 0.16f), V2(0f, 0.42f) }, 6);
                        mb.Pop();
                    }
                }
            }
            return mb;
        }

        static void BuildBush(string name, int seed)
        {
            var mb = new MeshBuilder(2);
            var rnd = new System.Random(seed);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f + (float)rnd.NextDouble();
                float d = i == 0 ? 0f : 0.55f;
                float rr = 0.55f + 0.35f * (float)rnd.NextDouble();
                var c = new Vector3(Mathf.Cos(a) * d, rr * 0.55f, Mathf.Sin(a) * d);
                mb.Sphere(0, c, new Vector3(rr, rr * 0.78f, rr), 1, 0.16f, 1.8f, seed + i);
                mb.Sphere(1, c + Vector3.up * rr * 0.5f, new Vector3(rr * 0.75f, rr * 0.32f, rr * 0.75f), 1, 0.12f, 2f, seed + 20 + i);
            }
            SaveLODPrefab("Nature", name, mb, new[] { "M_Bush", "M_SnowBright" }, null, null, 0f, 0.02f, true);
        }

        static void BuildRock(string name, int seed, Vector3 radii)
        {
            var mb = new MeshBuilder(2);
            mb.Sphere(0, new Vector3(0, radii.y * 0.35f, 0), radii, 2, 0.22f, 1.1f, seed);
            mb.Sphere(1, new Vector3(0, radii.y * 0.95f, 0), new Vector3(radii.x * 0.82f, radii.y * 0.38f, radii.z * 0.82f), 1, 0.15f, 1.4f, seed + 5);
            SaveLODPrefab("Nature", name, mb, new[] { "M_Rock", "M_SnowBright" }, null, null, 0f, 0.015f, true);
        }

        static void BuildSnowMound(string name, int seed)
        {
            var mb = new MeshBuilder(1);
            mb.Sphere(0, new Vector3(0, -0.3f, 0), new Vector3(3f, 1.1f, 2.4f), 2, 0.15f, 0.9f, seed);
            SaveLODPrefab("Nature", name, mb, new[] { "M_Snow" }, null, null, 0f, 0.02f, false);
        }

        static void BuildFrostGrass(string name, int seed)
        {
            var mb = new MeshBuilder(1);
            var rnd = new System.Random(seed);
            for (int i = 0; i < 11; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float d = (float)rnd.NextDouble() * 0.35f;
                float hh = 0.45f + 0.5f * (float)rnd.NextDouble();
                var rot = Quaternion.Euler((float)(rnd.NextDouble() * 30 - 15), (float)rnd.NextDouble() * 360f, (float)(rnd.NextDouble() * 30 - 15));
                mb.Push(new Vector3(Mathf.Cos(a) * d, -0.05f, Mathf.Sin(a) * d), rot, Vector3.one);
                mb.Lathe(0, new[] { V2(0.045f, 0f), V2(0.025f, hh * 0.6f), V2(0f, hh) }, 4);
                mb.Pop();
            }
            SaveLODPrefab("Nature", name, mb, new[] { "M_FrostGrass" }, null, null, 0f, 0.03f, false);
        }

        // =============================================================== props

        static void BuildLamppost(string name)
        {
            var mb = new MeshBuilder(3); // stone, gold, glow
            mb.LatheHard(0, new[] { V2(0.36f, -0.2f), V2(0.36f, 0.25f), V2(0.24f, 0.38f), V2(0.2f, 0.62f) }, 14, false, true);
            mb.Lathe(0, new[] { V2(0.1f, 0.6f), V2(0.085f, 2.0f), V2(0.07f, 3.25f) }, 10);
            mb.Lathe(1, new[] { V2(0.13f, 1.15f), V2(0.15f, 1.22f), V2(0.13f, 1.3f) }, 10);
            mb.Lathe(1, new[] { V2(0.18f, 3.2f), V2(0.22f, 3.27f) }, 10, true, true);
            mb.Lathe(2, new[] { V2(0.12f, 3.27f), V2(0.21f, 3.4f), V2(0.24f, 3.62f), V2(0.19f, 3.85f), V2(0.08f, 3.92f) }, 12, false, true);
            mb.Lathe(1, new[] { V2(0.32f, 3.9f), V2(0.18f, 4.02f), V2(0.05f, 4.28f), V2(0f, 4.3f) }, 12, true);
            mb.Sphere(1, new Vector3(0, 4.38f, 0), Vector3.one * 0.08f, 1);
            SaveMeshPrefab("Props", name, mb, "M_StoneLavender", "M_Gold", "M_GlowWarm");
        }

        static void BuildBench(string name)
        {
            var mb = new MeshBuilder(3); // wood, snow, gold
            for (int i = 0; i < 3; i++) mb.Box(0, new Vector3(0, 0.46f, -0.18f + i * 0.18f), new Vector3(1.8f, 0.06f, 0.15f));
            for (int i = 0; i < 2; i++) mb.Box(0, new Vector3(0, 0.66f + i * 0.2f, 0.33f), new Vector3(1.8f, 0.12f, 0.05f));
            foreach (float x in new[] { -0.78f, 0.78f })
            {
                mb.Box(2, new Vector3(x, 0.22f, -0.15f), new Vector3(0.06f, 0.46f, 0.06f));
                mb.Box(2, new Vector3(x, 0.45f, 0.3f), new Vector3(0.06f, 0.9f, 0.06f));
                mb.Box(2, new Vector3(x, 0.52f, 0.08f), new Vector3(0.05f, 0.05f, 0.5f));
            }
            mb.Sphere(1, new Vector3(0, 0.5f, 0), new Vector3(0.85f, 0.05f, 0.24f), 1, 0.2f, 2f, 3);
            SaveMeshPrefab("Props", name, mb, "M_Wood", "M_SnowBright", "M_Gold");
        }

        static void BuildDecorColumn(string name)
        {
            var mb = new MeshBuilder(5); // cream, lavender, gold, glow, snow
            mb.LatheHard(0, new[] { V2(0.72f, -0.3f), V2(0.72f, 0.3f), V2(0.56f, 0.42f), V2(0.46f, 0.55f) }, 20, false, true);
            MeshBuilder.Disp flutes = (ring, th, p) =>
            {
                float f = 1f + 0.05f * Mathf.Cos(th * 12f);
                p.x *= f; p.z *= f; return p;
            };
            mb.Lathe(1, new[] { V2(0.38f, 0.55f), V2(0.35f, 3f), V2(0.32f, 5.2f) }, 36, false, false, flutes);
            mb.Lathe(2, new[] { V2(0.4f, 1.2f), V2(0.42f, 1.3f), V2(0.4f, 1.4f) }, 20);
            mb.LatheHard(0, new[] { V2(0.33f, 5.2f), V2(0.56f, 5.5f), V2(0.62f, 5.55f), V2(0.62f, 5.75f) }, 20, false, true);
            mb.Sphere(4, new Vector3(0, 5.8f, 0), new Vector3(0.6f, 0.13f, 0.6f), 2, 0.1f, 2f, 7);
            mb.Lathe(2, new[] { V2(0.16f, 5.82f), V2(0.2f, 5.95f) }, 12, true, true);
            mb.Sphere(2, new Vector3(0, 6.2f, 0), Vector3.one * 0.3f, 2);
            mb.Star(3, new Vector3(0, 6.85f, 0), Vector3.right, Vector3.up, Vector3.forward, 4, 0.42f, 0.1f, 0.08f);
            SaveMeshPrefab("Props", name, mb, "M_StoneCream", "M_StoneLavender", "M_Gold", "M_GlowStar", "M_SnowBright");
        }

        static void BuildStarTopper(string name)
        {
            var mb = new MeshBuilder(2); // star glow, gold
            mb.Star(0, Vector3.zero, Vector3.right, Vector3.up, Vector3.forward, 4, 2.4f, 0.45f, 0.35f);
            mb.Star(0, Vector3.zero, Vector3.forward, Vector3.up, Vector3.right, 4, 1.7f, 0.4f, 0.3f);
            mb.Sphere(1, new Vector3(0, -2.6f, 0), Vector3.one * 0.45f, 2);
            mb.Lathe(1, new[] { V2(0.12f, -4.2f), V2(0.08f, -2.5f) }, 8);
            SaveMeshPrefab("Props", name, mb, "M_GlowStar", "M_Gold");
        }

        static void BuildPlanter(string name)
        {
            var mb = new MeshBuilder(2);
            mb.LatheHard(0, new[] { V2(0.7f, 0f), V2(0.85f, 0.1f), V2(0.95f, 0.55f), V2(1.05f, 0.62f), V2(1.05f, 0.75f), V2(0.9f, 0.75f) }, 18, false, false);
            mb.Lathe(1, new[] { V2(0.92f, 0.7f), V2(0f, 0.82f) }, 18);
            SaveMeshPrefab("Props", name, mb, "M_StonePink", "M_Snow");
        }

        // =============================================================== architecture

        /// <summary>Catenary string lights. bulbSub glow, wireSub wire.</summary>
        static void StringLights(MeshBuilder mb, int bulbSub, int wireSub, Vector3 a, Vector3 b, float sag, float spacing = 1.1f, float bulbR = 0.09f)
        {
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / spacing));
            var pts = new List<Vector3>();
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t);
                pts.Add(p);
                if (i > 0 && i < n) mb.Sphere(bulbSub, p + Vector3.down * bulbR, Vector3.one * bulbR, 0);
            }
            if (wireSub >= 0) mb.Tube(wireSub, pts, 0.028f, 4); // thick enough not to break up into dashes at a distance
        }

        static void BuildEntranceArch(string name)
        {
            var mb = new MeshBuilder(5); // cream, lavender, gold, glow, snow
            float half = 7.2f, pillarH = 5.6f;
            foreach (float x in new[] { -half, half })
            {
                mb.Push(new Vector3(x, 0, 0), Quaternion.identity, Vector3.one);
                mb.LatheHard(0, new[] { V2(1.05f, -0.6f), V2(1.05f, 0.5f), V2(0.82f, 0.7f), V2(0.72f, 0.9f) }, 20, false, true);
                MeshBuilder.Disp fl = (ring, th, p) => { float f = 1f + 0.045f * Mathf.Cos(th * 14f); p.x *= f; p.z *= f; return p; };
                mb.Lathe(1, new[] { V2(0.66f, 0.9f), V2(0.6f, pillarH - 0.3f) }, 40, false, false, fl);
                mb.LatheHard(0, new[] { V2(0.62f, pillarH - 0.3f), V2(0.9f, pillarH), V2(0.9f, pillarH + 0.3f) }, 20, false, true);
                mb.Lathe(2, new[] { V2(0.68f, 1.6f), V2(0.7f, 1.75f), V2(0.68f, 1.9f) }, 20);
                mb.Pop();
            }
            // arch band (semicircle), rectangular section
            int segs = 40;
            float rIn = half - 0.5f, rOut = half + 0.55f, zf = -0.55f, zb = 0.55f, cy = pillarH + 0.3f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = Mathf.PI * i / segs, a1 = Mathf.PI * (i + 1) / segs;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0), d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0);
                Vector3 c = new Vector3(0, cy, 0);
                Vector3 i0 = c + d0 * rIn, i1 = c + d1 * rIn, o0 = c + d0 * rOut, o1 = c + d1 * rOut;
                Vector3 F = new Vector3(0, 0, zf), B = new Vector3(0, 0, zb);
                mb.QuadFacing(1, i0 + F, o0 + F, o1 + F, i1 + F, Vector3.back);
                mb.QuadFacing(1, i0 + B, o0 + B, o1 + B, i1 + B, Vector3.forward);
                Vector3 dm = (d0 + d1).normalized;
                mb.QuadFacing(1, o0 + F, o0 + B, o1 + B, o1 + F, dm);
                mb.QuadFacing(1, i0 + F, i0 + B, i1 + B, i1 + F, -dm);
            }
            // gold trims + snow on top of arch
            var trimF = new List<Vector3>(); var trimB = new List<Vector3>(); var lights = new List<Vector3>(); var snow = new List<Vector3>();
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.PI * i / segs;
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                trimF.Add(new Vector3(0, cy, zf - 0.02f) + d * (rOut + 0.02f));
                trimB.Add(new Vector3(0, cy, zb + 0.02f) + d * (rOut + 0.02f));
                lights.Add(new Vector3(0, cy, zf - 0.18f) + d * (rIn + 0.15f));
                snow.Add(new Vector3(0, cy, 0) + d * (rOut + 0.05f));
            }
            mb.Tube(2, trimF, 0.08f, 6);
            mb.Tube(2, trimB, 0.08f, 6);
            for (int i = 1; i < lights.Count - 1; i += 1) mb.Sphere(3, lights[i], Vector3.one * 0.1f, 0);
            for (int i = 4; i < snow.Count - 4; i += 3) mb.Sphere(4, snow[i], new Vector3(0.6f, 0.22f, 0.62f), 1, 0.2f, 2f, i);
            // keystone + star
            mb.Box(2, new Vector3(0, cy + rOut - 0.1f, 0), new Vector3(0.7f, 0.9f, 1.25f));
            mb.Star(3, new Vector3(0, cy + rOut + 1.5f, 0), Vector3.right, Vector3.up, Vector3.forward, 4, 1.25f, 0.28f, 0.22f);
            mb.Star(3, new Vector3(0, cy + rOut + 1.5f, 0), Vector3.forward, Vector3.up, Vector3.right, 4, 0.9f, 0.25f, 0.2f);
            // pillar finials
            foreach (float x in new[] { -half, half })
            {
                mb.Sphere(2, new Vector3(x, pillarH + 0.75f, 0), Vector3.one * 0.38f, 2);
                mb.Sphere(4, new Vector3(x, pillarH + 0.32f, 0), new Vector3(0.95f, 0.14f, 0.95f), 2, 0.12f, 2f, 9);
            }
            SaveMeshPrefab("Architecture", name, mb, "M_StoneCream", "M_StoneLavender", "M_Gold", "M_GlowWarm", "M_SnowBright");
        }

        static void BuildPlaza(string name)
        {
            var mb = new MeshBuilder(4); // pink, lavender, cream, gold
            int seg = 72;
            mb.LatheHard(2, new[] { V2(23.6f, -1.6f), V2(23.6f, -0.55f), V2(22.7f, -0.55f), V2(22.7f, 0f), V2(21.9f, 0f) }, seg);
            mb.Lathe(0, new[] { V2(21.9f, 0f), V2(0f, 0f) }, seg);
            mb.Lathe(1, new[] { V2(9.6f, 0.02f), V2(8.6f, 0.02f) }, seg);
            mb.Lathe(1, new[] { V2(16.2f, 0.02f), V2(15.8f, 0.02f) }, seg);
            mb.Lathe(3, new[] { V2(3.3f, 0.025f), V2(3.0f, 0.025f) }, 40);
            // 8-point star inlay
            var outline = new List<Vector3>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                float r = i % 2 == 0 ? 7.5f : 3.2f;
                outline.Add(new Vector3(Mathf.Cos(a) * r, 0.022f, Mathf.Sin(a) * r));
            }
            mb.Fan(1, new Vector3(0, 0.022f, 0), outline, Vector3.up);
            SaveMeshPrefab("Architecture", name, mb, "M_StonePink", "M_StoneLavender", "M_StoneCream", "M_Gold");
        }

        /// <summary>
        /// Three-storey European palace-style house (coaster start). Origin = ground centre, front faces +Z.
        /// Footprint 15 x 11 m plus corner turrets; roof dome star at ~22 m.
        /// </summary>
        static void BuildPalaceHouse(string name)
        {
            SaveMeshPrefab("Architecture", name, MakePalaceHouse(), "M_StonePink", "M_StoneCream", "M_CastleWall", "M_RoofLavender", "M_RoofPink",
                "M_Gold", "M_GlowWindow", "M_Door", "M_SnowBright", "M_GlowWarm", "M_Wire");
        }

        static MeshBuilder MakePalaceHouse()
        {
            // pink stone, cream, wall, roof lavender, roof pink, gold, window glow, door, snow, warm glow, wire
            var mb = new MeshBuilder(11);
            // two-storey villa (the interior is built to the same dimensions in WFT_Builder_Interior.cs)
            const float W = HouseW, D = HouseD, base0 = HouseBase, f1 = HouseF1, f2 = HouseF2;
            float y1 = base0 + f1, y3 = y1 + f2; // top of ground floor, top of walls
            float hw = W * 0.5f, hd = D * 0.5f;
            // plinth, ground floor (rusticated pink), upper floors (cream wall). The walls are hollow rings (0.35 m thick)
            // and the bands are perimeter rings, so nothing cuts through the rooms of PalaceHouse_Interior.
            mb.Box(1, new Vector3(0, base0 * 0.5f - 0.3f, 0), new Vector3(W + 1.0f, base0 + 0.6f, D + 1.0f));
            float doorGap = 6.8f * 0.5f - (InWallT - 0.02f);                // open into the entrance pavilion (vestibule)
            // the coaster starts at the foot of the stairs and leaves through the front door (pavilion, see below)
            RingBox(mb, 0, base0 + f1 * 0.5f, f1, W, D, InWallT - 0.02f, doorGap);   // 2 cm behind the interior walls (no z-fighting)
            for (int k = 1; k < 4; k++) RingBox(mb, 1, base0 + k * f1 / 4f, 0.12f, W + 0.12f, D + 0.12f, 0.26f, doorGap); // rustication grooves
            RingBox(mb, 2, y1 + f2 * 0.5f, f2, W, D, InWallT - 0.02f);
            // string course + cornice
            RingBox(mb, 1, y1 + 0.15f, 0.35f, W + 0.5f, D + 0.5f, 0.55f);
            RingBox(mb, 5, y1 + 0.36f, 0.07f, W + 0.56f, D + 0.56f, 0.6f);
            mb.Box(1, new Vector3(0, y3 + 0.25f, 0), new Vector3(W + 1.0f, 0.5f, D + 1.0f));
            mb.Box(5, new Vector3(0, y3 + 0.05f, 0), new Vector3(W + 1.06f, 0.08f, D + 1.06f));
            // mansard roof (lavender) with snow on the flat top
            float r0 = y3 + 0.5f, r1 = r0 + 3.4f, inset = 2.0f;
            Vector3[] lo = { new Vector3(-hw + 0.2f, r0, -hd + 0.2f), new Vector3(hw - 0.2f, r0, -hd + 0.2f), new Vector3(hw - 0.2f, r0, hd - 0.2f), new Vector3(-hw + 0.2f, r0, hd - 0.2f) };
            Vector3[] hi = { new Vector3(-hw + inset, r1, -hd + inset), new Vector3(hw - inset, r1, -hd + inset), new Vector3(hw - inset, r1, hd - inset), new Vector3(-hw + inset, r1, hd - inset) };
            for (int k = 0; k < 4; k++)
            {
                int k1 = (k + 1) % 4;
                Vector3 mid = (lo[k] + lo[k1]) * 0.5f;
                Vector3 nOut = new Vector3(mid.x, 0f, mid.z).normalized + Vector3.up * 0.6f;
                mb.QuadFacing(3, lo[k], lo[k1], hi[k1], hi[k], nOut);
            }
            mb.QuadFacing(8, hi[0] + Vector3.up * 0.05f, hi[1] + Vector3.up * 0.05f, hi[2] + Vector3.up * 0.05f, hi[3] + Vector3.up * 0.05f, Vector3.up);
            // round dormer windows on the mansard
            foreach (float x in new[] { -4f, 4f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 n = new Vector3(0, 0.5f, sz).normalized;
                    Vector3 c = new Vector3(x, r0 + 1.6f, sz * (hd - 0.2f - (inset - 0.2f) * (1.6f / 3.4f)) + sz * 0.06f);
                    var ring = new List<Vector3>();
                    for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f; ring.Add(c + Vector3.right * Mathf.Cos(a) * 0.55f + Vector3.Cross(n, Vector3.right).normalized * Mathf.Sin(a) * 0.55f * sz); }
                    mb.Fan(6, c, ring, n);
                }
            // windows: arched glow panes with gold sills on all four facades
            Action<Vector3, Vector3, Vector3, float, float> window = (basePos, right, normal, w, h) =>
            {
                mb.ArchPatch(6, basePos + normal * 0.1f, right, Vector3.up, normal, w, h, 8);
                mb.Push(Matrix4x4.TRS(basePos + normal * 0.16f - Vector3.up * 0.08f, Quaternion.LookRotation(normal), Vector3.one));
                mb.Box(5, Vector3.zero, new Vector3(w + 0.3f, 0.1f, 0.22f));
                mb.Pop();
            };
            float[] fy = { base0 + 1.2f, y1 + 1.0f };
            float[] wh = { 2.5f, 2.4f };
            for (int fl = 0; fl < fy.Length; fl++)
            {
                foreach (float x in new[] { -5.0f, -3.6f, 3.6f, 5.0f })
                    window(new Vector3(x, fy[fl], hd), Vector3.right, Vector3.forward, 1.0f, wh[fl]);
                foreach (float x in new[] { -4.8f, -2.4f, 0f, 2.4f, 4.8f })
                    window(new Vector3(x, fy[fl], -hd), Vector3.left, Vector3.back, 1.0f, wh[fl]);
                foreach (float z in new[] { -2.6f, 0f, 2.6f })
                {
                    window(new Vector3(hw, fy[fl], z), Vector3.back, Vector3.right, 1.0f, wh[fl]);
                    window(new Vector3(-hw, fy[fl], z), Vector3.forward, Vector3.left, 1.0f, wh[fl]);
                }
            }
            // front pavilion: projecting bay, pediment, dome with star
            float pw = 6.8f, pd = 1.3f, ph = y3 + 1.4f;
            // pavilion walls (front + sides; hollow so the entrance vestibule inside stays open). The front wall has the
            // open front door (HouseDoorHalf x HouseDoorTop, no door leaf): the coaster drives out through it.
            float pt = InWallT - 0.02f, dh = HouseDoorHalf, zf = hd + pd - pt * 0.5f;
            foreach (float sx in new[] { -1f, 1f })
                mb.Box(2, new Vector3(sx * (pw * 0.5f + dh) * 0.5f, base0 + (ph - base0) * 0.5f, zf), new Vector3(pw * 0.5f - dh, ph - base0, pt));
            mb.Box(2, new Vector3(0, (HouseDoorTop + ph) * 0.5f, zf), new Vector3(dh * 2f, ph - HouseDoorTop, pt));
            {
                // cream pilasters and lintel with a gold frame around the doorway (the lintel stays under the balcony, 4.8 m)
                float zo = hd + pd + 0.06f;
                // Gilded fanlight, pearl keystone and a pair of carved sunbursts above the open leaves.
            float face = hd + pd + .29f;
            var fan = new List<Vector3>();
            Vector3 sill = new Vector3(0, HouseDoorTop + .27f, face);
            for (int i = 0; i <= 32; i++)
            {
                float angle = Mathf.PI*i/32f;
                Vector3 v = sill + new Vector3(Mathf.Cos(angle)*(dh+.25f), Mathf.Sin(angle)*.94f, 0);
                fan.Add(v);
                if (i%4==0 && i>0 && i<32) mb.Tube(5,new List<Vector3>{sill,v},.035f,8);
            }
            mb.Tube(5,fan,.080f,10);
            mb.Star(9,sill+Vector3.forward*.08f,Vector3.right,Vector3.up,Vector3.forward,8,.33f,.14f,.08f);
            foreach (float sign in new[]{-1f,1f})
            {
                Vector3 pillar = new Vector3(sign*(dh+.28f),base0,face);
                for(int k=0;k<3;k++) mb.Box(5,pillar+Vector3.up*(.24f+1.66f*k),new Vector3(.54f,.075f,.36f));
                mb.Star(5,pillar+Vector3.up*2.86f,Vector3.right,Vector3.up,Vector3.forward,8,.27f,.10f,.07f);
            }
            foreach (float sx in new[] { -1f, 1f }) mb.Box(1, new Vector3(sx * (dh + 0.14f), (base0 + HouseDoorTop) * 0.5f, zo), new Vector3(0.28f, HouseDoorTop - base0, 0.24f));
                mb.Box(1, new Vector3(0, HouseDoorTop + 0.12f, zo), new Vector3(dh * 2f + 0.7f, 0.24f, 0.28f));
                mb.Tube(5, new List<Vector3> { new Vector3(-dh, base0, zo + 0.13f), new Vector3(-dh, HouseDoorTop, zo + 0.13f), new Vector3(dh, HouseDoorTop, zo + 0.13f), new Vector3(dh, base0, zo + 0.13f) }, 0.06f, 6);
            }
            foreach (float sx in new[] { -1f, 1f })
                mb.Box(2, new Vector3(sx * (pw * 0.5f - pt * 0.5f), base0 + (ph - base0) * 0.5f, hd + (pd - pt) * 0.5f), new Vector3(pt, ph - base0, pd - pt));
            mb.Box(2, new Vector3(0, ph - 0.15f, hd + pd * 0.5f), new Vector3(pw, 0.3f, pd));
            mb.Box(1, new Vector3(0, ph + 0.15f, hd + pd * 0.5f), new Vector3(pw + 0.5f, 0.3f, pd + 0.4f));
            var ped = new List<Vector3> { new Vector3(-pw * 0.5f - 0.25f, ph + 0.3f, hd + pd + 0.21f), new Vector3(pw * 0.5f + 0.25f, ph + 0.3f, hd + pd + 0.21f), new Vector3(0, ph + 2.0f, hd + pd + 0.21f) };
            mb.Fan(1, (ped[0] + ped[1] + ped[2]) / 3f, ped, Vector3.forward);
            mb.Fan(1, (ped[0] + ped[1] + ped[2]) / 3f - Vector3.forward * 0.05f, new List<Vector3> { ped[0] - Vector3.forward * 0.05f, ped[1] - Vector3.forward * 0.05f, ped[2] - Vector3.forward * 0.05f }, Vector3.back);
            mb.Tube(5, new List<Vector3> { ped[0], ped[2], ped[1] }, 0.07f, 5);
            window(new Vector3(0, y1 + 0.9f, hd + pd), Vector3.right, Vector3.forward, 1.6f, 2.8f);
            mb.Push(new Vector3(0, r1 - 0.2f, 0), Quaternion.identity, Vector3.one);
            mb.LatheHard(1, new[] { V2(2.0f, 0f), V2(2.0f, 1.4f), V2(2.25f, 1.55f), V2(2.25f, 1.75f) }, 24, false, false);
            mb.Lathe(4, new[] { V2(2.3f, 1.7f), V2(2.25f, 2.6f), V2(1.85f, 3.5f), V2(1.1f, 4.2f), V2(0.35f, 4.6f), V2(0f, 4.75f) }, 24, true, false);
            mb.Lathe(5, new[] { V2(2.32f, 1.72f), V2(2.32f, 1.9f) }, 24);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                mb.ArchPatch(6, n * 2.03f + Vector3.up * 0.25f, new Vector3(-n.z, 0, n.x), Vector3.up, n, 0.6f, 1.0f, 6);
            }
            mb.Pop();
            mb.Star(9, new Vector3(0, r1 + 5.6f, 0), Vector3.right, Vector3.up, Vector3.forward, 4, 0.8f, 0.2f, 0.14f);
            mb.Star(9, new Vector3(0, r1 + 5.6f, 0), Vector3.forward, Vector3.up, Vector3.right, 4, 0.6f, 0.18f, 0.12f);
            mb.Lathe(5, new[] { V2(0.06f, r1 + 4.5f), V2(0.04f, r1 + 5.0f) }, 6);
            // Fully open coffered door leaves. The interior passage and boarding ramp stay clear.
            foreach(float side in new[]{-1f,1f})
            {
                float x=side*(dh+.04f), inner=x-side*.058f, hinge=hd+pd+.13f;
                float mid=hinge+dh*.50f;
                mb.Box(3,new Vector3(x,base0+1.96f,mid),new Vector3(.105f,3.90f,dh-.04f));
                foreach(float h in new[]{.20f,1.48f,3.69f})
                    mb.Box(5,new Vector3(inner,base0+h,mid),new Vector3(.035f,.065f,dh-.14f));
                foreach(float z in new[]{hinge+.13f,hinge+dh-.13f})
                    mb.Box(5,new Vector3(inner,base0+1.95f,z),new Vector3(.036f,3.51f,.065f));
                mb.Star(5,new Vector3(inner-side*.035f,base0+2.63f,mid),Vector3.forward,Vector3.up,-side*Vector3.right,8,.47f,.18f,.05f);
                mb.Sphere(5,new Vector3(inner-side*.07f,base0+1.27f,hinge+dh-.27f),Vector3.one*.070f,1);
            }
            // The fluted columns flank the pedestrian runner and the track.
            float pz = hd + pd + 1.9f;
            foreach (float x in new[] { -3.65f, -2.65f, 2.65f, 3.65f })
            {
                mb.Push(new Vector3(x, base0, pz), Quaternion.identity, Vector3.one);
                mb.LatheHard(1, new[] { V2(0.42f, 0f), V2(0.42f, 0.3f), V2(0.3f, 0.45f) }, 14, false, true);
                MeshBuilder.Disp fl = (ring, th, p) => { float f = 1f + 0.05f * Mathf.Cos(th * 12f); p.x *= f; p.z *= f; return p; };
                mb.Lathe(1, new[] { V2(0.28f, 0.45f), V2(0.25f, f1 - 0.45f) }, 24, false, false, fl);
                mb.LatheHard(5, new[] { V2(0.25f, f1 - 0.45f), V2(0.4f, f1 - 0.15f), V2(0.4f, f1) }, 14, false, true);
                mb.Pop();
            }
            mb.Box(1, new Vector3(0, y1 + 0.2f, hd + pd + 1.05f), new Vector3(pw + 1.4f, 0.4f, 2.5f));
            Vector3 crestBase=new Vector3(0,y1+.41f,pz+.53f);
            var coronet=new List<Vector3>();
            foreach(var v in new[]{new Vector2(-.72f,.05f),new Vector2(-.81f,.54f),new Vector2(-.38f,.31f),new Vector2(0,.77f),new Vector2(.38f,.31f),new Vector2(.81f,.54f),new Vector2(.72f,.05f)})
                coronet.Add(crestBase+new Vector3(v.x,v.y,0));
            mb.Fan(3,crestBase+Vector3.up*.24f,coronet,Vector3.forward);
            coronet.Add(coronet[0]);mb.Tube(5,coronet,.043f,8);
            mb.Star(9,crestBase+new Vector3(0,.31f,.045f),Vector3.right,Vector3.up,Vector3.forward,4,.16f,.06f,.035f);
            mb.Box(1, new Vector3(0, base0 * 0.5f - 0.3f, hd + (pd + 2.6f) * 0.5f), new Vector3(pw + 1.6f, base0 + 0.6f, pd + 2.6f)); // porch podium
            for (int i = 0; i <= 12; i++)
            {
                float x = Mathf.Lerp(-pw * 0.5f - 0.6f, pw * 0.5f + 0.6f, i / 12f);
                mb.Push(new Vector3(x, y1 + 0.4f, pz + 0.3f), Quaternion.identity, Vector3.one);
                mb.Lathe(1, new[] { V2(0.1f, 0f), V2(0.14f, 0.35f), V2(0.08f, 0.8f) }, 8, false, false);
                mb.Pop();
            }
            mb.Tube(5, new List<Vector3> { new Vector3(-pw * 0.5f - 0.6f, y1 + 1.25f, pz + 0.3f), new Vector3(pw * 0.5f + 0.6f, y1 + 1.25f, pz + 0.3f) }, 0.08f, 6);
            for (int k = 0; k < 3; k++)
            {
                // The villa stair descends from the left wing of the porch.
                // Keep the central bay clear for the independent station stair.
                const float villaStairX = -3.0f;
                float tread = 0.45f - k * 0.15f;
                float sf = pz + 1.35f + k * 0.45f, sb = pz + 0.65f;
                mb.Box(1, new Vector3(villaStairX, (tread - 0.1f) * 0.5f, (sf + sb) * 0.5f),
                    new Vector3(1.65f + k * 0.18f, tread + 0.1f, sf - sb));
            }
            // corner turrets with pink cones
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    float tr = 1.55f, th = y3 + 2.4f;
                    mb.Push(new Vector3(sx * hw, 0f, sz * hd), Quaternion.identity, Vector3.one);
                    mb.LatheHard(1, new[] { V2(tr * 1.18f, -0.3f), V2(tr * 1.18f, base0 + 0.4f), V2(tr, base0 + 0.7f) }, 20, false, false);
                    mb.Lathe(2, new[] { V2(tr, base0 + 0.7f), V2(tr, th - 0.5f) }, 20);
                    mb.LatheHard(1, new[] { V2(tr, th - 0.5f), V2(tr * 1.22f, th - 0.2f), V2(tr * 1.22f, th) }, 20, false, true);
                    mb.Lathe(5, new[] { V2(tr * 1.235f, th - 0.25f), V2(tr * 1.235f, th - 0.05f) }, 20);
                    var prof = new List<Vector2> { V2(tr * 1.32f, th - 0.1f) };
                    for (int i = 0; i <= 8; i++) { float t = i / 8f; prof.Add(V2(tr * 1.26f * Mathf.Pow(1f - t, 1.35f), th + 0.1f + t * 5.2f)); }
                    mb.Lathe(4, prof, 20, true, false);
                    mb.Sphere(5, new Vector3(0, th + 5.45f, 0), Vector3.one * 0.2f, 1);
                    // turret windows facing outwards
                    Vector3 outDir = new Vector3(sx, 0, sz).normalized;
                    for (int fl2 = 0; fl2 < fy.Length; fl2++)
                        mb.ArchPatch(6, outDir * (tr + 0.04f) + Vector3.up * (fy[fl2] + 0.1f), new Vector3(-outDir.z, 0, outDir.x), Vector3.up, outDir, 0.75f, 1.6f, 6);
                    mb.Pop();
                }
            // string lights along the front cornice between the turrets
            StringLights(mb, 9, 10, new Vector3(-hw + 1.6f, y3 - 0.2f, hd + 0.35f), new Vector3(-pw * 0.5f - 0.1f, y3 - 0.2f, hd + 0.35f), 0.35f, 0.75f, 0.07f);
            StringLights(mb, 9, 10, new Vector3(pw * 0.5f + 0.1f, y3 - 0.2f, hd + 0.35f), new Vector3(hw - 1.6f, y3 - 0.2f, hd + 0.35f), 0.35f, 0.75f, 0.07f);
            StringLights(mb, 9, 10, new Vector3(hw + 0.35f, y3 - 0.2f, -hd + 1.6f), new Vector3(hw + 0.35f, y3 - 0.2f, hd - 1.6f), 0.4f, 0.75f, 0.07f);
            StringLights(mb, 9, 10, new Vector3(-hw - 0.35f, y3 - 0.2f, hd - 1.6f), new Vector3(-hw - 0.35f, y3 - 0.2f, -hd + 1.6f), 0.4f, 0.75f, 0.07f);
            return mb;
        }

        public static void RefreshPalaceHouseMesh()
        {
            const string name = "PalaceHouse";
            var live = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Generated_SnowRidge/Meshes/" + name + ".asset");
            if (!live) throw new InvalidOperationException("Cannot find the villa mesh");
            var rebuilt = MakePalaceHouse().ToMesh(name);
            EditorUtility.CopySerialized(rebuilt, live);
            UnityEngine.Object.DestroyImmediate(rebuilt);
            EditorUtility.SetDirty(live);
            AssetDatabase.SaveAssetIfDirty(live);
            Debug.Log("Villa exterior steps moved to the west bay; station geometry preserved.");
        }

        /// <summary>Rectangular ring of four boxes (outer size w x d, wall thickness t) centred at height y,
        /// optionally with a central opening of half width frontGapHalf in the front (+z) side.</summary>
        static void RingBox(MeshBuilder mb, int sub, float y, float h, float w, float d, float t, float frontGapHalf = 0f)
        {
            mb.Box(sub, new Vector3(0f, y, -(d - t) * 0.5f), new Vector3(w, h, t));
            if (frontGapHalf <= 0f) mb.Box(sub, new Vector3(0f, y, (d - t) * 0.5f), new Vector3(w, h, t));
            else foreach (float sx in new[] { -1f, 1f })            // front side split around a central opening
                    mb.Box(sub, new Vector3(sx * (w * 0.5f + frontGapHalf) * 0.5f, y, (d - t) * 0.5f), new Vector3(w * 0.5f - frontGapHalf, h, t));
            mb.Box(sub, new Vector3(-(w - t) * 0.5f, y, 0f), new Vector3(t, h, d - 2f * t));
            mb.Box(sub, new Vector3((w - t) * 0.5f, y, 0f), new Vector3(t, h, d - 2f * t));
        }

        /// <summary>Garden statue by the pond: stepped base, pedestal and an upward teardrop crystal with a gold star.</summary>
        static void BuildGardenStatue(string name)
        {
            // Pearl-silk fountain statue: pearl base and stem, blush-silk pedestal, a scalloped basin with clear
            // water, draped pearl swags (like the pearl fountains in the reference art), crystal teardrop + star.
            var mb = new MeshBuilder(8); // pearl body, silk, crystal, gold, warm glow, snow, pearl beads, iridescent water
            mb.Lathe(0, new[] { V2(2.3f, -0.4f), V2(2.3f, 0.26f), V2(2.22f, 0.34f), V2(1.9f, 0.38f), V2(1.9f, 0.7f), V2(1.97f, 0.9f), V2(1.84f, 0.94f), V2(1.72f, 0.8f) }, 40);
            mb.Lathe(0, new[] { V2(1.72f, 0.8f), V2(0f, 0.8f) }, 40);
            mb.Lathe(7, new[] { V2(1.8f, 0.86f), V2(1.0f, 0.86f) }, 40);        // lower pool
            mb.Lathe(3, new[] { V2(2.32f, 0.16f), V2(2.32f, 0.24f) }, 40);
            // pedestal: slim silk column with a soft waist, gold collar and a flared capital
            mb.Lathe(1, new[] { V2(1.05f, 0.75f), V2(0.92f, 1.2f), V2(0.78f, 1.9f), V2(0.86f, 2.5f), V2(1.2f, 2.72f), V2(1.22f, 2.9f), V2(0.5f, 2.95f) }, 24);
            mb.Lathe(3, new[] { V2(0.84f, 1.48f), V2(0.84f, 1.62f) }, 24);
            mb.Lathe(3, new[] { V2(1.235f, 2.74f), V2(1.235f, 2.82f) }, 24);
            // scalloped basin (fountain tier) with water
            MeshBuilder.Disp scallop = (ring, theta, p) =>
            {
                if (ring >= 2 && ring <= 4) { float f = 1f + 0.05f * Mathf.Cos(theta * 12f); p.x *= f; p.z *= f; if (ring == 3) p.y += 0.05f * Mathf.Cos(theta * 12f); }
                return p;
            };
            mb.Lathe(0, new[] { V2(0.35f, 2.9f), V2(1.2f, 3.02f), V2(1.75f, 3.28f), V2(1.86f, 3.46f), V2(1.72f, 3.48f), V2(1.05f, 3.32f), V2(0.3f, 3.27f) }, 48, false, false, scallop);
            mb.Lathe(7, new[] { V2(1.68f, 3.38f), V2(0f, 3.38f) }, 32);      // basin water
            // stem rising out of the water
            mb.Lathe(0, new[] { V2(0.42f, 3.3f), V2(0.24f, 3.62f), V2(0.32f, 3.88f), V2(0.12f, 4.05f) }, 16);
            // teardrop: pointed at the bottom, round at the top (like a balloon on a stand)
            float y0 = 3.9f, H = 2.6f, R = 0.8f;   // a smaller crystal drop, so the fountain tiers lead
            float yc = y0 + H - R, dd = yc - y0;
            float thetaT = Mathf.PI - Mathf.Acos(R / dd);
            var prof = new List<Vector2> { V2(0.02f, y0) };
            for (int i = 0; i <= 16; i++)
            {
                float th = Mathf.Lerp(thetaT, 0f, i / 16f);
                prof.Add(V2(Mathf.Max(0.001f, R * Mathf.Sin(th)), yc + R * Mathf.Cos(th)));
            }
            mb.Lathe(2, prof, 24);
            mb.Lathe(3, new[] { V2(R * 1.03f, yc - 0.06f), V2(R * 1.03f, yc + 0.06f) }, 24);
            mb.Star(4, new Vector3(0, y0 + H + 0.6f, 0), Vector3.right, Vector3.up, Vector3.forward, 5, 0.45f, 0.18f, 0.1f);
            mb.Lathe(3, new[] { V2(0.04f, y0 + H - 0.05f), V2(0.025f, y0 + H + 0.3f) }, 6);
            // pearls: necklace on the teardrop's gold band, swags under the basin rim with drop pearls, swags on the capital
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                mb.Sphere(6, new Vector3(Mathf.Cos(a) * R * 1.09f, yc, Mathf.Sin(a) * R * 1.09f), Vector3.one * 0.06f, 1);
            }
            PearlSwags(mb, 6, 12, 1.9f, 3.4f, 0.42f, 0.075f, 3, 0.12f);
            PearlSwags(mb, 6, 8, 1.27f, 2.78f, 0.32f, 0.06f, 0, 0f);
            // little lanterns on the base corners + snow drifts
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI / 4f + i * Mathf.PI / 2f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.75f;
                mb.Push(p + Vector3.up * 0.25f, Quaternion.identity, Vector3.one * 0.6f);
                mb.Lathe(3, new[] { V2(0.04f, 0.7f), V2(0.04f, 0.84f) }, 6);
                mb.Sphere(4, Vector3.up * 0.98f, Vector3.one * 0.16f, 1);
                mb.Lathe(3, new[] { V2(0.2f, 1.12f), V2(0.03f, 1.32f) }, 8, true, false);
                mb.Pop();
                mb.Sphere(5, new Vector3(Mathf.Cos(a + 0.6f), 0, Mathf.Sin(a + 0.6f)) * 2.2f, new Vector3(0.8f, 0.3f, 0.6f), 1, 0.2f, 2f, 40 + i);
            }
            SaveMeshPrefab("Props", name, mb, "M_StatuePearl", "M_StatueSilk", "M_StatueIce", "M_Gold", "M_GlowWarm", "M_SnowBright", "M_Pearl", "M_StatueWater");
        }

        /// <summary>Strings of pearls draped in swags around a circle (radius r at height y), each sagging by 'sag';
        /// optionally a short strand with a larger drop pearl hangs where two swags meet.</summary>
        static void PearlSwags(MeshBuilder mb, int sub, int swags, float r, float y, float sag, float bead, int dropBeads, float dropR)
        {
            for (int k = 0; k < swags; k++)
            {
                float a0 = k * Mathf.PI * 2f / swags, a1 = (k + 1) * Mathf.PI * 2f / swags;
                float chord = 2f * r * Mathf.Sin(Mathf.PI / swags);
                int n = Mathf.Max(4, Mathf.RoundToInt((chord + sag * 1.4f) / (bead * 2.25f)));
                for (int i = 0; i <= n; i++)
                {
                    float u = i / (float)n;
                    float a = Mathf.Lerp(a0, a1, u);
                    float drop = sag * 4f * u * (1f - u);
                    float rr = r + drop * 0.25f;
                    mb.Sphere(sub, new Vector3(Mathf.Cos(a) * rr, y - drop, Mathf.Sin(a) * rr), Vector3.one * bead, 1);
                }
                for (int i = 1; i <= dropBeads; i++)
                    mb.Sphere(sub, new Vector3(Mathf.Cos(a0) * r, y - i * bead * 2.2f, Mathf.Sin(a0) * r), Vector3.one * bead * 0.9f, 1);
                if (dropR > 0f)
                    mb.Sphere(sub, new Vector3(Mathf.Cos(a0) * r, y - (dropBeads + 0.6f) * bead * 2.2f - dropR * 0.5f, Mathf.Sin(a0) * r), new Vector3(dropR, dropR * 1.25f, dropR), 1);
            }
        }

        static float BridgeTop(float x, float L) { return 1.2f + 2.3f * Mathf.Cos(Mathf.PI * x / (2f * L)); }

        static float BridgeBottom(float x, float A, float crown)
        {
            if (Mathf.Abs(x) > A + 1e-4f) return -1.6f;
            return crown * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / A) * (x / A)));
        }

        static void BuildBridge(string name)
        {
            var mb = new MeshBuilder(5); // cream, pink, lavender, gold, glow
            float L = 13f, W = 3.6f, A = 8f, crown = 2.4f, hw = W * 0.5f;
            int N = 64;
            var xs = new List<float>();
            for (int i = 0; i <= N; i++) xs.Add(-L + 2f * L * i / N);
            xs.Add(-A); xs.Add(A); xs.Add(-A - 0.001f); xs.Add(A + 0.001f);
            xs.Sort();
            for (int i = 0; i < xs.Count - 1; i++)
            {
                float x0 = xs[i], x1 = xs[i + 1];
                if (x1 - x0 < 1e-5f) continue;
                float t0 = BridgeTop(x0, L), t1 = BridgeTop(x1, L);
                float b0 = BridgeBottom(x0, A, crown), b1 = BridgeBottom(x1, A, crown);
                // sides
                mb.QuadFacing(0, new Vector3(x0, b0, -hw), new Vector3(x1, b1, -hw), new Vector3(x1, t1, -hw), new Vector3(x0, t0, -hw), Vector3.back);
                mb.QuadFacing(0, new Vector3(x0, b0, hw), new Vector3(x1, b1, hw), new Vector3(x1, t1, hw), new Vector3(x0, t0, hw), Vector3.forward);
                // deck
                mb.QuadFacing(1, new Vector3(x0, t0, -hw), new Vector3(x1, t1, -hw), new Vector3(x1, t1, hw), new Vector3(x0, t0, hw), Vector3.up);
                // intrados
                if (Mathf.Abs(x0) <= A + 1e-4f && Mathf.Abs(x1) <= A + 1e-4f)
                    mb.QuadFacing(2, new Vector3(x0, b0, -hw), new Vector3(x1, b1, -hw), new Vector3(x1, b1, hw), new Vector3(x0, b0, hw), Vector3.down);
            }
            // vertical faces at arch springing
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * A;
                mb.QuadFacing(2, new Vector3(x, -1.6f, -hw), new Vector3(x, 0f, -hw), new Vector3(x, 0f, hw), new Vector3(x, -1.6f, hw), new Vector3(-s, 0, 0));
                float xe = s * L, te = BridgeTop(xe, L);
                mb.QuadFacing(0, new Vector3(xe, -1.6f, -hw), new Vector3(xe, te, -hw), new Vector3(xe, te, hw), new Vector3(xe, -1.6f, hw), new Vector3(s, 0, 0));
            }
            // arch moulding (gold) + deck edge mouldings
            foreach (float z in new[] { -hw - 0.06f, hw + 0.06f })
            {
                var arch = new List<Vector3>();
                for (int i = 0; i <= 40; i++)
                {
                    float a = Mathf.PI * i / 40f;
                    arch.Add(new Vector3(Mathf.Cos(a) * (A + 0.12f), Mathf.Sin(a) * (crown + 0.12f), z));
                }
                mb.Tube(3, arch, 0.1f, 6);
                var edge = new List<Vector3>();
                for (int i = 0; i <= 40; i++) { float x = -L + 2f * L * i / 40f; edge.Add(new Vector3(x, BridgeTop(x, L) - 0.12f, z)); }
                mb.Tube(0, edge, 0.14f, 6);
            }
            mb.Box(3, new Vector3(0, crown + 0.35f, 0), new Vector3(0.6f, 0.75f, W + 0.25f));
            // balustrades
            foreach (float z in new[] { -hw + 0.18f, hw - 0.18f })
            {
                for (float x = -L + 0.9f; x <= L - 0.9f; x += 0.62f)
                {
                    float y = BridgeTop(x, L);
                    mb.Push(new Vector3(x, y, z), Quaternion.identity, Vector3.one);
                    Baluster(mb, 0, 0.92f);
                    mb.Pop();
                }
                var rail = new List<Vector3>(); var lower = new List<Vector3>();
                for (int i = 0; i <= 50; i++)
                {
                    float x = -L + 0.35f + (2f * L - 0.7f) * i / 50f;
                    rail.Add(new Vector3(x, BridgeTop(x, L) + 0.98f, z));
                    lower.Add(new Vector3(x, BridgeTop(x, L) + 0.06f, z));
                }
                mb.Tube(0, rail, 0.1f, 8);
                mb.Tube(1, lower, 0.08f, 6);
                for (int i = 1; i < rail.Count - 1; i += 2) mb.Sphere(4, rail[i] + new Vector3(0, 0.14f, 0), Vector3.one * 0.065f, 0);
                // end posts with lanterns
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = s * (L - 0.25f);
                    float y = BridgeTop(x, L);
                    mb.Box(2, new Vector3(x, y + 0.6f, z), new Vector3(0.5f, 1.4f, 0.5f));
                    mb.Box(0, new Vector3(x, y + 1.35f, z), new Vector3(0.62f, 0.12f, 0.62f));
                    mb.Lathe(4, new[] { V2(0.0f, y + 1.4f), V2(0.18f, y + 1.5f), V2(0.2f, y + 1.72f), V2(0.15f, y + 1.9f), V2(0f, y + 1.95f) }, 10);
                    mb.Lathe(3, new[] { V2(0.26f, y + 1.92f), V2(0f, y + 2.25f) }, 10, true);
                }
            }
            SaveMeshPrefab("Architecture", name, mb, "M_StoneCream", "M_StonePink", "M_StoneLavender", "M_Gold", "M_GlowWarm");
        }

        static void Baluster(MeshBuilder mb, int s, float h)
        {
            float k = h / 0.9f;
            mb.Lathe(s, new[]
            {
                V2(0.085f, 0f), V2(0.085f, 0.08f * k), V2(0.055f, 0.13f * k), V2(0.11f, 0.36f * k),
                V2(0.05f, 0.62f * k), V2(0.07f, 0.72f * k), V2(0.085f, 0.8f * k), V2(0.085f, 0.9f * k)
            }, 8);
        }

        static void BuildCourtyard(string name)
        {
            var mb = new MeshBuilder(7); // cream, lavender, pink, gold, pool water, glow, snow
            int seg = 96;
            // centre platform
            mb.Lathe(1, new[] { V2(13.4f, -0.7f), V2(13.4f, 0.6f) }, seg);
            mb.LatheHard(0, new[] { V2(13.4f, 0.6f), V2(13.75f, 0.62f), V2(13.75f, 0.76f), V2(13.2f, 0.76f) }, seg);
            mb.Lathe(2, new[] { V2(13.2f, 0.76f), V2(0f, 0.76f) }, seg);
            mb.Lathe(1, new[] { V2(10.2f, 0.78f), V2(9.6f, 0.78f) }, seg);
            mb.Lathe(3, new[] { V2(4.2f, 0.785f), V2(4.0f, 0.785f) }, 48);
            var star = new List<Vector3>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f + Mathf.PI / 16f;
                float r = i % 2 == 0 ? 8.6f : 4.3f;
                star.Add(new Vector3(Mathf.Cos(a) * r, 0.78f, Mathf.Sin(a) * r));
            }
            mb.Fan(1, new Vector3(0, 0.78f, 0), star, Vector3.up);
            // pool
            mb.Lathe(1, new[] { V2(17.6f, -0.7f), V2(13.4f, -0.7f) }, seg);
            mb.Lathe(4, new[] { V2(17.6f, -0.12f), V2(13.4f, -0.12f) }, seg);
            mb.LatheHard(0, new[] { V2(18.7f, -0.05f), V2(18.7f, 0.42f), V2(17.6f, 0.42f), V2(17.6f, -0.7f) }, seg);
            mb.LatheHard(2, new[] { V2(24.6f, -0.8f), V2(24.6f, 0f), V2(18.7f, 0f) }, seg);
            mb.Lathe(0, new[] { V2(22.4f, 0.01f), V2(21.8f, 0.01f) }, seg);
            // front walkway across the pool (front = local -Z)
            mb.Box(0, new Vector3(0, -0.15f, -15.5f), new Vector3(6f, 1.12f, 4.6f));
            mb.Box(3, new Vector3(-3.05f, 0.42f, -15.5f), new Vector3(0.1f, 0.06f, 4.6f));
            mb.Box(3, new Vector3(3.05f, 0.42f, -15.5f), new Vector3(0.1f, 0.06f, 4.6f));
            // balustrade ring with a gap at the front
            float R = 18.15f, gap = 17f * Mathf.Deg2Rad;
            float front = -Mathf.PI * 0.5f; // -Z direction
            float start = front + gap, end = front + Mathf.PI * 2f - gap;
            int nb = Mathf.RoundToInt((end - start) * R / 0.55f);
            for (int i = 0; i <= nb; i++)
            {
                float a = Mathf.Lerp(start, end, i / (float)nb);
                mb.Push(new Vector3(Mathf.Cos(a) * R, 0.42f, Mathf.Sin(a) * R), Quaternion.identity, Vector3.one);
                Baluster(mb, 0, 0.85f);
                mb.Pop();
            }
            var rail = new List<Vector3>(); var lights = new List<Vector3>();
            for (int i = 0; i <= 160; i++)
            {
                float a = Mathf.Lerp(start, end, i / 160f);
                rail.Add(new Vector3(Mathf.Cos(a) * R, 1.32f, Mathf.Sin(a) * R));
                if (i % 2 == 1) lights.Add(new Vector3(Mathf.Cos(a) * R, 1.45f, Mathf.Sin(a) * R));
            }
            mb.Tube(0, rail, 0.11f, 8);
            foreach (var p in lights) mb.Sphere(5, p, Vector3.one * 0.07f, 0);
            for (int k = 0; k <= 8; k++)
            {
                float a = k < 8 ? Mathf.Lerp(start, end, k / 8f) : end;
                var p = new Vector3(Mathf.Cos(a) * R, 0.42f, Mathf.Sin(a) * R);
                mb.Box(1, p + new Vector3(0, 0.55f, 0), new Vector3(0.42f, 1.1f, 0.42f));
                mb.Sphere(3, p + new Vector3(0, 1.38f, 0), Vector3.one * 0.2f, 1);
                mb.Sphere(6, p + new Vector3(0, 1.14f, 0), new Vector3(0.32f, 0.08f, 0.32f), 1, 0.1f, 2f, k);
            }
            SaveMeshPrefab("Architecture", name, mb, "M_StoneCream", "M_StoneLavender", "M_StonePink", "M_Gold", "M_PoolWater", "M_GlowWarm", "M_SnowBright");
        }

        static void BuildMountain(string name, int seed, bool deep)
        {
            // unit mountain: base radius 1, height 1 (scaled in scene)
            var mb = new MeshBuilder(2); // rock, snow
            int rings = 28, seg = 72;
            var rnd = new System.Random(seed);
            float leanA = (float)rnd.NextDouble() * Mathf.PI * 2f;
            Vector3 lean = new Vector3(Mathf.Cos(leanA), 0, Mathf.Sin(leanA)) * (0.18f + 0.18f * (float)rnd.NextDouble());
            var pos = new Vector3[rings + 1, seg];
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                for (int j = 0; j < seg; j++)
                {
                    float th = j * Mathf.PI * 2f / seg;
                    Vector3 dir = new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th));
                    float n1 = WNoise.Fbm(dir * 1.4f + new Vector3(0, t * 1.8f, 0), 4, seed);
                    float ridge = 1f - Mathf.Abs(WNoise.Fbm(dir * 3.6f + new Vector3(0, t * 3f, 0), 3, seed + 3));
                    float profile = Mathf.Pow(1f - t, 1.05f) * (1f - 0.25f * t * (1f - t));
                    float r = profile * (1f + 0.42f * n1 + 0.34f * (ridge - 0.5f));
                    float y = t * (1f + 0.12f * n1);
                    pos[i, j] = new Vector3(dir.x * r, y, dir.z * r) + lean * t * t;
                }
            }
            var idx = new int[rings + 1, seg];
            for (int i = 0; i <= rings; i++) for (int j = 0; j < seg; j++) idx[i, j] = mb.V(pos[i, j]);
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int j1 = (j + 1) % seg;
                    // snow above a slowly wandering line. Decided per vertex and per triangle, so the edge of the snow runs
                    // along quad diagonals too (whole quads gave a staircase of square blocks)
                    int[] q = { idx[i, j], idx[i, j1], idx[i + 1, j1], idx[i + 1, j] };
                    Vector3[] qp = { pos[i, j], pos[i, j1], pos[i + 1, j1], pos[i + 1, j] };
                    var snowy = new bool[4];
                    int nSnow = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float th = Mathf.Atan2(qp[k].z, qp[k].x);
                        float line = 0.6f + 0.16f * WNoise.Fbm(new Vector3(Mathf.Cos(th) * 2.4f, 0f, Mathf.Sin(th) * 2.4f), 2, seed + 9);
                        snowy[k] = qp[k].y > line;
                        if (snowy[k]) nSnow++;
                    }
                    if (nSnow == 0 || nSnow == 4) mb.Quad(nSnow == 4 ? 1 : 0, q[0], q[1], q[2], q[3]);
                    else
                    {
                        // split along the diagonal that separates the odd corner from the rest
                        bool d02 = snowy[0] == snowy[2];          // corners 0 and 2 agree: cut 0-2
                        int[][] tris = d02 ? new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } } : new[] { new[] { 0, 1, 3 }, new[] { 1, 2, 3 } };
                        foreach (var t in tris)
                        {
                            int cnt = (snowy[t[0]] ? 1 : 0) + (snowy[t[1]] ? 1 : 0) + (snowy[t[2]] ? 1 : 0);
                            mb.TriOutward(cnt >= 2 ? 1 : 0, q[t[0]], q[t[1]], q[t[2]], new Vector3(0f, qp[t[0]].y, 0f));
                        }
                    }
                }
            SaveMeshPrefab("Nature", name, mb, deep ? "M_MountainRockDeep" : "M_MountainRock", "M_MountainSnow");
        }

        // =============================================================== castle

        static void BuildCastle()
        {
            BuildTower("Castle_Tower_Tall", 3.0f, 20f, false, 13f, "M_RoofLavender", 5);
            BuildTower("Castle_Tower_Mid", 2.4f, 15f, false, 10f, "M_RoofLavender", 4);
            BuildTower("Castle_Tower_Dome", 3.3f, 16f, true, 0f, "M_RoofPink", 5);
            BuildTower("Castle_Tower_Slim", 1.6f, 24f, false, 11f, "M_RoofLavender", 3);
            BuildTower("Castle_Tower_Turret", 1.5f, 14f, false, 6f, "M_RoofPink", 3);
            if (PastelLook)
            {
                // floating-castle look: ornate keep and spire towers instead of crystals (same footprints/heights)
                BuildGrandTower("Castle_Crystal_Main", 6.0f, 48f, PartyHallOn);
                if (PartyHallOn) BuildPartyHallPrefabs();
                BuildSpireTower("Castle_Crystal_Side", 3.2f, 31f, "M_RoofLavender");
                BuildSpireTower("Castle_Crystal_Mint", 2.6f, 40f, "M_RoofPink");
            }
            else
            {
                BuildCrystal("Castle_Crystal_Main", 6.5f, 24f, 24f, "M_Crystal", 71);
                BuildCrystal("Castle_Crystal_Side", 3.8f, 17f, 14f, "M_Crystal", 72);
                BuildCrystal("Castle_Crystal_Mint", 3.0f, 24f, 16f, "M_CrystalMint", 73);
            }
            BuildWall("Castle_Wall_12", 12f, 8f, 1.8f);
            BuildWall("Castle_Wall_18", 18f, 8f, 1.8f);
            BuildWall("Castle_Wall_36", 36f, 10f, 1.8f);
            if (CastleSideEntry) BuildWall("Castle_Wall_4p8", 4.8f, 8f, 1.8f);
            BuildGate("Castle_Gate");
            BuildCastleBase("Castle_Base");

            var root = new GameObject("FairyCastle");
            var t = root.transform;
            PlaceLocal("Castle_Base", t, Vector3.zero);
            float top = 9f;
            PlaceLocal("Castle_Gate", t, new Vector3(0, top, -9f));
            PlaceLocal("Castle_Wall_12", t, new Vector3(-12f, top, -9f));
            PlaceLocal("Castle_Wall_12", t, new Vector3(12f, top, -9f));
            PlaceLocal("Castle_Wall_18", t, new Vector3(-18f, top, 0f), 90f);
            if (CastleSideEntry)
            {
                // L4: the ride enters through a second gate in the east curtain wall (on the axis of the puzzle room and
                //     the keep's east doorway, local z = L4SideGateZ); the rest of that wall runs from the front corner tower
                PlaceLocal("Castle_Gate", t, new Vector3(18f, top, L4SideGateZ), -90f);
                PlaceLocal("Castle_Wall_4p8", t, new Vector3(18f, top, L4SideGateZ - 6.2f - 2.4f), 90f);
            }
            else PlaceLocal("Castle_Wall_18", t, new Vector3(18f, top, 0f), 90f);
            PlaceLocal("Castle_Wall_36", t, new Vector3(0f, top, 9f), 180f);
            PlaceLocal("Castle_Tower_Tall", t, new Vector3(-18f, top, -9f), 10f);
            PlaceLocal("Castle_Tower_Tall", t, new Vector3(18f, top, -9f), 40f);
            PlaceLocal("Castle_Tower_Mid", t, new Vector3(-18f, top, 9f));
            PlaceLocal("Castle_Tower_Mid", t, new Vector3(18f, top, 9f), 30f);
            // (L4: the ride runs north along the east flank, so the dome tower moves from the front-east to the back-east corner)
            PlaceLocal("Castle_Tower_Dome", t, CastleSideEntry ? new Vector3(25f, 5f, 13f) : new Vector3(25f, 5f, -12f), 20f);
            PlaceLocal("Castle_Tower_Slim", t, new Vector3(-25f, 5f, -11f));
            PlaceLocal("Castle_Tower_Turret", t, new Vector3(-6.6f, top, -9.6f));
            PlaceLocal("Castle_Tower_Turret", t, new Vector3(6.6f, top, -9.6f), 45f);
            PlaceLocal("Castle_Crystal_Main", t, new Vector3(0f, top, 2f));
            if (PartyHallOn)
            {
                // the surprise birthday hall on the keep's ground floor (same origin as the keep)
                PlaceLocal("Castle_PartyHall", t, new Vector3(0f, top, 2f));
                PlaceLocal("Castle_BirthdayCake", t, new Vector3(0f, top, 2f));
                PlaceLocal("Castle_PartyProps", t, new Vector3(0f, top, 2f));
                PartyFlameAura(t, new Vector3(0f, top, 2f));
            }
            PlaceLocal("Castle_Crystal_Side", t, new Vector3(-8.5f, top, 4f), 15f);
            // (L4: the puzzle room stands against the keep's east face, so the east spire moves to the west courtyard)
            PlaceLocal("Castle_Crystal_Side", t, CastleSideEntry ? new Vector3(-13f, top, -3f) : new Vector3(8.5f, top, 5f), -10f, 0.9f);
            PlaceLocal("Castle_Crystal_Mint", t, new Vector3(-5.5f, top, 10.5f), 20f);
            PlaceLocal("Castle_Tower_Slim", t, new Vector3(12.5f, top, 10.5f), 0f, 1.1f);
            PlaceLocal("StarTopper", t, new Vector3(0f, top + 48f + 3.6f, 2f), 25f, 1f);

            // string lights draped over the castle
            var mb = new MeshBuilder(2);
            float L = 1.15f;
            foreach (float s in new[] { -1f, 1f })
            {
                StringLights(mb, 0, 1, new Vector3(s * 18f, top + 19.5f, -9f), new Vector3(s * 4.2f, top + 22f, -2.5f), 3f, L);
                StringLights(mb, 0, 1, new Vector3(s * 18f, top + 8.3f, -10.2f), new Vector3(s * 6f, top + 8.3f, -10.2f), 0.9f, L);
                StringLights(mb, 0, 1, new Vector3(s * 18f, top + 19.5f, -9f), new Vector3(s * 12f, 5.6f, -21.5f), 2f, L);
                StringLights(mb, 0, 1, new Vector3(s * 5.4f, 1.5f, -33f), new Vector3(s * 5.4f, 6.4f, -24f), 0.3f, 0.8f);
                StringLights(mb, 0, 1, new Vector3(s * 5.4f, 6.4f, -23.4f), new Vector3(s * 5.4f, 10.4f, -17f), 0.25f, 0.8f);
                StringLights(mb, 0, 1, new Vector3(s * 6.6f, top + 14.2f, -9.6f), new Vector3(s * 18f, top + 19.5f, -9f), 1.4f, L);
            }
            if (CastleSideEntry) StringLights(mb, 0, 1, new Vector3(25f, 5f + 16.5f, 13f), new Vector3(18f, top + 13.5f, 9f), 1.0f, L);
            else StringLights(mb, 0, 1, new Vector3(25f, 5f + 16.5f, -12f), new Vector3(18f, top + 19.5f, -9f), 1.2f, L);
            StringLights(mb, 0, 1, new Vector3(-25f, 5f + 23f, -11f), new Vector3(-18f, top + 19.5f, -9f), 1.2f, L);
            StringLights(mb, 0, 1, new Vector3(-6.6f, top + 14.2f, -9.6f), new Vector3(6.6f, top + 14.2f, -9.6f), 1.6f, L);
            var lightsMesh = mb.ToMesh("Castle_StringLights");
            AssetDatabase.CreateAsset(lightsMesh, Gen + "/Meshes/Castle_StringLights.asset");
            var lg = new GameObject("Castle_StringLights");
            lg.transform.SetParent(t, false);
            lg.AddComponent<MeshFilter>().sharedMesh = lightsMesh;
            var lmr = lg.AddComponent<MeshRenderer>();
            lmr.sharedMaterials = new[] { Mat("M_GlowWarm"), Mat("M_Wire") };
            lmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Gen + "/Prefabs/Castle/FairyCastle.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            prefabs["FairyCastle"] = prefab;
        }

        /// <summary>Glowing arched window with a gold frame, a centre mullion and a transom (ornate castle window).</summary>
        static void ArchWindow(MeshBuilder mb, int glowSub, int goldSub, Vector3 basePos, Vector3 right, Vector3 normal, float w, float h, bool grid = true)
        {
            right = right.normalized; normal = normal.normalized;
            Vector3 up = Vector3.up;
            mb.ArchPatch(glowSub, basePos + normal * 0.04f, right, up, normal, w, h, 10);
            float hw = w * 0.5f, spring = Mathf.Max(0f, h - hw);
            var outline = new List<Vector3> { basePos - right * hw };
            outline.Add(basePos - right * hw + up * spring);
            for (int k = 1; k < 10; k++)
            {
                float a = Mathf.PI - Mathf.PI * k / 10f;
                outline.Add(basePos + up * spring + right * (Mathf.Cos(a) * hw) + up * (Mathf.Sin(a) * hw));
            }
            outline.Add(basePos + right * hw + up * spring);
            outline.Add(basePos + right * hw);
            for (int i = 0; i < outline.Count; i++) outline[i] += normal * 0.08f;
            float fr = Mathf.Clamp(w * 0.045f, 0.04f, 0.12f);
            mb.Tube(goldSub, outline, fr, 5);
            mb.Tube(goldSub, new List<Vector3> { basePos - right * (hw + 0.1f) + normal * 0.1f, basePos + right * (hw + 0.1f) + normal * 0.1f }, fr * 1.4f, 5); // sill
            if (grid)
            {
                mb.Tube(goldSub, new List<Vector3> { basePos + normal * 0.07f, basePos + up * h * 0.98f + normal * 0.07f }, fr * 0.6f, 4);
                mb.Tube(goldSub, new List<Vector3> { basePos - right * hw + up * spring * 0.55f + normal * 0.07f, basePos + right * hw + up * spring * 0.55f + normal * 0.07f }, fr * 0.6f, 4);
            }
        }

        /// <summary>Slender cone pinnacle with a gold ball (used around roof bases).</summary>
        static void Pinnacle(MeshBuilder mb, int roofSub, int goldSub, Vector3 basePos, float r, float h)
        {
            mb.Push(basePos, Quaternion.identity, Vector3.one);
            mb.LatheHard(0, new[] { V2(r * 1.15f, 0f), V2(r * 1.15f, h * 0.18f), V2(r, h * 0.22f) }, 8, false, true);
            mb.Lathe(roofSub, new[] { V2(r * 1.05f, h * 0.2f), V2(r * 0.55f, h * 0.6f), V2(0f, h) }, 8, true, false);
            mb.Sphere(goldSub, new Vector3(0, h + r * 0.35f, 0), Vector3.one * r * 0.35f, 1);
            mb.Pop();
        }

        /// <summary>
        /// Ornate tiered castle tower: stepped plinth, cornice bands, corbel ring with a gallery, an open lantern
        /// with glowing arches, a slender spire (or onion dome), four pinnacles, gold-framed windows and,
        /// on bigger towers, two little cantilevered turrets with hanging pendant drops (floating-castle look).
        /// </summary>
        static void BuildTower(string name, float r, float h, bool dome, float roofH, string roofMat, int windows)
        {
            var mb = new MeshBuilder(4); // wall, roof, gold, glow
            int seg = 28;
            float gal = h - 2.0f;           // gallery (corbel ring) height
            // plinth + shaft (slight taper) + corbel flare + parapet
            mb.LatheHard(0, new[]
            {
                V2(r * 1.28f, -1.5f), V2(r * 1.28f, 0.5f), V2(r * 1.14f, 0.75f), V2(r * 1.14f, 1.1f), V2(r, 1.35f),
                V2(r * 0.96f, gal - 0.4f), V2(r * 1.06f, gal - 0.1f), V2(r * 1.24f, gal + 0.6f), V2(r * 1.24f, h), V2(r * 1.16f, h)
            }, seg, false, true);
            // gold and cream bands
            foreach (float fy in new[] { 0.3f, 0.62f })
            {
                float yy = 1.35f + (gal - 1.75f) * fy;
                float rr = Mathf.Lerp(r, r * 0.96f, fy) * 1.012f;
                mb.Lathe(2, new[] { V2(rr, yy), V2(rr, yy + 0.22f) }, seg);
                mb.Lathe(0, new[] { V2(rr * 1.02f, yy + 0.22f), V2(rr * 1.02f, yy + 0.42f) }, seg);
            }
            mb.Lathe(2, new[] { V2(r * 1.255f, h - 0.25f), V2(r * 1.255f, h - 0.05f) }, seg);
            // corbels under the gallery
            int corb = Mathf.Max(10, Mathf.RoundToInt(r * 6f));
            for (int k = 0; k < corb; k++)
            {
                float a = k * Mathf.PI * 2f / corb;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                mb.Push(Matrix4x4.TRS(n * (r * 1.08f) + Vector3.up * (gal - 0.45f), Quaternion.LookRotation(n), Vector3.one));
                mb.Box(0, Vector3.zero, new Vector3(0.22f, 0.7f, r * 0.24f));
                mb.Pop();
            }
            // gold-framed windows on two levels
            float w = Mathf.Min(1.0f, r * 0.42f), wh = w * 2.3f;
            foreach (float fy in new[] { 0.38f, 0.72f })
            {
                float off = fy * 3.1f;
                for (int k = 0; k < windows; k++)
                {
                    float a = off + k * Mathf.PI * 2f / windows;
                    Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float rr2 = Mathf.Lerp(r, r * 0.96f, fy);
                    ArchWindow(mb, 3, 2, n * (rr2 + 0.02f) + Vector3.up * (1.35f + (gal - 1.75f) * fy - wh * 0.3f), new Vector3(-n.z, 0, n.x), n, w, wh, r > 2f);
                }
            }
            float tip;
            if (!dome)
            {
                // open lantern: octagonal drum with glowing arches and gold columns
                float lr = r * 0.78f, lh = Mathf.Max(1.6f, r * 0.9f);
                mb.Lathe(0, new[] { V2(lr, h), V2(lr, h + lh) }, 8, false, false, null, true, Mathf.PI / 8f);
                for (int k = 0; k < 8; k++)
                {
                    float a = Mathf.PI / 8f + (k + 0.5f) * Mathf.PI / 4f;
                    Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float ap = lr * Mathf.Cos(Mathf.PI / 8f);
                    mb.ArchPatch(3, n * (ap + 0.03f) + Vector3.up * (h + lh * 0.15f), new Vector3(-n.z, 0, n.x), Vector3.up, n, lr * 0.55f, lh * 0.7f, 8);
                    float ac = Mathf.PI / 8f + k * Mathf.PI / 4f;
                    Vector3 cpos = new Vector3(Mathf.Cos(ac), 0, Mathf.Sin(ac)) * (lr + 0.04f);
                    mb.Tube(2, new List<Vector3> { cpos + Vector3.up * h, cpos + Vector3.up * (h + lh) }, Mathf.Max(0.05f, r * 0.04f), 5);
                }
                mb.Lathe(2, new[] { V2(lr * 1.1f, h + lh), V2(lr * 1.1f, h + lh + 0.22f) }, 16, false, true);
                // slender ogee spire
                float sb = h + lh + 0.2f;
                var prof = new List<Vector2> { V2(lr * 1.18f, sb) };
                for (int i = 0; i <= 12; i++)
                {
                    float tt = i / 12f;
                    float shape = Mathf.Pow(1f - tt, 1.6f) * (1f + 0.12f * Mathf.Sin(tt * Mathf.PI));
                    prof.Add(V2(lr * 1.08f * shape, sb + tt * roofH));
                }
                mb.Lathe(1, prof, seg, true, false);
                mb.Lathe(2, new[] { V2(lr * 0.5f, sb + roofH * 0.45f), V2(lr * 0.47f, sb + roofH * 0.48f) }, 12);
                tip = sb + roofH;
                // four pinnacles on the gallery
                for (int k = 0; k < 4; k++)
                {
                    float a = Mathf.PI / 4f + k * Mathf.PI / 2f;
                    Pinnacle(mb, 1, 2, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r * 1.08f + Vector3.up * h, Mathf.Max(0.18f, r * 0.15f), Mathf.Max(1.6f, roofH * 0.32f));
                }
            }
            else
            {
                var prof = new[]
                {
                    V2(r * 1.2f, h - 0.1f), V2(r * 1.3f, h + 0.5f * r), V2(r * 1.2f, h + 1.0f * r), V2(r * 0.85f, h + 1.5f * r),
                    V2(r * 0.4f, h + 1.95f * r), V2(r * 0.15f, h + 2.3f * r), V2(0f, h + 2.55f * r)
                };
                mb.Lathe(1, prof, seg, true, false);
                mb.Lathe(2, new[] { V2(r * 1.27f, h + 0.45f * r), V2(r * 1.3f, h + 0.55f * r) }, seg);
                // little lantern on top of the dome
                float lb = h + 2.4f * r;
                mb.Lathe(0, new[] { V2(r * 0.22f, lb), V2(r * 0.22f, lb + r * 0.5f) }, 8, false, false, null, true);
                mb.Lathe(1, new[] { V2(r * 0.3f, lb + r * 0.5f), V2(0f, lb + r * 1.2f) }, 8, true, false);
                tip = lb + r * 1.2f;
            }
            mb.Sphere(2, new Vector3(0, tip + 0.15f, 0), Vector3.one * Mathf.Max(0.22f, r * 0.1f), 2);
            mb.Lathe(2, new[] { V2(0.07f, tip + 0.3f), V2(0f, tip + 1.9f) }, 8);
            // cantilevered turrets with pendant drops on the larger towers
            if (r >= 2.3f && h >= 14f)
            {
                foreach (float a in new[] { -2.2f, 0.9f })
                {
                    Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float tr = r * 0.32f, ty = h * 0.5f;
                    Vector3 c = n * (r * 0.96f + tr * 0.85f) + Vector3.up * ty;
                    mb.Push(c, Quaternion.identity, Vector3.one);
                    mb.LatheHard(0, new[] { V2(tr, 0f), V2(tr, tr * 3.2f), V2(tr * 1.18f, tr * 3.4f), V2(tr * 1.18f, tr * 3.7f) }, 12, true, true);
                    mb.Lathe(1, new[] { V2(tr * 1.25f, tr * 3.65f), V2(tr * 0.6f, tr * 5.2f), V2(0f, tr * 7.2f) }, 12, true, false);
                    mb.Sphere(2, new Vector3(0, tr * 7.4f, 0), Vector3.one * tr * 0.22f, 1);
                    // hanging pendant under the turret
                    mb.Lathe(0, new[] { V2(0f, -tr * 3.2f), V2(tr * 0.5f, -tr * 1.6f), V2(tr * 0.95f, -tr * 0.3f), V2(tr, 0f) }, 12, false, false);
                    mb.Lathe(2, new[] { V2(tr * 0.2f, -tr * 3.3f), V2(0f, -tr * 4.2f) }, 8);
                    mb.Sphere(2, new Vector3(0, -tr * 4.3f, 0), Vector3.one * tr * 0.16f, 1);
                    mb.ArchPatch(3, n * (tr + 0.03f) + Vector3.up * tr * 1.2f, new Vector3(-n.z, 0, n.x), Vector3.up, n, tr * 0.7f, tr * 1.5f, 6);
                    mb.Pop();
                }
            }
            SaveMeshPrefab("Castle", name, mb, "M_CastleWall", roofMat, "M_Gold", "M_GlowWindow");
        }

        /// <summary>
        /// Pastel Dream replacement for the central crystal: a grand octagonal keep with a huge gold-framed arched
        /// window, a second tier, a balustrade, an ogee rose-gold dome, an open lantern and a needle spire.
        /// Height matches the crystal (bodyH + pointH) so the star topper still sits on top.
        /// </summary>
        static void BuildGrandTower(string name, float R, float totalH, bool openDoor = false)
        {
            var mb = new MeshBuilder(4); // wall, roof, gold, glow
            float a0 = Mathf.PI / 8f; // facet 5 faces -Z (the front)
            float t1 = totalH * 0.38f, t2 = totalH * 0.56f, domeTop = totalH * 0.7f, lanTop = totalH * 0.78f;
            if (!openDoor) mb.LatheHard(0, new[] { V2(R * 1.12f, -2f), V2(R * 1.12f, 0.6f), V2(R, 0.9f), V2(R, t1) }, 8, false, false, null, a0);
            else
            {
                // the birthday hall (WFT_Builder_PartyHall.cs) lives inside: the body is built facet by facet, the front
                // facet gets a real arched doorway, and the reveal joins it to the hall's inner wall
                mb.LatheHard(0, new[] { V2(R * 1.12f, -2f), V2(R * 1.12f, 0.6f), V2(R, 0.9f) }, 8, false, false, null, a0);
                float apo = R * Mathf.Cos(Mathf.PI / 8f);
                for (int k = 0; k < 8; k++)
                    HallOctFacet(mb, 0, k, apo, HallFloorL, t1, HallDoorFacet(k) ? HallDoorHalfL : 0f, HallFloorL, HallDoorSpringL, false, a0);
                for (int k = 0; k < 8; k++)
                    if (HallDoorFacet(k)) HallDoorReveal(mb, 0, k, HallInApL, apo, HallDoorHalfL, HallFloorL, HallDoorSpringL, a0);
            }
            mb.LatheHard(0, new[] { V2(R * 1.1f, t1), V2(R * 1.1f, t1 + 0.8f), V2(R * 0.76f, t1 + 0.9f), V2(R * 0.76f, t2) }, 8, false, false, null, a0);
            mb.LatheHard(2, new[] { V2(R * 1.115f, t1 + 0.55f), V2(R * 1.115f, t1 + 0.8f) }, 8, false, false, null, a0);
            mb.LatheHard(0, new[] { V2(R * 0.84f, t2), V2(R * 0.84f, t2 + 0.6f), V2(R * 0.8f, t2 + 0.6f) }, 8, false, true, null, a0);
            float ap1 = R * Mathf.Cos(Mathf.PI / 8f), ap2 = R * 0.76f * Mathf.Cos(Mathf.PI / 8f);
            for (int k = 0; k < 8; k++)
            {
                float a = a0 + (k + 0.5f) * Mathf.PI / 4f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), right = new Vector3(-n.z, 0, n.x);
                bool front = k == 4 || k == 5 || k == 6;
                float fw = R * 0.62f;
                bool main = front && k == 5; // faces the castle gate: a door at the bottom, the window above it (seen through the gate)
                bool doorHere = openDoor && HallDoorFacet(k);   // (L4: the east facet k = 7 also opens into the hall)
                float winY = doorHere ? 7.95f : main ? t1 * 0.42f : front ? 2.2f : 4f;
                float winH = doorHere ? t1 * 0.36f : main ? t1 * 0.38f : t1 * 0.42f;
                ArchWindow(mb, 3, 2, n * (ap1 + 0.02f) + Vector3.up * winY, right, n, main || doorHere ? fw * 0.95f : fw * 0.8f, winH, true);
                if (doorHere)
                {
                    // gold frame around the open doorway (the arch of the hole is HallDoorHalfL wide, springing at HallDoorSpringL)
                    var fr = new List<Vector3>();
                    float dw = HallDoorHalfL + 0.1f, sp = HallDoorSpringL;
                    fr.Add(n * (ap1 + 0.05f) + Vector3.up * 0.9f - right * dw);
                    for (int q = 0; q <= 14; q++) { float aq = Mathf.PI - Mathf.PI * q / 14f; fr.Add(n * (ap1 + 0.05f) + Vector3.up * (sp + Mathf.Sin(aq) * dw) + right * (Mathf.Cos(aq) * dw)); }
                    fr.Add(n * (ap1 + 0.05f) + Vector3.up * 0.9f + right * dw);
                    mb.Tube(2, fr, 0.14f, 6);
                }
                else if (main)
                {
                    mb.ArchPatch(1, n * (ap1 + 0.03f) + Vector3.up * 0.9f, right, Vector3.up, n, R * 0.5f, 4.4f, 12);
                    var fr = new List<Vector3>();
                    float dw = R * 0.25f + 0.08f, sp = 0.9f + 4.4f - R * 0.25f;
                    fr.Add(n * (ap1 + 0.05f) + Vector3.up * 0.9f - right * dw);
                    for (int q = 0; q <= 12; q++) { float aq = Mathf.PI - Mathf.PI * q / 12f; fr.Add(n * (ap1 + 0.05f) + Vector3.up * (sp + Mathf.Sin(aq) * dw) + right * (Mathf.Cos(aq) * dw)); }
                    fr.Add(n * (ap1 + 0.05f) + Vector3.up * 0.9f + right * dw);
                    mb.Tube(2, fr, 0.12f, 6);
                }
                ArchWindow(mb, 3, 2, n * (ap2 + 0.02f) + Vector3.up * (t1 + 2.2f), right, n, R * 0.4f, (t2 - t1) * 0.55f, false);
            }
            // balustrade around the second tier
            for (int k = 0; k < 40; k++)
            {
                float a = k * Mathf.PI * 2f / 40f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R * 1.04f + Vector3.up * (t1 + 0.8f);
                mb.Push(p, Quaternion.identity, Vector3.one);
                mb.Lathe(0, new[] { V2(0.12f, 0f), V2(0.16f, 0.35f), V2(0.09f, 0.8f) }, 6);
                mb.Pop();
            }
            var rail = new List<Vector3>();
            for (int k = 0; k <= 40; k++) { float a = k * Mathf.PI * 2f / 40f; rail.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R * 1.04f + Vector3.up * (t1 + 1.65f)); }
            mb.Tube(2, rail, 0.09f, 5);
            // ogee dome
            float db = t2 + 0.6f;
            var dome = new List<Vector2>();
            for (int i = 0; i <= 14; i++)
            {
                float tt = i / 14f;
                float rr = R * 0.84f * (1f + 0.18f * Mathf.Sin(tt * Mathf.PI * 0.9f)) * Mathf.Pow(1f - tt, 0.85f) + R * 0.14f * tt;
                dome.Add(V2(rr, db + tt * (domeTop - db)));
            }
            mb.Lathe(1, dome, 32, true, false);
            mb.Lathe(2, new[] { V2(R * 0.9f, db + 0.2f), V2(R * 0.9f, db + 0.45f) }, 32);
            // lantern
            float lr = R * 0.22f;
            mb.Lathe(0, new[] { V2(lr, domeTop - 0.2f), V2(lr, lanTop) }, 8, false, false, null, true, a0);
            for (int k = 0; k < 8; k++)
            {
                float a = a0 + (k + 0.5f) * Mathf.PI / 4f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                mb.ArchPatch(3, n * (lr * Mathf.Cos(Mathf.PI / 8f) + 0.03f) + Vector3.up * (domeTop + 0.2f), new Vector3(-n.z, 0, n.x), Vector3.up, n, lr * 0.6f, (lanTop - domeTop) * 0.7f, 8);
            }
            mb.Lathe(2, new[] { V2(lr * 1.25f, lanTop), V2(lr * 1.25f, lanTop + 0.3f) }, 12, false, true);
            // needle spire with gold rings
            mb.Lathe(1, new[] { V2(lr * 1.1f, lanTop + 0.25f), V2(lr * 0.45f, lanTop + (totalH - lanTop) * 0.5f), V2(0f, totalH) }, 16, true, false);
            foreach (float f in new[] { 0.3f, 0.6f })
                mb.Sphere(2, new Vector3(0, lanTop + (totalH - lanTop) * f, 0), Vector3.one * lr * (0.75f - f * 0.6f), 1);
            // pinnacles on the tier corners
            for (int k = 0; k < 8; k++)
            {
                float a = a0 + k * Mathf.PI / 4f;
                Pinnacle(mb, 1, 2, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R * 1.06f + Vector3.up * t1, 0.32f, 3.2f);
                Pinnacle(mb, 1, 2, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R * 0.8f + Vector3.up * (t2 + 0.6f), 0.24f, 2.4f);
            }
            SaveMeshPrefab("Castle", name, mb, "M_CastleWall", "M_RoofPink", "M_Gold", "M_GlowWindow");
        }

        /// <summary>Pastel Dream replacement for the side crystals: slender octagonal spire towers.</summary>
        static void BuildSpireTower(string name, float R, float totalH, string roofMat)
        {
            var mb = new MeshBuilder(4);
            float a0 = Mathf.PI / 8f;
            float body = totalH * 0.55f, lan = body + R * 1.2f;
            mb.LatheHard(0, new[] { V2(R * 1.15f, -2f), V2(R * 1.15f, 0.5f), V2(R, 0.8f), V2(R * 0.94f, body - 0.6f), V2(R * 1.12f, body), V2(R * 1.12f, body + 0.4f) }, 8, false, true, null, a0);
            mb.LatheHard(2, new[] { V2(R * 1.13f, body + 0.15f), V2(R * 1.13f, body + 0.35f) }, 8, false, false, null, a0);
            float ap = R * 0.97f * Mathf.Cos(Mathf.PI / 8f);
            for (int k = 0; k < 8; k += 2)
            {
                float a = a0 + (k + 0.5f) * Mathf.PI / 4f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                ArchWindow(mb, 3, 2, n * (ap + 0.02f) + Vector3.up * body * 0.45f, new Vector3(-n.z, 0, n.x), n, R * 0.5f, R * 1.3f, false);
            }
            float lr = R * 0.62f;
            mb.Lathe(0, new[] { V2(lr, body + 0.4f), V2(lr, lan) }, 8, false, false, null, true, a0);
            for (int k = 0; k < 8; k++)
            {
                float a = a0 + (k + 0.5f) * Mathf.PI / 4f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                mb.ArchPatch(3, n * (lr * Mathf.Cos(Mathf.PI / 8f) + 0.03f) + Vector3.up * (body + 0.6f), new Vector3(-n.z, 0, n.x), Vector3.up, n, lr * 0.55f, (lan - body) * 0.65f, 8);
            }
            mb.Lathe(2, new[] { V2(lr * 1.15f, lan), V2(lr * 1.15f, lan + 0.25f) }, 12, false, true);
            mb.Lathe(1, new[] { V2(lr * 1.2f, lan + 0.2f), V2(lr * 0.55f, lan + (totalH - lan) * 0.45f), V2(0f, totalH) }, 16, true, false);
            mb.Sphere(2, new Vector3(0, totalH + 0.2f, 0), Vector3.one * 0.25f, 1);
            mb.Lathe(2, new[] { V2(0.06f, totalH + 0.3f), V2(0f, totalH + 1.6f) }, 6);
            for (int k = 0; k < 4; k++)
            {
                float a = Mathf.PI / 4f + k * Mathf.PI / 2f;
                Pinnacle(mb, 1, 2, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R * 1.05f + Vector3.up * (body + 0.4f), 0.2f, 2.0f);
            }
            SaveMeshPrefab("Castle", name, mb, "M_CastleWall", roofMat, "M_Gold", "M_GlowWindow");
        }

        static void BuildCrystal(string name, float R, float bodyH, float pointH, string mat, int seed)
        {
            var mb = new MeshBuilder(3); // crystal, gold, glow
            mb.Lathe(0, new[] { V2(R, -2f), V2(R, bodyH), V2(0f, bodyH + pointH) }, 6, false, false, null, true);
            mb.Lathe(1, new[] { V2(R * 1.05f, bodyH - 0.7f), V2(R * 1.05f, bodyH - 0.1f) }, 6, false, false, null, true);
            mb.Lathe(1, new[] { V2(R * 1.05f, bodyH * 0.35f), V2(R * 1.05f, bodyH * 0.35f + 0.35f) }, 6, false, false, null, true);
            var rnd = new System.Random(seed);
            // small crystal shards hugging the base
            for (int i = 0; i < 3; i++)
            {
                float a = 0.6f + i * 2.1f + (float)rnd.NextDouble() * 0.5f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R * 0.9f;
                var rot = Quaternion.Euler(Mathf.Sin(a) * 9f, (float)rnd.NextDouble() * 60f, -Mathf.Cos(a) * 9f);
                float s = 0.32f + 0.12f * (float)rnd.NextDouble();
                mb.Push(p, rot, Vector3.one);
                mb.Lathe(0, new[] { V2(R * s, -1f), V2(R * s, bodyH * s * 1.3f), V2(0f, bodyH * s * 1.3f + pointH * s) }, 6, false, false, null, true);
                mb.Pop();
            }
            // arched windows on three front facets (facet normals at 30 + k*60 deg; front = -Z = 270 deg)
            float apo = R * Mathf.Cos(Mathf.PI / 6f);
            foreach (float deg in new[] { 210f, 270f, 330f })
            {
                float a = deg * Mathf.Deg2Rad;
                Vector3 n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 right = new Vector3(-n.z, 0, n.x);
                float ww = R * 0.42f;
                mb.ArchPatch(2, n * (apo + 0.05f) + Vector3.up * bodyH * 0.5f, right, Vector3.up, n, ww, ww * 2.4f);
                mb.ArchPatch(2, n * (apo + 0.05f) + Vector3.up * bodyH * 0.12f, right, Vector3.up, n, ww * 0.8f, ww * 1.8f);
            }
            SaveMeshPrefab("Castle", name, mb, mat, "M_Gold", "M_GlowWindow");
        }

        static void BuildWall(string name, float len, float h, float thick)
        {
            var mb = new MeshBuilder(3); // wall, trim, glow
            mb.Box(0, new Vector3(0, h * 0.5f - 1f, 0), new Vector3(len, h + 2f, thick));
            var cap = new List<Vector3> { new Vector3(-len * 0.5f, h, 0), new Vector3(len * 0.5f, h, 0) };
            mb.Tube(1, cap, thick * 0.62f, 12);
            // little balusters and a rail along the wall top
            int nb = Mathf.Max(4, Mathf.RoundToInt(len / 0.7f));
            for (int i = 0; i <= nb; i++)
            {
                float x = -len * 0.5f + len * i / nb;
                mb.Push(new Vector3(x, h + thick * 0.5f, 0), Quaternion.identity, Vector3.one);
                mb.Lathe(1, new[] { V2(0.13f, 0f), V2(0.18f, 0.3f), V2(0.1f, 0.75f) }, 6);
                mb.Pop();
            }
            mb.Tube(1, new List<Vector3> { new Vector3(-len * 0.5f, h + thick * 0.5f + 0.8f, 0), new Vector3(len * 0.5f, h + thick * 0.5f + 0.8f, 0) }, 0.1f, 6);
            var band = new List<Vector3> { new Vector3(-len * 0.5f, h * 0.22f, -thick * 0.5f - 0.05f), new Vector3(len * 0.5f, h * 0.22f, -thick * 0.5f - 0.05f) };
            mb.Tube(1, band, 0.14f, 6);
            int n = Mathf.Max(1, Mathf.FloorToInt(len / 4f));
            for (int i = 0; i < n; i++)
            {
                float x = -len * 0.5f + len * (i + 0.5f) / n;
                mb.ArchPatch(2, new Vector3(x, h * 0.38f, -thick * 0.5f - 0.03f), Vector3.right, Vector3.up, Vector3.back, 1.0f, 2.3f);
                mb.ArchPatch(2, new Vector3(x, h * 0.38f, thick * 0.5f + 0.03f), Vector3.right, Vector3.up, Vector3.forward, 1.0f, 2.3f);
            }
            SaveMeshPrefab("Castle", name, mb, "M_CastleWall", "M_StoneCream", "M_GlowWindow");
        }

        static void BuildGate(string name)
        {
            // Gatehouse with an OPEN archway: the coaster's end station runs through it into the courtyard.
            // Local units (the castle is scaled 1.3): floor y = 0 is the top of the castle base, front face z = -1.5.
            var mb = new MeshBuilder(5); // wall, trim, door, gold, glow
            float len = 12.4f, h = 11f, th = 3f;
            float ow = 2.8f, spring = 4.4f, archTop = spring + ow;   // passage half width, springing, crown (7.2)
            float zf = -th * 0.5f, zb = th * 0.5f;
            float pierW = len * 0.5f - ow;
            foreach (float sg in new[] { -1f, 1f })
                mb.Box(0, new Vector3(sg * (ow + pierW * 0.5f), h * 0.5f - 1f, 0), new Vector3(pierW, h + 2f, th));
            mb.Box(0, new Vector3(0, (archTop + h + 1f) * 0.5f, 0), new Vector3(ow * 2f, h + 1f - archTop, th));
            mb.Tube(1, new List<Vector3> { new Vector3(-len * 0.5f, h, 0), new Vector3(len * 0.5f, h, 0) }, th * 0.55f, 12);
            // spandrels (front and back) and the barrel vault of the passage (cream, catches the warm lantern light)
            const int seg = 18;
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.PI * i / seg, a1 = Mathf.PI * (i + 1) / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * ow, spring + Mathf.Sin(a0) * ow, 0f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * ow, spring + Mathf.Sin(a1) * ow, 0f);
                foreach (float zz in new[] { zf, zb })
                    mb.QuadFacing(0, new Vector3(p0.x, p0.y, zz), new Vector3(p1.x, p1.y, zz), new Vector3(p1.x, archTop, zz), new Vector3(p0.x, archTop, zz), new Vector3(0, 0, Mathf.Sign(zz)));
                Vector3 nIn = (new Vector3(0, spring, 0) - (p0 + p1) * 0.5f).normalized;
                mb.QuadFacing(1, p0 + Vector3.forward * zf, p1 + Vector3.forward * zf, p1 + Vector3.forward * zb, p0 + Vector3.forward * zb, nIn);
            }
            // cream threshold slab
            mb.Box(1, new Vector3(0, 0.03f, 0), new Vector3(ow * 2f, 0.06f, th + 0.6f));
            // the two door leaves stand open, folded back against the passage walls
            foreach (float sg in new[] { -1f, 1f })
            {
                mb.Box(2, new Vector3(sg * (ow - 0.09f), 2.45f, zf + 0.12f + 1.38f), new Vector3(0.14f, 4.9f, 2.76f));
                for (int k = 0; k < 3; k++)
                    mb.Tube(3, new List<Vector3> { new Vector3(sg * (ow - 0.17f), 0.9f + k * 1.6f, zf + 0.25f), new Vector3(sg * (ow - 0.17f), 0.9f + k * 1.6f, zb - 0.35f) }, 0.06f, 6);
                mb.Sphere(3, new Vector3(sg * (ow - 0.2f), 2.5f, zb - 0.6f), Vector3.one * 0.13f, 1);
            }
            // gold arch frames on both faces
            foreach (float zz in new[] { zf - 0.05f, zb + 0.05f })
            {
                var arch = new List<Vector3> { new Vector3(-ow - 0.12f, 0f, zz) };
                for (int i = 0; i <= 20; i++)
                {
                    float a = Mathf.PI - Mathf.PI * i / 20f;
                    arch.Add(new Vector3(Mathf.Cos(a) * (ow + 0.12f), spring + Mathf.Sin(a) * (ow + 0.12f), zz));
                }
                arch.Add(new Vector3(ow + 0.12f, 0f, zz));
                mb.Tube(3, arch, 0.16f, 6);
            }
            // two lanterns hanging from the vault crown (well above the train)
            foreach (float z in new[] { -0.75f, 0.75f })
            {
                mb.Tube(3, new List<Vector3> { new Vector3(0, archTop - 0.02f, z), new Vector3(0, 6.35f, z) }, 0.03f, 4);
                mb.Push(new Vector3(0, 0, z), Quaternion.identity, Vector3.one);
                mb.LatheHard(3, new[] { V2(0.32f, 6.22f), V2(0.32f, 6.3f), V2(0.04f, 6.42f) }, 8);
                mb.Pop();
                mb.Sphere(4, new Vector3(0, 5.95f, z), Vector3.one * 0.3f, 1);
            }
            // rose window
            float zw = zf - 0.03f;
            var rose = new List<Vector3>();
            for (int i = 0; i < 24; i++) { float a = i * Mathf.PI * 2f / 24f; rose.Add(new Vector3(Mathf.Cos(a) * 1.1f, 9f + Mathf.Sin(a) * 1.1f, zw)); }
            mb.Fan(4, new Vector3(0, 9f, zw), rose, Vector3.back);
            var ring = new List<Vector3>();
            for (int i = 0; i <= 24; i++) { float a = i * Mathf.PI * 2f / 24f; ring.Add(new Vector3(Mathf.Cos(a) * 1.25f, 9f + Mathf.Sin(a) * 1.25f, zw - 0.05f)); }
            mb.Tube(3, ring, 0.1f, 6);
            SaveMeshPrefab("Castle", name, mb, "M_CastleWall", "M_StoneCream", "M_Door", "M_Gold", "M_GlowWindow");
        }

        static void BuildCastleBase(string name)
        {
            var mb = new MeshBuilder(4); // lavender stone, snow, cream trim, cream stairs
            int seg = 72;
            mb.Push(Vector3.zero, Quaternion.identity, new Vector3(34f, 1f, 24f));
            mb.Lathe(0, new[] { V2(1f, -3f), V2(1f, 5f) }, seg);
            mb.Lathe(1, new[] { V2(1f, 5f), V2(0f, 5f) }, seg);
            mb.Lathe(2, new[] { V2(1.012f, 4.55f), V2(1.012f, 5.12f) }, seg);
            mb.Lathe(2, new[] { V2(1.006f, 0.4f), V2(1.006f, 0.8f) }, seg);
            mb.Pop();
            mb.Push(Vector3.zero, Quaternion.identity, new Vector3(26f, 1f, 17f));
            mb.Lathe(0, new[] { V2(1f, 4.9f), V2(1f, 9f) }, seg);
            mb.Lathe(1, new[] { V2(1f, 9f), V2(0f, 9f) }, seg);
            mb.Lathe(2, new[] { V2(1.015f, 8.55f), V2(1.015f, 9.12f) }, seg);
            mb.Pop();
            // grand stairs
            for (int k = 0; k < 10; k++)
            {
                float topY = (k + 1) * 0.5f;
                float z0 = -33f + k * 0.9f;
                mb.Box(3, new Vector3(0, (topY - 1.5f) * 0.5f, z0 + 0.45f + (9 - k) * 0f), new Vector3(10f, topY + 1.5f, 0.9f));
            }
            for (int k = 0; k < 8; k++)
            {
                float topY = 5f + (k + 1) * 0.5f;
                float z0 = -23.4f + k * 0.8f;
                mb.Box(3, new Vector3(0, (topY + 4.5f) * 0.5f, z0 + 0.4f), new Vector3(9f, topY - 4.5f, 0.8f));
            }
            // stair rails on gold posts
            foreach (float s in new[] { -1f, 1f })
            {
                mb.Tube(2, new List<Vector3> { new Vector3(s * 5.4f, 1.3f, -33f), new Vector3(s * 5.4f, 6.3f, -24f) }, 0.13f, 8);
                mb.Tube(2, new List<Vector3> { new Vector3(s * 5.4f, 6.3f, -23.4f), new Vector3(s * 5.4f, 10.3f, -17f) }, 0.13f, 8);
                foreach (var p in new[] { new Vector3(s * 5.4f, 0f, -33f), new Vector3(s * 5.4f, 5f, -24f), new Vector3(s * 5.4f, 9f, -17f) })
                {
                    mb.Push(p, Quaternion.identity, Vector3.one);
                    mb.LatheHard(0, new[] { V2(0.35f, -0.5f), V2(0.35f, 1.1f), V2(0.45f, 1.2f), V2(0.45f, 1.35f) }, 12, false, true);
                    mb.Sphere(2, new Vector3(0, 1.6f, 0), Vector3.one * 0.25f, 1);
                    mb.Pop();
                }
            }
            SaveMeshPrefab("Castle", name, mb, "M_StoneLavender", "M_SnowBright", "M_StoneCream", "M_StoneCream");
        }
    }
}
