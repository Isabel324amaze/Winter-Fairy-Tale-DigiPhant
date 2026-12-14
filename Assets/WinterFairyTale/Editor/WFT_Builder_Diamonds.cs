// Winter Fairy Tale - collectible diamonds beside the roller coaster (reward items).
// Brilliant-cut gems (WFT_Diamond shader) float in gently arched trails of five on either side of the track,
// within arm's reach of the riders, their sparkly crowns turned toward the riders' eyes; bigger rose "reward"
// diamonds mark the lift crest, the loop tops, every boss-stop exit and the climb up the castle stairs.
// Each gem = root (trigger collider sized to reach the train + CollectibleDiamond) with an animated "Gem" child.
// Shared particle systems add star-flare twinkles and a pink glow; at runtime DiamondSparkleFX drives them from
// the uncollected gems only (collected gems lose their glow and flares).
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        static Shader diamondShader;
        const float DiamondSmall = 0.42f, DiamondBig = 0.85f;     // girdle radius (m)
        const float DiamondLateral = 0.85f, DiamondUp = 0.95f;     // offset beyond the rail half-gauge / along track up
        const float CarHalfWidth = 0.78f;                          // placeholder train body half width (incl. trim)

        static void LoadDiamondShader()
        {
            diamondShader = Shader.Find("WinterFairyTale/Diamond");
            if (diamondShader == null || ShaderUtil.ShaderHasError(diamondShader)) { Log("  WARN Diamond shader missing/error, using iridescent fallback"); diamondShader = null; }
        }

        static Material Diamond(string name, Color tint, float brightness, float fire, float sparkle)
        {
            if (diamondShader == null) return Iri(name, tint, 0.8f, 1.4f, 1.6f, 0.9f, 0.97f);
            var m = new Material(diamondShader) { name = name };
            m.SetColor("_Tint", tint);
            m.SetFloat("_Brightness", brightness);
            m.SetFloat("_Fire", fire);
            m.SetFloat("_Sparkle", sparkle);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        /// <summary>Diamond materials + their sparkle / glow particles (called from BuildMaterials, all looks).</summary>
        static void BuildDiamondMaterials()
        {
            Diamond("M_Diamond", new Color(1.0f, 0.82f, 0.91f), 1.2f, 1.0f, 6f);      // pink-white (most gems)
            Diamond("M_DiamondIce", new Color(0.84f, 0.92f, 1.0f), 1.2f, 1.1f, 6f);   // ice blue-white
            Diamond("M_DiamondRose", new Color(1.0f, 0.70f, 0.86f), 1.35f, 1.2f, 7f);  // big rose reward gem
            Fx("M_FX_DiamondStar", texs["T_Sparkle"], new Color(2.8f, 2.3f, 2.7f, 1f), true);
            Fx("M_FX_DiamondGlow", texs["T_SoftDot"], new Color(1.0f, 0.55f, 0.82f, 0.55f), false); // saturated pink: reads on white snow
        }

        /// <summary>Brilliant cut, girdle radius 1, girdle at y = 0: octagonal table, 8 star + 16 bezel/upper-girdle
        /// crown facets, a thin girdle band and a 16-facet pavilion down to the culet. Every triangle has its own
        /// vertices so the facets are flat-shaded.</summary>
        static Mesh DiamondMesh()
        {
            var mb = new MeshBuilder(1);
            const float crownH = 0.32f, tableR = 0.57f, girdle = 0.035f, pavilion = 0.86f;
            Vector3 centre = new Vector3(0f, -0.15f, 0f);
            System.Func<float, float, float, Vector3> P = (a, r, y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            System.Action<Vector3, Vector3, Vector3> tri = (a, b, c) => mb.TriOutward(0, mb.V(a), mb.V(b), mb.V(c), centre);
            float d8 = Mathf.PI / 4f, d16 = Mathf.PI / 8f;
            // table
            var table = new List<Vector3>();
            for (int k = 0; k < 8; k++) table.Add(P(k * d8, tableR, crownH));
            mb.Fan(0, new Vector3(0f, crownH, 0f), table, Vector3.up);
            // crown: star facet per table edge, two upper-girdle facets around every table corner
            for (int k = 0; k < 8; k++)
            {
                Vector3 t0 = P(k * d8, tableR, crownH), t1 = P((k + 1) * d8, tableR, crownH);
                Vector3 gPrev = P(k * d8 - d16, 1f, 0f), gK = P(k * d8, 1f, 0f), gNext = P(k * d8 + d16, 1f, 0f);
                tri(t0, t1, gNext);
                tri(t0, gPrev, gK);
                tri(t0, gK, gNext);
            }
            // girdle band
            for (int j = 0; j < 16; j++)
            {
                Vector3 a = P(j * d16, 1f, 0f), b = P((j + 1) * d16, 1f, 0f);
                Vector3 c = P((j + 1) * d16, 1f, -girdle), d = P(j * d16, 1f, -girdle);
                tri(a, b, c); tri(a, c, d);
            }
            // pavilion: lower-girdle facets to a mid ring, mains to the culet
            Vector3 culet = new Vector3(0f, -girdle - pavilion, 0f);
            for (int k = 0; k < 8; k++)
            {
                Vector3 m = P(k * d8 + d16, 0.5f, -girdle - pavilion * 0.55f);
                Vector3 g0 = P(k * d8, 1f, -girdle), g1 = P(k * d8 + d16, 1f, -girdle), g2 = P((k + 1) * d8, 1f, -girdle);
                tri(g0, g1, m); tri(g1, g2, m);
                Vector3 mPrev = P(k * d8 - d16, 0.5f, -girdle - pavilion * 0.55f);
                tri(g0, m, culet); tri(g0, culet, mPrev);
            }
            var mesh = mb.ToMesh("Diamond_Brilliant");
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/Diamond_Brilliant.asset");
            return mesh;
        }

        // trail layout along the track
        static int DiamondStep(CoasterData c) { return Mathf.Max(1, Mathf.RoundToInt(2.0f / c.sp)); }          // 2 m between gems
        static int DiamondGroupEvery(CoasterData c) { return Mathf.Max(DiamondStep(c) * 6, Mathf.RoundToInt(17f / c.sp)); }
        static int DiamondFirst(CoasterData c) { return Mathf.RoundToInt(10f / c.sp); }

        static void BuildCoasterDiamonds(CoasterData c, Transform parent)
        {
            var root = Group("Coaster_Diamonds", parent);
            var mesh = DiamondMesh();
            float g2 = c.file.gauge * 0.5f;
            float lateral = g2 + DiamondLateral;
            int stepIdx = DiamondStep(c);
            int groupEvery = DiamondGroupEvery(c);
            int guard = Mathf.RoundToInt(14f / c.sp);
            int platformPad = Mathf.RoundToInt(6f / c.sp);

            // solid things a gem must not sit in (the castle base is handled by CoasterGround: gems may float over the stairs)
            var blockers = new List<Bounds>();
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (mr.name == "Castle_Base" || mr.name.Contains("StringLights")) continue; // base: CoasterGround; lights: thin wires with huge bounds
                var t = mr.transform;
                while (t != null && t.name != "FairyCastle" && t.name != "ImportedCastle" && t.name != "PalaceHouse" && t.name != "GardenStatue"
                       && t.name != "ArchBridge" && t.name != "EntranceArch") t = t.parent;
                if (t != null) blockers.Add(mr.bounds);
            }

            System.Func<int, bool> nearPlatform = i =>
            {
                for (int d = -platformPad; d <= platformPad; d += 2)
                {
                    int j = c.closed ? ((i + d) % c.n + c.n) % c.n : Mathf.Clamp(i + d, 0, c.n - 1);
                    if (IsPlatformTag(c.tag[j])) return true;
                }
                return false;
            };
            var placed = new List<Vector3>();
            int rejGround = 0, rejTrack = 0, rejBlock = 0, rejNear = 0;
            System.Func<Vector3, int, float, bool> free = (p, i, rad) =>
            {
                if (p.y - rad < CoasterGround(p.x, p.z) + 0.35f) { rejGround++; return false; }
                if (LakeSDF(p.x, p.z) < 0f && p.y - rad < 0.6f) { rejGround++; return false; }
                for (int j = 0; j < c.n; j += 2)
                {
                    int di = Mathf.Abs(i - j);
                    if (c.closed) di = Mathf.Min(di, c.n - di);
                    if (di < guard || CoasterHidden(c, j)) continue;
                    if ((c.P[j] - p).sqrMagnitude < (2.2f + rad) * (2.2f + rad)) { rejTrack++; return false; } // other part of the track + train
                }
                foreach (var b in blockers) if (b.SqrDistance(p) < (rad + 0.4f) * (rad + 0.4f)) { rejBlock++; return false; }
                foreach (var q in placed) if ((q - p).sqrMagnitude < (rad + 0.5f) * (rad + 0.5f)) { rejNear++; return false; }
                return true;
            };

            var rng = new System.Random(4242); // own random stream: does not shift the shared one used by the vegetation
            var smallPts = new List<Vector3>();
            var bigPts = new List<Vector3>();
            int small = 0, big = 0, score = 0, bigTried = 0;
            System.Func<int, float, bool, float, bool> place = (i, side, isBig, upExtra) =>
            {
                float rad = isBig ? DiamondBig : DiamondSmall;
                if (CoasterHidden(c, i)) return false;              // walk span: nobody rides there
                if (isBig) { bigTried++; if (nearPlatform(i)) return false; }
                float lat = lateral + (isBig ? 0.45f : 0f);
                Vector3 p = c.P[i] + c.Rt[i] * side * lat + c.N[i] * (DiamondUp + (isBig ? 0.35f : 0f) + upExtra);
                if (!free(p, i, rad)) return false;
                placed.Add(p);
                var go = new GameObject(isBig ? "Diamond_Reward" : "Diamond");
                go.transform.SetParent(root, false);
                go.transform.position = p;
                // the animated visual: crown turned (60 %) toward the rider's eye, randomly spun around its own axis
                var gem = new GameObject("Gem");
                gem.transform.SetParent(go.transform, false);
                Vector3 eye = c.P[i] + c.N[i] * 1.4f;
                Vector3 toEye = (eye - p).normalized;
                Quaternion face = Quaternion.FromToRotation(Vector3.up, toEye);
                gem.transform.rotation = Quaternion.Slerp(Quaternion.identity, face, 0.6f) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                gem.transform.localScale = Vector3.one * rad;
                gem.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = gem.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mat(isBig ? "M_DiamondRose" : (small % 4 == 3 ? "M_DiamondIce" : "M_Diamond"));
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                // pick-up trigger on the (static) root, sized so it reaches a train-sized collider beside it
                var col = go.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = lat - CarHalfWidth + 0.35f;
                var cd = go.AddComponent<CollectibleDiamond>();
                cd.value = isBig ? 10 : 1;
                cd.trackS = Idx(c, i) * c.sp;
                cd.visual = gem.transform;
                cd.fxOffset = toEye * rad * 1.1f;               // flares sit in front of the gem as seen by the riders
                score += cd.value;
                if (isBig) { big++; bigPts.Add(p + cd.fxOffset); } else { small++; smallPts.Add(p + cd.fxOffset); }
                return true;
            };

            // ---- big reward diamonds first (the trails then keep clear of them)
            int crest = -1;                                        // lift crest (highest point that is not a platform)
            for (int i = 0; i < c.n; i++) if (!IsPlatformTag(c.tag[i]) && (crest < 0 || c.P[i].y > c.P[crest].y)) crest = i;
            if (crest >= 0) { place(crest, 1f, true, 0f); place(crest, -1f, true, 0f); }
            for (int k = 0; k < c.n; k++)                          // top of every loop
            {
                int i = Idx(c, k);
                if (c.tag[i] != "loop") continue;
                int a = k; while (k + 1 < c.n && c.tag[Idx(c, k + 1)] == "loop") k++;
                int top = a; for (int q = a; q <= k; q++) if (c.P[Idx(c, q)].y > c.P[Idx(c, top)].y) top = q;
                place(Idx(c, top), 1f, true, 0f);
            }
            foreach (var s in c.sections)                          // "boss beaten": a pair right after every launch out of a stop
                if (s.kind == "launch")
                {
                    int i = Idx(c, s.last + Mathf.RoundToInt(6f / c.sp));
                    if (c.closed || s.last + Mathf.RoundToInt(6f / c.sp) < c.n) { place(i, 1f, true, 0f); place(i, -1f, true, 0f); }
                }
            CoasterSection lastLift = null, lastStation = null;
            foreach (var s in c.sections) { if (s.kind == "lift") lastLift = s; if (s.kind == "station") lastStation = s; }
            if (lastLift != null && lastStation != null && lastStation != c.sections[0] && lastLift.last <= lastStation.first)
            {
                int mid = Idx(c, (lastLift.first + lastLift.last * 3) / 4);   // the climb up the castle stairs
                place(mid, 1f, true, 0f); place(mid, -1f, true, 0f);
            }

            // ---- trails of five on a gentle arch, alternating sides; every third trail on both sides
            var trails = new List<Vector3Int>();                   // x = first sample, y = gems placed, z = 1 if mirrored
            float sideSign = 1f;
            int g = 0;
            int startK = DiamondFirst(c), endK = c.n - Mathf.RoundToInt(2f / c.sp);
            for (int k0 = startK; k0 < endK; k0 += groupEvery, g++)
            {
                bool skip = false;
                for (int k = k0; k <= k0 + stepIdx * 4 && !skip; k++) if (k >= c.n || nearPlatform(Idx(c, k))) skip = true;
                if (skip) continue;
                bool mirrored = g % 3 == 2;
                int got = 0;
                for (int m = 0; m < 5; m++)
                {
                    int i = Idx(c, k0 + m * stepIdx);
                    float arch = 0.45f * Mathf.Sin(m * Mathf.PI / 4f);
                    if (place(i, sideSign, false, arch)) got++;
                    if (mirrored && place(i, -sideSign, false, arch)) got++;
                }
                trails.Add(new Vector3Int(k0, got, mirrored ? 1 : 0));
                sideSign = -sideSign;
            }

            // ---- twinkling star flares + a pink glow (baked for the editor previews; DiamondSparkleFX takes over in play mode)
            var all = new List<Vector3>(smallPts); all.AddRange(bigPts);
            if (all.Count > 0)
            {
                var fx = root.gameObject.AddComponent<DiamondSparkleFX>();
                // flares stay smaller than a trail of gems: bigger ones merged into a white blot over the track ahead of the rider
                fx.twinkle = DiamondTwinkle(root, "Diamond_Twinkle", smallPts, 0.7f, 1.4f, 0.05f, 0.6f);
                if (bigPts.Count > 0) fx.twinkleReward = DiamondTwinkle(root, "Diamond_Twinkle_Reward", bigPts, 1.8f, 3.0f, 0.09f, 1.6f);
                BillboardPoints(root, "Diamond_Glow", all, 2.2f, "M_FX_DiamondGlow", 0.08f);
                var glow = root.Find("Diamond_Glow").GetComponent<ParticleSystem>();
                glow.GetComponent<ParticleSystemRenderer>().minParticleSize = 0.004f;
                fx.glow = glow;
                fx.glowSize = 2.2f;
                fx.twinkleRate = 0.6f;
                fx.rewardTwinkleRate = 1.6f;
            }
            Log("  coaster diamonds: " + small + " small (1 pt) + " + big + " reward (10 pt) = " + (small + big) + " gems, " + score + " points (" + (bigTried - big) + " reward spots blocked/near platforms; skipped: ground " + rejGround + ", other track " + rejTrack + ", buildings " + rejBlock + ", spacing " + rejNear + ")");

            // ---- rider's-eye preview camera (Cam13): at the seat, 3.5 m before the straightest two-sided trail after the crest
            int best = -1; float bestScore = -2f;
            int ahead = Mathf.RoundToInt(25f / c.sp);
            foreach (var tr in trails)
            {
                int k0 = tr.x;
                if (k0 - Mathf.RoundToInt(4f / c.sp) < 0 || k0 + ahead >= c.n || (crest >= 0 && k0 < crest)) continue;
                bool loop = false;
                for (int q = k0 - Mathf.RoundToInt(4f / c.sp); q <= k0 + ahead && !loop; q++) if (c.tag[Idx(c, q)] == "loop") loop = true;
                if (loop) continue;
                float sc = Vector3.Dot(c.T[Idx(c, k0)], c.T[Idx(c, k0 + ahead)]) + (tr.z == 1 ? 1f : 0f) + tr.y * 0.01f;
                if (sc > bestScore) { bestScore = sc; best = k0; }
            }
            if (best >= 0 && camSpecs != null)
            {
                int i0 = Idx(c, best - Mathf.RoundToInt(3.5f / c.sp)), i1 = Idx(c, best + ahead);
                camSpecs.Add(new CamSpec { name = "Cam13_Coaster_Diamonds_POV", pos = c.P[i0] + c.N[i0] * 1.5f, target = c.P[i1] + c.N[i1] * 1.0f, fov = 68f });
                Log("  Cam13 rider view at s=" + (i0 * c.sp).ToString("F0") + " m");
            }
        }

        /// <summary>Star flares that pop up and fade on random gems all the time (particle system over a point mesh).</summary>
        static ParticleSystem DiamondTwinkle(Transform parent, string name, List<Vector3> points, float sMin, float sMax, float maxScreen, float ratePerGem)
        {
            var mesh = new Mesh { name = name + "_Points" };
            mesh.SetVertices(points);
            var idx = new int[points.Count * 3];
            for (int i = 0; i < points.Count; i++) { idx[i * 3] = i; idx[i * 3 + 1] = i; idx[i * 3 + 2] = i; }
            mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/" + name + "_Points.asset");
            var ps = MakePS(name, parent, Vector3.zero, Mat("M_FX_DiamondStar"));
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sMin, sMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            main.maxParticles = Mathf.Max(8, Mathf.CeilToInt(points.Count * ratePerGem * 1.3f) + 4);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = points.Count * ratePerGem;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Mesh;
            sh.meshShapeType = ParticleSystemMeshShapeType.Vertex;
            sh.mesh = mesh;
            sh.meshSpawnMode = ParticleSystemShapeMultiModeValue.Random;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.maxParticleSize = maxScreen;
            pr.minParticleSize = 0.004f;                    // far gems still show a spark
            return ps;
        }
    }
}
