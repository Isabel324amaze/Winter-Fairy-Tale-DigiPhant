// Winter Fairy Tale - boss "giant" (station 4): a towering low-poly crystal fire giant.
// Boss form: flat-shaded coral / salmon / peach / gold facets (every triangle has its own vertices and picks one of
// four body materials), long planted legs, breathing torso with a glowing chest core, mask head with white slanted
// eyes and a flame crest (gold base, cyan / white heart), violet hands cradling a glowing orb, and eight flat flame
// ribbons that grow from the back and end in spirals (each ribbon = base part + tip part, so it sways and curls).
// Friendly form: a small peach faceted boy with swept-back coral flame hair, closed happy eyes, a pearl on the chest
// and violet mittens on the lap bar.
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        const string GiantMCoral = "M_Boss_Giant_Coral", GiantMSalmon = "M_Boss_Giant_Salmon", GiantMPeach = "M_Boss_Giant_Peach",
            GiantMGold = "M_Boss_Giant_Gold", GiantMGlow = "M_Boss_Giant_Glow", GiantMCyan = "M_Boss_Giant_Cyan",
            GiantMHand = "M_Boss_Giant_Hand", GiantMLine = "M_Boss_Giant_Line";
        static readonly string[] GiantBodyMats = { GiantMCoral, GiantMSalmon, GiantMPeach, GiantMGold };

        static void BossGiantMaterials()
        {
            GiantWarm(Satin(GiantMCoral, new Color(0.98f, 0.44f, 0.33f), 0.4f, 0f, 0.5f, 0.2f, 0.3f));
            GiantWarm(Satin(GiantMSalmon, new Color(1.0f, 0.59f, 0.45f), 0.4f, 0f, 0.5f, 0.2f, 0.3f));
            GiantWarm(Satin(GiantMPeach, new Color(1.0f, 0.78f, 0.65f), 0.35f, 0f, 0.5f, 0.1f, 0.35f));
            GiantWarm(Satin(GiantMGold, new Color(1.0f, 0.85f, 0.47f), 0.35f, 0.1f, 0.5f, 0.1f, 0.35f));
            var hand = Satin(GiantMHand, new Color(0.54f, 0.40f, 0.93f), 0.5f, 0f, 0.5f, 0.4f, 0.4f);
            hand.SetColor("_ShadowTint", new Color(0.9f, 0.85f, 1.1f));
            var line = Satin(GiantMLine, new Color(0.46f, 0.16f, 0.24f), 0.2f, 0f, 0.1f, 0f, 0.4f);
            line.SetColor("_ShadowTint", new Color(0.9f, 0.8f, 0.9f));
            Glow(GiantMGlow, new Color(3.2f, 2.6f, 2.9f, 1f));     // eyes, orb, crest heart: white-pink
            Glow(GiantMCyan, new Color(0.45f, 1.75f, 2.1f, 1f));     // crest centre
        }

        static void GiantWarm(Material m)
        {
            m.SetColor("_ShadowTint", new Color(1.15f, 1.05f, 1.0f));     // fire crystal: the shaded side stays luminous coral, not brown
            m.SetColor("_RimColor", new Color(1.0f, 0.90f, 0.72f));
        }

        static void BuildBossGiant()
        {
            giantFacetN = 0; giantLightFn = null; giantSubFn = null;
            giantNoiseFreq = 1.1f;
            GiantBuildBoss();
            giantLightFn = null; giantSubFn = null;
            giantNoiseFreq = 9f;
            GiantBuildCute();
            giantLightFn = null; giantSubFn = null;
            Log("  giant: boss form " + GiantBoundsText(BossForm) + ", friendly form " + GiantBoundsText(CuteForm));
        }

        static string GiantBoundsText(Transform root)
        {
            Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
            int tris = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                tris += mesh.triangles.Length / 3;
                Matrix4x4 m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) { Vector3 p = m.MultiplyPoint3x4(v); mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
            }
            return tris + " triangles x " + mn.x.ToString("F2") + ".." + mx.x.ToString("F2") + " y " + mn.y.ToString("F2") + ".." + mx.y.ToString("F2")
                + " z " + mn.z.ToString("F2") + ".." + mx.z.ToString("F2");
        }

        // ================================================================== low-poly helpers
        static int giantFacetN;
        static float giantNoiseFreq = 1.1f, giantFacetContrast = 0.32f;
        static System.Func<Vector3, float> giantLightFn;   // optional: facet centre -> lightness 0..1
        static System.Func<Vector3, int> giantSubFn;       // optional: facet centre -> submesh (or -1)

        static Vector3 GiantV(float x, float y, float z) { return new Vector3(x, y, z); }

        static float GiantRnd(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393) ^ (uint)(b * 668265263) ^ (uint)(c * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777215f;
            }
        }

        /// <summary>One flat-shaded facet (own vertices). light 0 = coral ... 1 = gold; a little randomness per facet.</summary>
        static void GiantFacet(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 inside, float light, int seed, int forceSub)
        {
            if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-12f) return;
            Vector3 cen = (a + b + c) / 3f;
            int s = forceSub;
            if (s < 0 && giantSubFn != null) s = giantSubFn(cen);
            if (s < 0)
            {
                if (giantLightFn != null) light = giantLightFn(cen);
                // colour patches follow a slow noise (neighbouring facets agree), plus a little per-facet sparkle
                float v = light + 0.5f * WNoise.Fbm(cen * giantNoiseFreq + new Vector3(seed * 0.37f, seed * 0.11f, seed * 0.23f), 2, 7)
                    + (GiantRnd(seed, giantFacetN, 17) - 0.5f) * giantFacetContrast;
                s = v < 0.24f ? 0 : v < 0.48f ? 1 : v < 0.74f ? 2 : 3;
            }
            giantFacetN++;
            int ia = mb.V(a), ib = mb.V(b), ic = mb.V(c);
            mb.TriOutward(s, ia, ib, ic, mb.M.MultiplyPoint3x4(inside));
        }

        /// <summary>Skin between rings of equal point count. twist = odd rings are turned half a step (antiprism facets).
        /// capA / capB: &lt; 0 open, 0 flat, &gt; 0 pointed by that length.</summary>
        static void GiantLoft(MeshBuilder mb, List<Vector3[]> rings, IList<Vector3> centres, bool twist, float l0, float l1, int seed,
            float capA, float capB, int forceSub)
        {
            int n = rings.Count, m = rings[0].Length;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 inside = (centres[i] + centres[i + 1]) * 0.5f;
                float li = Mathf.Lerp(l0, l1, (i + 0.5f) / (n - 1));
                for (int j = 0; j < m; j++)
                {
                    int j1 = (j + 1) % m;
                    Vector3 A = rings[i][j], B = rings[i][j1], C = rings[i + 1][j1], D = rings[i + 1][j];
                    bool alt = twist ? (i % 2 == 1) : ((i + j) % 2 == 0);
                    if (alt) { GiantFacet(mb, A, B, C, inside, li, seed, forceSub); GiantFacet(mb, A, C, D, inside, li, seed, forceSub); }
                    else { GiantFacet(mb, A, B, D, inside, li, seed, forceSub); GiantFacet(mb, B, C, D, inside, li, seed, forceSub); }
                }
            }
            for (int e = 0; e < 2; e++)
            {
                float cap = e == 0 ? capA : capB;
                if (cap < 0f) continue;
                int i = e == 0 ? 0 : n - 1, k = e == 0 ? 1 : n - 2;
                Vector3 dir = (centres[i] - centres[k]).normalized;
                Vector3 apex = centres[i] + dir * cap, inside = (centres[i] + centres[k]) * 0.5f;
                for (int j = 0; j < m; j++) GiantFacet(mb, apex, rings[i][j], rings[i][(j + 1) % m], inside, e == 0 ? l0 : l1, seed, forceSub);
            }
        }

        /// <summary>Faceted limb along a path with elliptical rings (ra across, rb deep). fixedFrame = horizontal rings
        /// (across = X, deep = Z); otherwise the rings follow the path (parallel transport).</summary>
        static void GiantLimb(MeshBuilder mb, Vector3[] path, float[] ra, float[] rb, int sides, bool fixedFrame, bool twist, float jitter,
            float l0, float l1, int seed, float capA, float capB, int forceSub = -1)
        {
            int n = path.Length;
            var rings = new List<Vector3[]>();
            Vector3 n1 = Vector3.right, n2 = Vector3.forward, prev = Vector3.right;
            for (int i = 0; i < n; i++)
            {
                if (!fixedFrame)
                {
                    Vector3 t = i == 0 ? (path[1] - path[0]).normalized : i == n - 1 ? (path[n - 1] - path[n - 2]).normalized
                        : ((path[i + 1] - path[i]).normalized + (path[i] - path[i - 1]).normalized).normalized;
                    if (i == 0) n1 = Vector3.Cross(t, Mathf.Abs(t.z) > 0.9f ? Vector3.right : Vector3.forward).normalized;
                    else
                    {
                        n1 = prev - t * Vector3.Dot(prev, t);
                        n1 = n1.sqrMagnitude < 1e-8f ? prev : n1.normalized;
                    }
                    prev = n1;
                    n2 = Vector3.Cross(n1, t);
                }
                var ring = new Vector3[sides];
                float off = twist && i % 2 == 1 ? 0.5f : 0f;
                for (int j = 0; j < sides; j++)
                {
                    float a = (j + off) * Mathf.PI * 2f / sides;
                    float jr = 1f + jitter * (GiantRnd(seed, i, j) * 2f - 1f);
                    ring[j] = path[i] + (n1 * (Mathf.Cos(a) * ra[i]) + n2 * (Mathf.Sin(a) * rb[i])) * jr;
                }
                rings.Add(ring);
            }
            GiantLoft(mb, rings, path, twist, l0, l1, seed, capA, capB, forceSub);
        }

        /// <summary>Doubles the rings of a limb (Catmull-Rom midpoints) so the crystal gets more, smaller facets.</summary>
        static void GiantRefine(ref Vector3[] path, ref float[] ra, ref float[] rb)
        {
            int n = path.Length;
            var p = new Vector3[n * 2 - 1]; var a = new float[n * 2 - 1]; var b = new float[n * 2 - 1];
            for (int i = 0; i < n; i++)
            {
                p[i * 2] = path[i]; a[i * 2] = ra[i]; b[i * 2] = rb[i];
                if (i == n - 1) break;
                int i0 = Mathf.Max(i - 1, 0), i3 = Mathf.Min(i + 2, n - 1);
                p[i * 2 + 1] = (path[i] + path[i + 1]) * 0.5625f - (path[i0] + path[i3]) * 0.0625f;
                a[i * 2 + 1] = Mathf.Max(0.01f, (ra[i] + ra[i + 1]) * 0.5625f - (ra[i0] + ra[i3]) * 0.0625f);
                b[i * 2 + 1] = Mathf.Max(0.01f, (rb[i] + rb[i + 1]) * 0.5625f - (rb[i0] + rb[i3]) * 0.0625f);
            }
            path = p; ra = a; rb = b;
        }

        static readonly Vector3[] GiantIcoV =
        {
            new Vector3(-1f, 1.618034f, 0f), new Vector3(1f, 1.618034f, 0f), new Vector3(-1f, -1.618034f, 0f), new Vector3(1f, -1.618034f, 0f),
            new Vector3(0f, -1f, 1.618034f), new Vector3(0f, 1f, 1.618034f), new Vector3(0f, -1f, -1.618034f), new Vector3(0f, 1f, -1.618034f),
            new Vector3(1.618034f, 0f, -1f), new Vector3(1.618034f, 0f, 1f), new Vector3(-1.618034f, 0f, -1f), new Vector3(-1.618034f, 0f, 1f)
        };
        static readonly int[] GiantIcoF =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };

        /// <summary>Faceted crystal blob (flat-shaded icosphere, jittered): subdiv 0 = 20 facets, 1 = 80, 2 = 320.</summary>
        static void GiantGem(MeshBuilder mb, Vector3 centre, Vector3 radii, Quaternion rot, int subdiv, float jitter, float light, int seed, int forceSub = -1)
        {
            var t = new List<Vector3>();
            for (int f = 0; f < GiantIcoF.Length; f++) t.Add(GiantIcoV[GiantIcoF[f]].normalized);
            for (int s = 0; s < subdiv; s++)
            {
                var nt = new List<Vector3>(t.Count * 4);
                for (int f = 0; f < t.Count; f += 3)
                {
                    Vector3 a = t[f], b = t[f + 1], c = t[f + 2];
                    Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                t = nt;
            }
            var p = new Vector3[3];
            for (int f = 0; f < t.Count; f += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    Vector3 d = t[f + k];
                    float jr = 1f + jitter * (GiantRnd(Mathf.RoundToInt(d.x * 64f) + seed * 131, Mathf.RoundToInt(d.y * 64f), Mathf.RoundToInt(d.z * 64f)) * 2f - 1f);
                    p[k] = centre + rot * Vector3.Scale(d * jr, radii);
                }
                GiantFacet(mb, p[0], p[1], p[2], centre, light, seed, forceSub);
            }
        }

        /// <summary>Flat crystal ribbon along pts[i0..i1] (rhombus section: half width hw across the path inside the
        /// XY-ish plane, a zig-zag ridge front and back). plug = one extra, thinner row that hides inside the next piece.</summary>
        static void GiantRibbon(MeshBuilder mb, List<Vector3> pts, List<float> hw, int i0, int i1, Vector3 origin, float thick,
            float l0, float l1, int seed, bool plug, int forceSub = -1)
        {
            int n = pts.Count;
            int rows = i1 - i0 + 1 + (plug && i1 + 1 < n ? 1 : 0);
            var L = new Vector3[rows]; var R = new Vector3[rows]; var F = new Vector3[rows]; var B = new Vector3[rows]; var Cn = new Vector3[rows];
            for (int r = 0; r < rows; r++)
            {
                int i = i0 + r;
                Vector3 t = (pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(Vector3.forward, t);
                side = side.sqrMagnitude < 1e-6f ? Vector3.up : side.normalized;
                Vector3 nrm = Vector3.Cross(t, side).normalized;
                float w = hw[i] * (i > i1 ? 0.68f : 1f), h = w * thick;
                float zig = (i % 2 == 0 ? 1f : -1f) * 0.2f + (GiantRnd(seed, i, 5) - 0.5f) * 0.45f;
                float zag = (i % 2 == 0 ? -1f : 1f) * 0.2f + (GiantRnd(seed, i, 9) - 0.5f) * 0.45f;
                Vector3 c = pts[i] - origin;
                Cn[r] = c; L[r] = c - side * w; R[r] = c + side * w;
                F[r] = c + nrm * h + side * (w * zig); B[r] = c - nrm * h + side * (w * zag);
            }
            for (int r = 0; r < rows - 1; r++)
            {
                Vector3 inside = (Cn[r] + Cn[r + 1]) * 0.5f;
                float li = Mathf.Lerp(l0, l1, (i0 + r + 0.5f) / Mathf.Max(1, n - 1));
                bool alt = (i0 + r) % 2 == 0;
                GiantRibbonQuad(mb, L[r], F[r], F[r + 1], L[r + 1], inside, li + 0.2f, seed, alt, forceSub);     // one side of the ridge is lighter
                GiantRibbonQuad(mb, F[r], R[r], R[r + 1], F[r + 1], inside, li - 0.1f, seed, !alt, forceSub);
                GiantRibbonQuad(mb, R[r], B[r], B[r + 1], R[r + 1], inside, li - 0.1f, seed, alt, forceSub);
                GiantRibbonQuad(mb, B[r], L[r], L[r + 1], B[r + 1], inside, li + 0.1f, seed, !alt, forceSub);
            }
            if (rows >= 2)
            {
                Vector3 in0 = (Cn[0] + Cn[1]) * 0.5f, in1 = (Cn[rows - 1] + Cn[rows - 2]) * 0.5f;
                int e = rows - 1;
                GiantFacet(mb, L[0], F[0], R[0], in0, l0, seed, forceSub); GiantFacet(mb, L[0], R[0], B[0], in0, l0, seed, forceSub);
                GiantFacet(mb, L[e], F[e], R[e], in1, l1, seed, forceSub); GiantFacet(mb, L[e], R[e], B[e], in1, l1, seed, forceSub);
            }
        }

        static void GiantRibbonQuad(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, float light, int seed, bool alt, int forceSub)
        {
            if (alt) { GiantFacet(mb, a, b, c, inside, light, seed, forceSub); GiantFacet(mb, a, c, d, inside, light, seed, forceSub); }
            else { GiantFacet(mb, a, b, d, inside, light, seed, forceSub); GiantFacet(mb, b, c, d, inside, light, seed, forceSub); }
        }

        /// <summary>Leaf-shaped flame blade in the local XY plane (rotated by yaw around Y at 'root'): starts along
        /// angle a0 (degrees from +X), bends by turnDeg over its length.</summary>
        static void GiantBlade(MeshBuilder mb, Vector3 root, float yawDeg, float a0, float len, float turnDeg, float hw, float thick,
            float l0, float l1, int seed, int forceSub = -1, int steps = 6)
        {
            GiantBladeQ(mb, root, Quaternion.Euler(0f, yawDeg, 0f), a0, len, turnDeg, hw, thick, l0, l1, seed, forceSub, steps);
        }

        static void GiantBladeQ(MeshBuilder mb, Vector3 root, Quaternion rot, float a0, float len, float turnDeg, float hw, float thick,
            float l0, float l1, int seed, int forceSub = -1, int steps = 6, float u0 = 0.14f)
        {
            var pts = new List<Vector3>(); var ws = new List<float>();
            Vector2 p = Vector2.zero;
            float th = a0 * Mathf.Deg2Rad, dth = turnDeg * Mathf.Deg2Rad / steps;
            for (int i = 0; i <= steps; i++)
            {
                float u = (float)i / steps;
                pts.Add(new Vector3(p.x, p.y, 0f));
                ws.Add(i == steps ? 0f : hw * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * (u0 + (1f - u0) * u))), 0.8f));
                th += dth * 0.5f; p += new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * (len / steps); th += dth * 0.5f;
            }
            mb.Push(root, rot, Vector3.one);
            GiantRibbon(mb, pts, ws, 0, steps, Vector3.zero, thick, l0, l1, seed, false, forceSub);
            mb.Pop();
        }

        /// <summary>2D flame path: constant-curvature pieces (length, turn in degrees) followed by a shrinking spiral.</summary>
        static void GiantCurl(float a0Deg, float[] pieces, float spiralDeg, float r0, float r1, List<Vector2> pts, List<float> rad)
        {
            Vector2 p = Vector2.zero;
            float th = a0Deg * Mathf.Deg2Rad;
            pts.Add(p); rad.Add(99f);
            for (int k = 0; k + 1 < pieces.Length; k += 2)
            {
                float len = pieces[k], turn = pieces[k + 1] * Mathf.Deg2Rad;
                int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Max(len / 0.28f, Mathf.Abs(pieces[k + 1]) / 22f)));
                float r = Mathf.Abs(turn) > 1e-3f ? len / Mathf.Abs(turn) : 99f;
                for (int i = 0; i < n; i++)
                {
                    th += turn / n * 0.5f; p += new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * (len / n); th += turn / n * 0.5f;
                    pts.Add(p); rad.Add(r);
                }
            }
            float tot = Mathf.Abs(spiralDeg), sgn = Mathf.Sign(spiralDeg);
            int ns = Mathf.CeilToInt(tot / 23f);
            for (int i = 0; i < ns; i++)
            {
                float r = r0 * Mathf.Pow(r1 / r0, (i + 0.5f) / ns);
                float d = tot / ns * Mathf.Deg2Rad;
                th += sgn * d * 0.5f; p += new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * (r * d); th += sgn * d * 0.5f;
                pts.Add(p); rad.Add(r);
            }
        }

        /// <summary>One flame ribbon of the boss: base part (pivot at the root on the back) + tip part (pivot at the
        /// split), both swaying in the ribbon's own plane. Path given for the +X side; mirror flips it to -X.</summary>
        static void GiantFlameRibbon(Transform parent, Vector3 parentPivot, string name, Vector3 root, bool mirror, float a0, float[] pieces,
            float spiralDeg, float r0, float r1, float w0, float yaw, float zAmp, float split, int seed, float sway, float speed, float phase, float branch = 0f)
        {
            var p2 = new List<Vector2>(); var rad = new List<float>();
            GiantCurl(a0, pieces, spiralDeg, r0, r1, p2, rad);
            int n = p2.Count;
            var cum = new float[n];
            for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + Vector2.Distance(p2[i], p2[i - 1]);
            var pts = new List<Vector3>(); var hw = new List<float>();
            for (int i = 0; i < n; i++)
            {
                float u = cum[i] / cum[n - 1];
                float w = w0 * (0.8f + 0.2f * Mathf.SmoothStep(0f, 1f, u / 0.1f)) * (1f + 0.22f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u / 0.55f)))
                    * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(u, 1.6f)), 0.6f);
                hw.Add(Mathf.Min(w, 0.44f * rad[i]));
                pts.Add(new Vector3(mirror ? -p2[i].x : p2[i].x, p2[i].y, zAmp * Mathf.Sin(u * Mathf.PI * 1.5f)));
            }
            for (int pass = 0; pass < 2; pass++)                                  // soften the width where the spiral starts
                for (int i = 1; i < n - 1; i++) hw[i] = Mathf.Min(hw[i], (hw[i - 1] + hw[i] + hw[i + 1]) / 3f + 0.01f);
            hw[n - 1] = 0f;
            int k = Mathf.Clamp(Mathf.RoundToInt((n - 1) * split), 2, n - 3);
            float sgn = mirror ? -1f : 1f;

            var bm = new MeshBuilder(4);
            GiantRibbon(bm, pts, hw, 0, k, Vector3.zero, 0.24f, 0.2f, 0.55f, seed, true);
            if (branch > 0f)
            {
                // a side tongue of flame on the outer edge of the sweep
                int kb = Mathf.Clamp(Mathf.RoundToInt((n - 1) * branch), 1, k - 1);
                Vector3 d0 = pts[kb] - pts[kb - 1], d1 = pts[kb + 1] - pts[kb];
                float heading = Mathf.Atan2(d0.y + d1.y, d0.x + d1.x) * Mathf.Rad2Deg;
                float turnSign = Mathf.Sign(d0.x * d1.y - d0.y * d1.x);
                GiantBlade(bm, pts[kb] + new Vector3(0f, 0f, -0.03f), 0f, heading - turnSign * 30f, w0 * 2.6f, turnSign * 30f, w0 * 0.55f, 0.24f, 0.35f, 0.75f, seed + 900, -1, 5);
                int kc = Mathf.Clamp(Mathf.RoundToInt((n - 1) * (branch + 0.15f)), kb + 1, k - 1);
                if (kc > kb + 1)
                {
                    Vector3 e0 = pts[kc] - pts[kc - 1], e1 = pts[kc + 1] - pts[kc];
                    float h2 = Mathf.Atan2(e0.y + e1.y, e0.x + e1.x) * Mathf.Rad2Deg;
                    float ts2 = Mathf.Sign(e0.x * e1.y - e0.y * e1.x);
                    GiantBlade(bm, pts[kc] + new Vector3(0f, 0f, 0.03f), 0f, h2 - ts2 * 34f, w0 * 1.9f, ts2 * 36f, w0 * 0.45f, 0.24f, 0.4f, 0.85f, seed + 950, -1, 5);
                }
            }
            var bt = BossPart(parent, name, bm, root - parentPivot, GiantBodyMats);
            bt.localRotation = Quaternion.Euler(0f, sgn * yaw, 0f);
            BossMotion(bt, Vector3.zero, 1f, new Vector3(0f, sgn * 2.5f, sway), speed, default(Vector3), 2f, phase);

            var tm = new MeshBuilder(4);
            GiantRibbon(tm, pts, hw, k, n - 1, pts[k], 0.24f, 0.2f, 0.55f, seed + 500, false);
            var tt = BossPart(bt, name + "_Tip", tm, pts[k], GiantBodyMats);
            BossMotion(tt, Vector3.zero, 1f, new Vector3(0f, 0f, -sway * 1.7f), speed * 1.35f, default(Vector3), 2f, phase + 1.1f);
        }

        // ================================================================== boss form
        static void GiantBuildBoss()
        {
            // everything hangs under one static rig group (scaled so the crest tip ends up at 7.5 m)
            var rig = BossGroup(BossForm, "Rig", Vector3.zero);
            rig.localScale = Vector3.one * 0.915f;

            // ---------------- legs + pelvis: planted, never animated
            var lg = new MeshBuilder(4);
            foreach (float sx in new[] { -1f, 1f })
            {
                int sd = sx > 0f ? 11 : 12;
                var path = new[]
                {
                    GiantV(sx * 0.4f, 3.6f, 0f), GiantV(sx * 0.7f, 2.8f, 0.02f), GiantV(sx * 1.02f, 1.95f, 0.06f), GiantV(sx * 1.36f, 1.2f, 0.04f),
                    GiantV(sx * 1.68f, 0.58f, 0.04f), GiantV(sx * 1.9f, 0.22f, 0.1f), GiantV(sx * 1.98f, 0f, 0.14f)
                };
                float sxx = sx;
                giantLightFn = p => 0.42f - 0.55f * sxx * (p.x - sxx * (0.36f + (3.6f - p.y) * 0.45f)) + (p.z > 0f ? 0.08f : -0.05f);   // inner side lighter
                var lra = new[] { 0.44f, 0.43f, 0.35f, 0.42f, 0.54f, 0.72f, 0.80f }; var lrb = new[] { 0.4f, 0.38f, 0.31f, 0.37f, 0.46f, 0.66f, 0.76f };
                GiantRefine(ref path, ref lra, ref lrb);
                GiantLimb(lg, path, lra, lrb, 7, true, true, 0.07f, 0.3f, 0.55f, sd, -1f, 0f);
                giantLightFn = null;
                GiantGem(lg, GiantV(sx * 1.04f, 1.95f, 0.22f), GiantV(0.25f, 0.32f, 0.17f), Quaternion.identity, 0, 0.1f, 0.5f, sd + 20);          // knee
                GiantGem(lg, GiantV(sx * 2.5f, 0.22f, 0.5f), GiantV(0.55f, 0.22f, 0.34f), Quaternion.Euler(0f, -sx * 35f, 0f), 0, 0.1f, 0.5f, sd + 30); // toe
            }
            GiantLimb(lg, new[] { GiantV(0f, 3.95f, 0.02f), GiantV(0f, 3.62f, 0.06f), GiantV(0f, 3.3f, 0.1f), GiantV(0f, 2.95f, 0.12f) },
                new[] { 0.5f, 0.62f, 0.36f, 0.05f }, new[] { 0.36f, 0.42f, 0.3f, 0.05f }, 6, true, true, 0.06f, 0.35f, 0.7f, 15, 0f, 0.12f);
            BossPart(rig, "Legs", lg, Vector3.zero, GiantBodyMats);

            // ---------------- upper body: shifts its weight around the waist
            Vector3 U0 = GiantV(0f, 3.7f, 0f);
            var upper = BossGroup(rig, "Upper", U0);
            BossMotion(upper, new Vector3(0f, 0.045f, 0f), 1.1f, new Vector3(0f, 3.5f, 1.4f), 0.55f);

            // torso (breathes)
            Vector3 TP = GiantV(0f, 4.6f, 0f);
            var tb = new MeshBuilder(4);
            tb.Push(Matrix4x4.Translate(-TP));
            giantLightFn = p =>
            {
                float d = new Vector2(p.x, p.y - 4.75f).magnitude;
                return 0.22f + 0.62f * Mathf.Clamp01(1f - d / 1.0f) * (p.z > 0f ? 1f : 0.35f);
            };
            var tpath = new[] { GiantV(0f, 3.45f, 0f), GiantV(0f, 3.85f, 0f), GiantV(0f, 4.25f, 0.02f), GiantV(0f, 4.7f, 0.05f), GiantV(0f, 5.05f, 0.04f),
                    GiantV(0f, 5.28f, 0.02f), GiantV(0f, 5.42f, 0.02f), GiantV(0f, 5.66f, 0.04f) };
            var tra = new[] { 0.30f, 0.36f, 0.52f, 0.84f, 0.98f, 0.66f, 0.27f, 0.2f }; var trb = new[] { 0.26f, 0.29f, 0.38f, 0.50f, 0.50f, 0.40f, 0.24f, 0.2f };
            GiantRefine(ref tpath, ref tra, ref trb);
            GiantLimb(tb, tpath, tra, trb, 8, true, true, 0.06f, 0.3f, 0.3f, 21, 0f, 0f);
            foreach (float sx in new[] { -1f, 1f })
            {
                GiantGem(tb, GiantV(sx * 1.0f, 5.12f, 0f), GiantV(0.52f, 0.4f, 0.44f), Quaternion.Euler(0f, 0f, sx * 20f), 0, 0.14f, 0.35f, sx > 0f ? 22 : 23);    // shoulder
                GiantGem(tb, GiantV(sx * 0.42f, 4.86f, 0.34f), GiantV(0.42f, 0.34f, 0.24f), Quaternion.Euler(0f, 0f, -sx * 12f), 0, 0.1f, 0.6f, sx > 0f ? 24 : 25, 3); // chest plate: gold
            }
            giantLightFn = null;
            var torso = BossPart(upper, "Torso", tb, TP - U0, GiantBodyMats);
            BossMotion(torso, Vector3.zero, 1f, Vector3.zero, 1f, new Vector3(0.03f, 0.012f, 0.05f), 1.1f, 0.4f);

            // glowing chest core
            Vector3 CP = GiantV(0f, 4.86f, 0.5f);
            var cb = new MeshBuilder(1);
            {
                Vector3 cu = GiantV(0f, 0.25f, 0.02f), cd = GiantV(0f, -0.3f, 0f), cl = GiantV(-0.46f, 0.03f, -0.02f), cr = GiantV(0.46f, 0.03f, -0.02f), cf = GiantV(0f, 0f, 0.14f), cbk = GiantV(0f, 0f, -0.1f);
                GiantFacet(cb, cu, cl, cf, cbk, 0f, 0, 0); GiantFacet(cb, cu, cf, cr, cbk, 0f, 0, 0);
                GiantFacet(cb, cd, cl, cf, cbk, 0f, 0, 0); GiantFacet(cb, cd, cf, cr, cbk, 0f, 0, 0);
            }
            var core = BossPart(upper, "ChestCore", cb, CP - U0, "M_GlowWarm");
            BossMotion(core, Vector3.zero, 1f, Vector3.zero, 1f, new Vector3(0.12f, 0.12f, 0.1f), 2.2f, 0.3f);

            // ---------------- head (turns slowly) with mask face
            Vector3 HP = GiantV(0f, 5.5f, 0f);
            var headG = BossGroup(upper, "Head", HP - U0);
            headG.localScale = Vector3.one * 1.15f;
            BossMotion(headG, Vector3.zero, 1f, new Vector3(2.5f, 9f, 2f), 0.45f, default(Vector3), 2f, 0.8f);
            Vector3 hc = GiantV(0f, 0.5f, 0.05f);
            var hb = new MeshBuilder(6);     // 4 body, glow, line
            var hr = new List<Vector3[]>(); var hcs = new List<Vector3>();
            float[,] hd =
            {   //  y      b      a      zf     c      zb     zc
                { -0.52f, 0.03f, 0.02f, 0.03f, 0.02f, 0.03f, 0.14f },
                { -0.32f, 0.24f, 0.19f, 0.27f, 0.15f, 0.14f, 0f },
                { -0.05f, 0.47f, 0.41f, 0.33f, 0.30f, 0.30f, 0f },
                {  0.22f, 0.54f, 0.47f, 0.33f, 0.33f, 0.34f, 0f },
                {  0.40f, 0.40f, 0.33f, 0.27f, 0.26f, 0.30f, 0f },
                {  0.50f, 0.16f, 0.11f, 0.10f, 0.10f, 0.12f, 0f },
            };
            for (int i = 0; i < hd.GetLength(0); i++)
            {
                float y = hd[i, 0], b = hd[i, 1], a = hd[i, 2], zf = hd[i, 3], c = hd[i, 4], zb = hd[i, 5], zc = hd[i, 6];
                hr.Add(new[] { hc + GiantV(b, y, zc), hc + GiantV(a, y, zc + zf), hc + GiantV(-a, y, zc + zf), hc + GiantV(-b, y, zc), hc + GiantV(-c, y, zc - zb), hc + GiantV(c, y, zc - zb) });
                hcs.Add(hc + GiantV(0f, y, zc));
            }
            giantSubFn = p => p.z - hc.z > 0.2f ? 2 : -1;                      // the mask's front plate is plain peach
            GiantLoft(hb, hr, hcs, false, 0.25f, 0.5f, 31, 0f, 0f, -1);
            giantSubFn = null;
            foreach (float sx in new[] { -1f, 1f })
            {
                // slanted eye: dark socket + white glowing kite (outer corner high)
                Vector3 inner = hc + GiantV(sx * 0.055f, -0.03f, 0f), top = hc + GiantV(sx * 0.2f, 0.17f, 0f), outer = hc + GiantV(sx * 0.42f, 0.27f, 0f), bot = hc + GiantV(sx * 0.29f, 0.0f, 0f);
                Vector3 mid = (inner + top + outer + bot) * 0.25f;
                Vector3 zs = GiantV(0f, 0f, 0.337f), ze = GiantV(0f, 0f, 0.35f);
                System.Func<Vector3, Vector3> big = q => mid + (q - mid) * 1.24f + zs;
                int a0 = hb.V(big(inner)), a1 = hb.V(big(bot)), a2 = hb.V(big(outer)), a3 = hb.V(big(top));
                hb.TriFacing(0, a0, a1, a2, Vector3.forward); hb.TriFacing(0, a0, a2, a3, Vector3.forward);
                Vector3 apex = mid + GiantV(0f, 0f, 0.4f), back = mid + GiantV(0f, 0f, 0.3f);
                GiantFacet(hb, apex, inner + ze, bot + ze, back, 0f, 0, 4); GiantFacet(hb, apex, bot + ze, outer + ze, back, 0f, 0, 4);
                GiantFacet(hb, apex, outer + ze, top + ze, back, 0f, 0, 4); GiantFacet(hb, apex, top + ze, inner + ze, back, 0f, 0, 4);
                // brow fin
                GiantBlade(hb, hc + GiantV(sx * 0.48f, 0.2f, -0.02f), 0f, sx > 0f ? 42f : 138f, 0.62f, sx * 40f, 0.13f, 0.35f, 0.85f, 0.4f, sx > 0f ? 33 : 34);
            }
            // confident smirk
            var sm = new List<Vector3>();
            foreach (var q in new[] { V2(-0.085f, -0.235f), V2(-0.03f, -0.262f), V2(0.04f, -0.258f), V2(0.095f, -0.228f), V2(0.125f, -0.185f) })
                sm.Add(hc + GiantV(q.x, q.y, 0.27f + (q.y + 0.32f) / 0.27f * 0.06f + 0.008f));
            hb.Tube(5, sm, 0.019f, 5);
            BossPart(headG, "Mask", hb, Vector3.zero, GiantMCoral, GiantMSalmon, GiantMPeach, GiantMGold, GiantMGlow, GiantMLine);

            // flame crest: gold at the base, cyan / white heart
            Vector3 crestP = hc + GiantV(0f, 0.44f, -0.06f);
            var c1 = new MeshBuilder(4);
            GiantBlade(c1, Vector3.zero, 0f, 92f, 1.42f, -14f, 0.27f, 0.34f, 0.95f, 0.2f, 35, -1, 8);
            GiantBlade(c1, GiantV(0.1f, -0.04f, -0.14f), 0f, 80f, 1.0f, 16f, 0.2f, 0.34f, 0.8f, 0.15f, 42, -1, 6);
            GiantBlade(c1, GiantV(-0.12f, -0.04f, -0.14f), 0f, 103f, 0.86f, -18f, 0.18f, 0.34f, 0.8f, 0.15f, 47, -1, 6);
            var crest = BossPart(headG, "CrestMain", c1, crestP, GiantBodyMats);
            BossMotion(crest, Vector3.zero, 1f, new Vector3(0f, 0f, 5f), 2.2f, new Vector3(0.05f, 0.12f, 0f), 3f, 0.2f, true);
            var c2 = new MeshBuilder(2);
            GiantBladeQ(c2, Vector3.zero, Quaternion.Euler(-15f, 0f, 0f), 91f, 1.08f, -8f, 0.17f, 0.34f, 0f, 0f, 36, 0);
            GiantBladeQ(c2, GiantV(0f, 0.04f, 0.055f), Quaternion.Euler(-15f, 0f, 0f), 90f, 0.62f, 4f, 0.085f, 0.34f, 0f, 0f, 37, 1);
            var crestCore = BossPart(headG, "CrestCore", c2, hc + GiantV(0f, 0.2f, 0.33f), GiantMCyan, GiantMGlow);
            BossMotion(crestCore, Vector3.zero, 1f, new Vector3(0f, 0f, 4f), 3f, new Vector3(0.08f, 0.2f, 0f), 4f, 1.7f, true);
            foreach (float sx in new[] { -1f, 1f })
            {
                var c3 = new MeshBuilder(4);
                GiantBlade(c3, Vector3.zero, 0f, 90f - sx * 30f, sx > 0f ? 1.08f : 0.95f, sx * 34f, 0.19f, 0.34f, 0.9f, 0.05f, sx > 0f ? 38 : 39);
                GiantBlade(c3, GiantV(sx * 0.16f, -0.1f, -0.05f), 0f, 90f - sx * 62f, sx > 0f ? 0.7f : 0.82f, sx * 58f, 0.15f, 0.34f, 0.8f, 0f, sx > 0f ? 40 : 41);
                var cs = BossPart(headG, sx > 0f ? "CrestL" : "CrestR", c3, hc + GiantV(sx * 0.2f, 0.38f, -0.08f), GiantBodyMats);
                BossMotion(cs, Vector3.zero, 1f, new Vector3(0f, 0f, 9f), 2.6f, new Vector3(0f, 0.12f, 0f), 3.4f, sx > 0f ? 3.1f : 5.3f, true);
            }

            // ---------------- arms + violet hands around the orb
            Vector3 O = GiantV(0f, 4.95f, 1.24f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 S = GiantV(sx * 1.02f, 5.12f, 0f), W = GiantV(sx * 0.66f, 4.42f, 1.02f);
                var ab = new MeshBuilder(4);
                ab.Push(Matrix4x4.Translate(-S));
                var apath = new[] { S, GiantV(sx * 1.22f, 4.62f, 0.12f), GiantV(sx * 1.36f, 4.12f, 0.32f), GiantV(sx * 1.02f, 4.22f, 0.72f), W };
                var ara = new[] { 0.27f, 0.23f, 0.2f, 0.18f, 0.15f }; var arb = new[] { 0.27f, 0.23f, 0.2f, 0.18f, 0.15f };
                GiantRefine(ref apath, ref ara, ref arb);
                GiantLimb(ab, apath, ara, arb, 6, false, true, 0.06f, 0.3f, 0.55f, sx > 0f ? 43 : 44, -1f, 0f);
                GiantGem(ab, GiantV(sx * 1.4f, 4.08f, 0.28f), GiantV(0.24f, 0.24f, 0.24f), Quaternion.identity, 0, 0.14f, 0.5f, sx > 0f ? 45 : 46);   // elbow
                var arm = BossPart(upper, sx > 0f ? "ArmL" : "ArmR", ab, S - U0, GiantBodyMats);
                BossMotion(arm, Vector3.zero, 1f, new Vector3(2.5f, 0f, sx * 2f), 1.1f, default(Vector3), 2f, sx > 0f ? 0f : 0.6f);
                var hand = BossPart(arm, sx > 0f ? "HandL" : "HandR", GiantHandMesh(sx), W - S, GiantMHand);
                hand.localScale = Vector3.one * 1.3f;
                hand.localRotation = Quaternion.LookRotation(GiantV(-sx * 0.9f, 0f, 0.45f).normalized, GiantV(-sx * 0.3f, 0.9f, 0.3f).normalized);
                BossMotion(hand, Vector3.zero, 1f, new Vector3(6f, 0f, sx * 5f), 1.7f, default(Vector3), 2f, sx > 0f ? 0.5f : 1.4f);
            }
            var ob = new MeshBuilder(1);
            ob.Sphere(0, Vector3.zero, Vector3.one * 0.29f, 2);
            var orb = BossPart(upper, "Orb", ob, O - U0, GiantMGlow);
            BossMotion(orb, new Vector3(0f, 0.03f, 0f), 1.3f, Vector3.zero, 1f, new Vector3(0.1f, 0.1f, 0.1f), 2.6f);
            var sb = new MeshBuilder(1);
            sb.Star(0, Vector3.zero, Vector3.right, Vector3.up, Vector3.forward, 4, 0.5f, 0.055f, 0.03f);
            sb.Push(Vector3.zero, Quaternion.Euler(0f, 0f, 45f), Vector3.one);
            sb.Star(0, Vector3.zero, Vector3.right, Vector3.up, Vector3.forward, 4, 0.3f, 0.05f, 0.03f);
            sb.Pop();
            var star = BossPart(upper, "OrbStar", sb, O - U0, GiantMGlow);
            BossMotion(star, new Vector3(0f, 0.03f, 0f), 1.3f, Vector3.zero, 1f, new Vector3(0.15f, 0.15f, 0f), 2.6f, 0.9f, false, new Vector3(0f, 0f, 35f));

            // ---------------- flame ribbons (paths for the +X side; mirrored ones go to -X)
            GiantFlameRibbon(upper, U0, "FlameA", GiantV(0.62f, 5.15f, -0.28f), false, 68f, new[] { 1.7f, -12f }, -380f, 0.42f, 0.12f, 0.26f, 8f, 0.12f, 0.5f, 61, 5f, 0.9f, 0.0f);
            GiantFlameRibbon(upper, U0, "FlameB", GiantV(0.95f, 5.05f, -0.36f), false, 22f, new[] { 2.1f, -28f, 1.9f, -115f }, -380f, 0.6f, 0.15f, 0.37f, 20f, 0.2f, 0.5f, 62, 4.5f, 0.7f, 1.3f, 0.3f);
            GiantFlameRibbon(upper, U0, "FlameC", GiantV(0.5f, 4.45f, -0.30f), false, -32f, new[] { 1.9f, -18f, 1.2f, 60f }, 380f, 0.5f, 0.13f, 0.33f, 12f, 0.16f, 0.5f, 63, 5f, 0.85f, 2.6f, 0.28f);
            GiantFlameRibbon(upper, U0, "FlameD", GiantV(0.28f, 4.05f, -0.3f), false, -58f, new[] { 1.4f, -10f, 0.8f, 80f }, 360f, 0.35f, 0.1f, 0.25f, 18f, 0.1f, 0.5f, 64, 6f, 1.0f, 3.9f);
            GiantFlameRibbon(upper, U0, "FlameE", GiantV(-0.62f, 5.15f, -0.28f), true, 75f, new[] { 1.5f, 10f }, -380f, 0.38f, 0.11f, 0.25f, 8f, 0.12f, 0.5f, 65, 5f, 0.95f, 4.4f);
            GiantFlameRibbon(upper, U0, "FlameF", GiantV(-0.95f, 5.08f, -0.36f), true, 8f, new[] { 1.9f, 18f, 1.7f, 75f }, 380f, 0.54f, 0.14f, 0.36f, 18f, 0.2f, 0.5f, 66, 4.5f, 0.75f, 5.2f, 0.3f);
            GiantFlameRibbon(upper, U0, "FlameG", GiantV(-0.55f, 4.65f, -0.30f), true, -5f, new[] { 2.6f, -25f, 1.4f, -85f }, -380f, 0.54f, 0.14f, 0.34f, 13f, 0.18f, 0.5f, 67, 5f, 0.8f, 0.7f, 0.3f);
            GiantFlameRibbon(upper, U0, "FlameH", GiantV(-0.28f, 4.05f, -0.3f), true, -50f, new[] { 1.5f, 15f, 0.7f, 60f }, 360f, 0.35f, 0.1f, 0.25f, 18f, 0.1f, 0.5f, 68, 6f, 1.05f, 2.1f);

            // ---------------- little flame wisps floating by the feet
            Vector3[] ep = { GiantV(3.0f, 1.0f, 1.3f), GiantV(-3.2f, 1.5f, 0.9f), GiantV(-0.6f, 0.7f, 2.1f) };
            for (int i = 0; i < ep.Length; i++)
            {
                var eb = new MeshBuilder(4);
                float ws = 1f - 0.15f * i;
                GiantBlade(eb, GiantV(0f, -0.25f * ws, 0f), 0f, 90f, 0.62f * ws, 14f, 0.17f * ws, 0.3f, 0.95f, 0.4f, 71 + i, -1, 5);
                GiantBlade(eb, GiantV(0f, -0.25f * ws, 0f), 90f, 90f, 0.5f * ws, -12f, 0.15f * ws, 0.3f, 0.95f, 0.4f, 75 + i, -1, 5);
                var em = BossPart(rig, "Wisp" + (i + 1), eb, ep[i], GiantBodyMats);
                BossMotion(em, new Vector3(0f, 0.22f, 0f), 1.4f + 0.3f * i, new Vector3(8f, 0f, 8f), 1.9f, new Vector3(0.1f, 0.18f, 0.1f), 3f, 1.9f * i, false, new Vector3(0f, 40f + 15f * i, 0f));
            }
        }

        /// <summary>Violet claw hand: fingers along +Y, palm toward +Z, thumb on the +X * m side.</summary>
        static MeshBuilder GiantHandMesh(float m)
        {
            var mb = new MeshBuilder(1);
            GiantGem(mb, GiantV(0f, 0.2f, 0f), GiantV(0.22f, 0.26f, 0.11f), Quaternion.identity, 0, 0.08f, 0f, 41, 0);
            float[] fx = { -0.15f, -0.05f, 0.05f, 0.15f }, fa = { 24f, 8f, -8f, -24f }, fl = { 0.36f, 0.46f, 0.48f, 0.4f };
            for (int k = 0; k < 4; k++)
            {
                Quaternion q = Quaternion.Euler(0f, 0f, fa[k] * m);
                Vector3 b0 = GiantV(fx[k] * m, 0.36f, 0f);
                Vector3 d1 = q * GiantV(0f, 1f, 0.12f).normalized, d2 = q * GiantV(0f, 0.72f, 0.7f).normalized;
                Vector3 p1 = b0 + d1 * (fl[k] * 0.5f), p2 = p1 + d2 * (fl[k] * 0.5f);
                GiantLimb(mb, new[] { b0 - d1 * 0.08f, p1, p2 }, new[] { 0.085f, 0.075f, 0.045f }, new[] { 0.085f, 0.075f, 0.045f }, 4, false, false, 0f, 0f, 0f, 50 + k, -1f, 0.045f, 0);
            }
            Vector3 t0 = GiantV(0.15f * m, 0.12f, 0.03f), td1 = GiantV(0.75f * m, 0.55f, 0.25f).normalized, td2 = GiantV(0.3f * m, 0.7f, 0.65f).normalized;
            GiantLimb(mb, new[] { t0, t0 + td1 * 0.2f, t0 + td1 * 0.2f + td2 * 0.17f }, new[] { 0.092f, 0.08f, 0.048f }, new[] { 0.092f, 0.08f, 0.048f }, 4, false, false, 0f, 0f, 0f, 55, -1f, 0.045f, 0);
            return mb;
        }

        // ================================================================== friendly form (seat-point origin)
        /// <summary>Chunky faceted flame lock of the boy's hair along a cubic Bezier (flat toward the viewer, pointed tip).</summary>
        static void GiantLock(MeshBuilder mb, Vector3 origin, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float w, int seed, float l0, float l1)
        {
            const int n = 6;
            var path = new Vector3[n]; var ra = new float[n]; var rb = new float[n];
            float[] prof = { 0.86f, 1f, 0.94f, 0.76f, 0.5f, 0.24f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), u = 1f - t;
                path[i] = a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t) - origin;
                ra[i] = w * prof[i]; rb[i] = w * prof[i] * 0.62f;
            }
            GiantLimb(mb, path, ra, rb, 5, false, true, 0.05f, l0, l1, seed, 0f, w * 0.7f);
        }

        static void GiantBuildCute()
        {
            var body = BossGroup(CuteForm, "Body", Vector3.zero);
            BossMotion(body, new Vector3(0f, 0.012f, 0f), 3f, new Vector3(0f, 0f, 2.5f), 1.6f);

            // short chubby torso, arms forward to the lap bar (y 0.35, z 0.32), big mittens on the bar, chest pearl
            var tb = new MeshBuilder(3);     // peach, pearl, violet
            GiantLimb(tb, new[] { GiantV(0f, 0f, 0f), GiantV(0f, 0.08f, 0.005f), GiantV(0f, 0.2f, 0.01f), GiantV(0f, 0.31f, 0f), GiantV(0f, 0.37f, 0f), GiantV(0f, 0.45f, 0f) },
                new[] { 0.14f, 0.165f, 0.15f, 0.14f, 0.085f, 0.06f }, new[] { 0.12f, 0.14f, 0.125f, 0.105f, 0.075f, 0.06f }, 6, true, true, 0.03f, 0f, 0f, 81, 0f, 0f, 0);
            tb.Sphere(1, GiantV(0f, 0.255f, 0.118f), Vector3.one * 0.043f, 1);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 hp = GiantV(sx * 0.155f, 0.405f, 0.32f);
                GiantLimb(tb, new[] { GiantV(sx * 0.135f, 0.33f, 0f), GiantV(sx * 0.205f, 0.3f, 0.15f), GiantV(sx * 0.165f, 0.385f, 0.285f) }, new[] { 0.058f, 0.05f, 0.045f }, new[] { 0.058f, 0.05f, 0.045f },
                    5, false, true, 0.03f, 0f, 0f, sx > 0f ? 82 : 83, 0f, 0f, 0);
                GiantGem(tb, hp, GiantV(0.075f, 0.058f, 0.085f), Quaternion.identity, 1, 0.04f, 0f, 84, 2);                                         // mitten on the bar
                GiantGem(tb, hp + GiantV(-sx * 0.066f, -0.006f, -0.005f), GiantV(0.032f, 0.034f, 0.05f), Quaternion.identity, 0, 0.05f, 0f, 85, 2);   // thumb
            }
            BossPart(body, "Torso", tb, Vector3.zero, GiantMPeach, "M_Pearl", GiantMHand);

            // legs: forward along the cushion, under the bar, toes up; they kick a little
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 hip = GiantV(sx * 0.085f, 0.075f, 0.05f);
                var lb = new MeshBuilder(1);
                GiantLimb(lb, new[] { GiantV(0f, 0f, 0f), GiantV(sx * 0.02f, 0.03f, 0.22f), GiantV(sx * 0.04f, 0.035f, 0.4f) },
                    new[] { 0.076f, 0.066f, 0.055f }, new[] { 0.072f, 0.064f, 0.055f }, 5, false, true, 0.03f, 0f, 0f, sx > 0f ? 86 : 87, 0f, 0f, 0);
                GiantGem(lb, GiantV(sx * 0.045f, 0.065f, 0.45f), GiantV(0.06f, 0.085f, 0.065f), Quaternion.Euler(-15f, 0f, 0f), 0, 0.06f, 0f, 88, 0);   // foot, toes up
                var leg = BossPart(body, sx > 0f ? "LegL" : "LegR", lb, hip, GiantMPeach);
                BossMotion(leg, Vector3.zero, 1f, new Vector3(5f, 0f, 0f), 2.4f, default(Vector3), 2f, sx > 0f ? 0f : Mathf.PI);
            }

            // big round head
            var headG = BossGroup(body, "Head", GiantV(0f, 0.42f, 0f));
            BossMotion(headG, Vector3.zero, 1f, new Vector3(3f, 6f, 4f), 1.3f, default(Vector3), 2f, 0.7f);
            Vector3 hc = GiantV(0f, 0.2f, 0.02f), hr = GiantV(0.235f, 0.212f, 0.21f);
            System.Func<float, float, Vector3> face = (x, y) =>
                hc + GiantV(x, y, hr.z * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (hr.x * hr.x) - y * y / (hr.y * hr.y))) * 0.985f);
            var hb = new MeshBuilder(3);     // peach, line, salmon
            GiantGem(hb, hc, hr, Quaternion.identity, 1, 0f, 0f, 90, 0);
            foreach (float sx in new[] { -1f, 1f })
            {
                var eye = new List<Vector3>();
                for (int i = 0; i <= 6; i++) { float t = i / 3f - 1f; eye.Add(face(sx * 0.098f + t * 0.052f, -0.012f + 0.036f * (1f - t * t))); }
                hb.Tube(1, eye, 0.013f, 5);
                Vector3 bp = face(sx * 0.155f, -0.07f);
                Vector3 bn = new Vector3((bp.x - hc.x) / (hr.x * hr.x), (bp.y - hc.y) / (hr.y * hr.y), (bp.z - hc.z) / (hr.z * hr.z)).normalized;
                hb.Push(bp, Quaternion.LookRotation(bn), Vector3.one);
                hb.Sphere(2, Vector3.zero, GiantV(0.035f, 0.025f, 0.012f), 1);
                hb.Pop();
                GiantGem(hb, hc + GiantV(sx * 0.232f, -0.025f, -0.01f), GiantV(0.03f, 0.046f, 0.03f), Quaternion.identity, 0, 0.05f, 0f, 91, 0);   // ear
            }
            var smile = new List<Vector3>();
            for (int i = 0; i <= 6; i++) { float t = i / 3f - 1f; smile.Add(face(t * 0.045f, -0.078f - 0.026f * (1f - t * t))); }
            hb.Tube(1, smile, 0.011f, 5);
            BossPart(headG, "Face", hb, Vector3.zero, GiantMPeach, GiantMLine, GiantMSalmon);

            // hair: coral cap over the top and back of the head + chunky flame locks swept up, back and to one side (-X)
            var cap = new MeshBuilder(4);
            GiantGem(cap, hc + GiantV(0f, 0.065f, -0.05f), GiantV(0.243f, 0.2f, 0.22f), Quaternion.identity, 1, 0.05f, 0.14f, 92);
            foreach (float sx in new[] { -1f, 1f })
                GiantGem(cap, hc + GiantV(sx * 0.212f, 0.05f, 0.05f), GiantV(0.032f, 0.075f, 0.045f), Quaternion.Euler(0f, 0f, sx * 6f), 0, 0.05f, 0.14f, 106);   // sideburn tuft
            BossPart(headG, "HairCap", cap, Vector3.zero, GiantBodyMats);

            Vector3 pf = hc + GiantV(0f, 0.13f, 0.11f), pb = hc + GiantV(0f, 0.12f, -0.08f);
            var h1 = new MeshBuilder(4);
            GiantLock(h1, pf, hc + GiantV(0.15f, 0.10f, 0.12f), hc + GiantV(0.19f, 0.23f, 0.12f), hc + GiantV(0.12f, 0.335f, 0.08f), hc + GiantV(0.03f, 0.365f, 0.05f), 0.075f, 93, 0.2f, 0.55f);
            GiantLock(h1, pf, hc + GiantV(0.04f, 0.13f, 0.15f), hc + GiantV(0.05f, 0.29f, 0.16f), hc + GiantV(-0.06f, 0.37f, 0.10f), hc + GiantV(-0.17f, 0.385f, 0.06f), 0.085f, 94, 0.2f, 0.55f);
            GiantLock(h1, pf, hc + GiantV(-0.09f, 0.12f, 0.14f), hc + GiantV(-0.13f, 0.24f, 0.15f), hc + GiantV(-0.2f, 0.29f, 0.10f), hc + GiantV(-0.245f, 0.345f, 0.07f), 0.075f, 95, 0.2f, 0.55f);
            var hair1 = BossPart(headG, "HairFront", h1, pf, GiantBodyMats);
            BossMotion(hair1, Vector3.zero, 1f, new Vector3(4f, 0f, 4f), 2.4f, new Vector3(0f, 0.05f, 0f), 3f, 0.3f, true);
            var h2 = new MeshBuilder(4);
            GiantLock(h2, pb, hc + GiantV(0.10f, 0.15f, -0.02f), hc + GiantV(0.12f, 0.32f, -0.04f), hc + GiantV(-0.02f, 0.39f, -0.08f), hc + GiantV(-0.14f, 0.38f, -0.10f), 0.09f, 96, 0.16f, 0.5f);
            GiantLock(h2, pb, hc + GiantV(-0.04f, 0.15f, -0.06f), hc + GiantV(-0.08f, 0.30f, -0.08f), hc + GiantV(-0.2f, 0.31f, -0.12f), hc + GiantV(-0.25f, 0.375f, -0.12f), 0.085f, 97, 0.16f, 0.5f);
            GiantLock(h2, pb, hc + GiantV(0.0f, 0.10f, -0.16f), hc + GiantV(0.0f, 0.26f, -0.24f), hc + GiantV(-0.10f, 0.32f, -0.26f), hc + GiantV(-0.2f, 0.34f, -0.24f), 0.085f, 98, 0.16f, 0.5f);
            var hair2 = BossPart(headG, "HairTop", h2, pb, GiantBodyMats);
            BossMotion(hair2, Vector3.zero, 1f, new Vector3(5f, 0f, 4f), 2.8f, new Vector3(0f, 0.05f, 0f), 3.4f, 2.3f, true);
            var h3 = new MeshBuilder(4);
            GiantLock(h3, pb, hc + GiantV(0.17f, 0.08f, -0.10f), hc + GiantV(0.22f, 0.22f, -0.14f), hc + GiantV(0.16f, 0.32f, -0.18f), hc + GiantV(0.06f, 0.355f, -0.2f), 0.075f, 99, 0.16f, 0.5f);
            GiantLock(h3, pb, hc + GiantV(-0.16f, 0.04f, -0.08f), hc + GiantV(-0.23f, 0.08f, -0.12f), hc + GiantV(-0.265f, 0.16f, -0.14f), hc + GiantV(-0.26f, 0.25f, -0.13f), 0.06f, 100, 0.16f, 0.5f);
            var hair3 = BossPart(headG, "HairBack", h3, pb, GiantBodyMats);
            BossMotion(hair3, Vector3.zero, 1f, new Vector3(5f, 0f, 5f), 3.1f, new Vector3(0f, 0.05f, 0f), 3.8f, 4.1f, true);
        }
    }
}
