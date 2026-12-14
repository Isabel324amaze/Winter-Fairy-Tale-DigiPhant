// Winter Fairy Tale - L2 v3: Isabel's campfire maze ("Follow the Campfire") built into the real misty forest, so her game
// plays in the scene with the main camera (ShowcaseStageLayout.playInWorld) instead of on its own stage.
//   * her forest: tall frosted spruces (her ShowcaseFir boughs, 14.5-20 m, bare trunks below ~30 %: they shut out the
//     sun) on the maze's wall cells and in a belt round it, her understory spruces between the trunks at eye level, her
//     ForestCanopy / FrostedSpruce look; individual spruce gates at the L / C / R
//     tiles; lanterns at the exit (glow only: the point-light budget is full)
//   * the maze opens at its west edge behind the giant (the mist stop) and ends at its east edge on the forest pickup
//     station's west platform (steps up to the deck); the closed track runs round its south and east sides
//   * L2_MazeLayout: Isabel's ShowcaseStageLayout (station 2) with the rows, the cell size, the walk out to the boarding
//     spot on the deck, the ground heights under the stage and the canopy materials
// The rows use her legend: # wall (trees), . trail, S start, 1-9 the light's clearings in order, F final meeting, E exit,
// L / C / R closed openings in the snow route. Row 0 is the west edge (entry), the last row the east edge (exit); column 0 is north.
using System.Collections.Generic;
using System.Linq;
using DigiPhant;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        static readonly Vector2 MazeC = new Vector2(87.1f, -23.75f);
        const float MazeCell = 2f;
        static readonly string[] MazeRows =
        {
            "#####################",
            "#####################",
            "#######...###########",
            "#######.#..A.L#######",
            "#######.#.###########",
            "###R###.#.###########",
            "###.###2#...#########",
            "###B###..##.#########",
            "###.####.##.#####....",
            "###...##.##1.####....",
            "###.#.##..##.####....",
            "###.#.###.##.###S....",
            "##..#5.##.##..##.####",
            "##.###.##..##.#..####",
            "##.###.###.##.#.#####",
            "##..##..##.##...#####",
            "###.###.##..#########",
            "###6###.###3#########",
            "###..##...#...#######",
            "####.####.###.#######",
            "####.####.###.#######",
            "####...##..4#.....C##",
            "######.####.##.######",
            "######...##....######",
            "########F############",
            "########..###########",
            "#########E###########",
        };
        static int MazeR { get { return MazeRows.Length; } }
        static int MazeCols { get { return MazeRows[0].Length; } }
        /// <summary>The stage's rotation: its forward (rows, entry to exit) is world +x.</summary>
        static Quaternion MazeRot { get { return Quaternion.Euler(0f, 90f, 0f); } }

        static Vector2 MazeLocal(int col, int row) { return new Vector2((col - (MazeCols - 1) * 0.5f) * MazeCell, (row - (MazeR - 1) * 0.5f) * MazeCell); }
        static Vector2 MazeToWorld(Vector2 l) { return new Vector2(MazeC.x + l.y, MazeC.y - l.x); }
        static Vector2 MazeToLocal(Vector2 w) { return new Vector2(MazeC.y - w.y, w.x - MazeC.x); }
        static Vector2 MazeCellXZ(int col, int row) { return MazeToWorld(MazeLocal(col, row)); }
        static Vector2 MazeCellXZ(Vector2Int c) { return MazeCellXZ(c.x, c.y); }

        /// <summary>Inside the maze's rectangle (plus margin): the Blender trees, props and the story forest stay out.</summary>
        static bool InMazeArea(Vector2 q, float margin)
        {
            var l = MazeToLocal(q);
            return Mathf.Abs(l.x) < MazeCols * MazeCell * 0.5f + margin && Mathf.Abs(l.y) < MazeR * MazeCell * 0.5f + margin;
        }

        static Vector2Int MazeFind(char c)
        {
            for (int r = 0; r < MazeR; r++) { int x = MazeRows[r].IndexOf(c); if (x >= 0) return new Vector2Int(x, r); }
            return new Vector2Int(-1, -1);
        }

        static bool MazeInside(Vector2Int c) { return c.x >= 0 && c.y >= 0 && c.x < MazeCols && c.y < MazeR; }
        static bool MazeOpen(Vector2Int c) { return MazeInside(c) && "#LCR".IndexOf(MazeRows[c.y][c.x]) < 0; }
        static readonly Vector2Int[] MazeDirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        static List<Vector2Int> MazeRoute(Vector2Int from, Vector2Int to)
        {
            var parent = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var q = new Queue<Vector2Int>(); q.Enqueue(from);
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                if (p == to) { var r = new List<Vector2Int>(); for (var s = to; s != from; s = parent[s]) r.Add(s); r.Reverse(); return r; }
                foreach (var d in MazeDirs) { var n = p + d; if (MazeOpen(n) && !parent.ContainsKey(n)) { parent[n] = p; q.Enqueue(n); } }
            }
            return null;
        }

        static List<(Vector2 a, Vector2 b)> mazeTrail;

        /// <summary>The walkable trail graph exactly as Isabel's game builds it for a custom map (world XZ).</summary>
        static void MazeTrails()
        {
            mazeTrail = new List<(Vector2, Vector2)>();
            for (int r = 0; r < MazeR; r++)
                for (int c = 0; c < MazeCols; c++)
                {
                    var g = new Vector2Int(c, r);
                    if (!MazeOpen(g)) continue;
                    foreach (var d in MazeDirs)
                    {
                        var n = g + d;
                        bool clear = MazeOpen(n);
                        if (clear && (d.x < 0 || d.y < 0)) continue;
                        if (!clear && (!MazeInside(n) || MazeRows[n.y][n.x] == '#')) continue;
                        Vector2 a = MazeCellXZ(g), b = MazeCellXZ(n);
                        if (!clear) b = a + (b - a) * 0.32f;
                        mazeTrail.Add((a, b));
                    }
                }
        }

        static float MazeTrailDist(Vector2 q)
        {
            float best = float.MaxValue;
            foreach (var e in mazeTrail) best = Mathf.Min(best, DistSeg(q, e.a, e.b));
            return best;
        }

        static float MHash(int n)
        {
            uint a = unchecked((uint)n * 747796405u + 2891336453u);
            a = ((a >> ((int)(a >> 28) + 4)) ^ a) * 277803737u;
            return ((a >> 22) ^ a) / 4294967296f;
        }

        // the pickup station's west deck (from the track): set by BuildMistMaze
        static float mazeDeckTop, mazeDeckOuterX, mazeDeckInnerX, mazeStairX0;
        static Vector2 mazeExitXZ;
        const float MazeStairW = 2.6f;
        const int MazeStairSteps = 3;
        const float TallR = 2.4f;   // a tall spruce's widest boughs at the train's height (clearance checks)

        /// <summary>The ground the game walks on at (x, z): terrain, the steps up to the pickup deck, the deck.</summary>
        static float MazeGround(float x, float z)
        {
            float g = H(x, z);
            if (Mathf.Abs(z - mazeExitXZ.y) < MazeStairW * 0.5f && x >= mazeStairX0 && x <= mazeDeckOuterX)
            {
                int k = Mathf.Clamp(Mathf.FloorToInt((x - mazeStairX0) / ((mazeDeckOuterX - mazeStairX0) / MazeStairSteps)), 0, MazeStairSteps - 1);
                g = Mathf.Max(g, Mathf.Lerp(H(mazeStairX0, z), mazeDeckTop, (k + 1f) / (MazeStairSteps + 1f)));
            }
            if (x > mazeDeckOuterX && x < mazeDeckInnerX && z > mazeExitXZ.y - 6.5f && z < mazeExitXZ.y + 6.5f) g = Mathf.Max(g, mazeDeckTop);
            return g;
        }

        static Material CanopyMat(string name, Color baseColor, Texture2D needles)
        {
            Material m;
            if (mats.TryGetValue(name, out m)) return m;
            var sh = Shader.Find("DigiPhant/ForestCanopy");
            if (sh == null) return LMat(name, baseColor, 0.16f);
            m = new Material(sh) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", baseColor);
            if (needles != null) { m.SetTexture("_Needles", needles); m.SetFloat("_Cutout", 0.29f); m.SetFloat("_SnowCover", 1f); m.SetFloat("_Cull", 0f); }
            m.SetVector("_Walker", new Vector4(0f, 10000f, 0f, 0f));   // resting state: no clearing (the game moves it)
            m.SetVector("_Beacon", new Vector4(0f, -10000f, 0f, 0f));
            m.SetVector("_SearcherA", new Vector4(0f, -10000f, 0f, 0f));
            m.SetVector("_SearcherB", new Vector4(0f, -10000f, 0f, 0f));
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            m.name = name;
            AssetDatabase.CreateAsset(m, Gen + "/Meshes/" + name + ".asset");
            return m;
        }

        /// <summary>The maze, its forest, the exit to the pickup deck and Isabel's layout. Called from BuildLevel2.</summary>
        static ShowcaseStageLayout BuildMistMaze(Transform root, out List<Vector3> solution, out List<Vector3> exitWalk)
        {
            MazeTrails();
            var forest = Group("L2_MistMaze", root);
            // ---- the pickup station's west deck, from the track (heading north: the deck is on the left)
            CoasterSection pick = null;
            foreach (var s in coaster.sections) if (s.label == "Station_ForestPickup") pick = s;
            var E = MazeFind('E');
            mazeExitXZ = MazeCellXZ(E);
            float trackX = mazeExitXZ.x + 6.4f, trackY = H(mazeExitXZ.x, mazeExitXZ.y) + 1f;
            if (pick != null)
            {
                Vector3 a = coaster.P[Idx(coaster, pick.first)], b = coaster.P[Idx(coaster, PlatformLast(coaster, pick))];
                trackX = (a.x + b.x) * 0.5f; trackY = (a.y + b.y) * 0.5f;
            }
            float inner = coaster.file.gauge * 0.5f + 0.45f, pw = pick != null && pick.platformWidth > 0.1f ? pick.platformWidth : 3.2f;
            mazeDeckTop = trackY - 0.45f;
            mazeDeckInnerX = trackX - inner;
            mazeDeckOuterX = trackX - inner - pw;
            mazeStairX0 = mazeDeckOuterX - 0.42f * MazeStairSteps;
            float mazeEastEdge = MazeC.x + MazeR * MazeCell * 0.5f;
            if (mazeStairX0 < mazeEastEdge + 0.1f) Log("  WARN levels L2 maze: the steps up to the pickup deck start inside the maze (" + mazeStairX0.ToString("F2") + " < " + mazeEastEdge.ToString("F2") + ")");

            // ---- Isabel's forest pieces: tall spruces (2 LODs), understory spruces, her canopy materials
            var spray = Resources.Load<Texture2D>("BossBattle/FrostedSpruce");
            var canopy = new[]
            {
                CanopyMat("M_L2_CanopyBark", new Color(.22f, .14f, .14f), null),
                CanopyMat("M_L2_CanopyNeedles", Color.white, spray),
                CanopyMat("M_L2_CanopySnow", new Color(.32f, .40f, .47f), null),
            };
            var tall = new Mesh[5]; var tallLod = new Mesh[5]; var under = new Mesh[4];
            for (int i = 0; i < 5; i++)
            {
                tall[i] = SaveMesh(WFT_ShowcaseForest.TallSpruce(1160 + i * 37, false), "L2_TallSpruce_" + i);
                tallLod[i] = SaveMesh(WFT_ShowcaseForest.TallSpruce(1160 + i * 37, true), "L2_TallSpruce_" + i + "_LOD1");
            }
            for (int i = 0; i < 4; i++) under[i] = SaveMesh(WFT_ShowcaseForest.Fir(730 + i * 41, true, false), "L2_Understory_" + i);
            int nTall = 0, nUnder = 0; long tallTris = 0;
            var trees = Group("L2_MazeTrees", forest);
            var trunks = new List<Vector2>();

            void PlantTall(Vector2 q, int seed)
            {
                float v = MHash(seed + 5);
                int k = seed % 5;
                var go = new GameObject("L2_TallSpruce_" + nTall);
                go.transform.SetParent(trees, false);
                go.transform.SetPositionAndRotation(new Vector3(q.x, H(q.x, q.y) - 0.1f, q.y), Quaternion.Euler(0f, v * 360f, 0f));
                float w = 0.92f + 0.22f * MHash(seed + 9);
                float stature = Mathf.Lerp(1f, 1.24f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(58f, 82f, q.x)));
                go.transform.localScale = new Vector3(w, stature * (0.94f + 0.12f * MHash(seed + 13)), w);
                var l0 = new GameObject("LOD0"); l0.transform.SetParent(go.transform, false);
                l0.AddComponent<MeshFilter>().sharedMesh = tall[k];
                var r0 = l0.AddComponent<MeshRenderer>(); r0.sharedMaterials = canopy; r0.shadowCastingMode = ShadowCastingMode.On;
                var l1 = new GameObject("LOD1"); l1.transform.SetParent(go.transform, false);
                l1.AddComponent<MeshFilter>().sharedMesh = tallLod[k];
                var r1 = l1.AddComponent<MeshRenderer>(); r1.sharedMaterials = canopy; r1.shadowCastingMode = ShadowCastingMode.On;
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.22f, new Renderer[] { r0 }), new LOD(0.025f, new Renderer[] { r1 }) });
                lg.RecalculateBounds();
                trunks.Add(q);
                nTall++; tallTris += tall[k].triangles.Length / 3;
            }

            void PlantUnder(Vector2 q, int seed, float scale)
            {
                var go = new GameObject("L2_Understory_" + nUnder);
                go.transform.SetParent(trees, false);
                go.transform.SetPositionAndRotation(new Vector3(q.x, H(q.x, q.y) - 0.05f, q.y), Quaternion.Euler(0f, MHash(seed + 3) * 360f, 0f));
                go.transform.localScale = new Vector3(scale, scale * (1f + 0.2f * MHash(seed + 7)), scale);
                go.AddComponent<MeshFilter>().sharedMesh = under[seed % under.Length];
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = canopy; r.shadowCastingMode = ShadowCastingMode.Off;
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.035f, new Renderer[] { r }) });
                lg.RecalculateBounds();
                nUnder++;
            }

            var forestPaths = new MistwoodBanks(MazeRows, MazeCell);
            Vector2 entryXZ = MazeCellXZ(MazeFind('S'));
            bool KeepClear(Vector2 q, float r)
            {
                if (forestPaths.Trees.Any(t => (q - MazeToWorld(t.centre)).sqrMagnitude < 1.45f * 1.45f)) return true;
                if (LakeSDF(q.x, q.y) < 4f + r) return true;
                // the trails, the walk in from the mist stop, the way out onto the deck, the closed track and the station
                if (DistPolyline(WalkInXZ, q) < 2.2f + r) return true;
                if (DistSeg(q, mazeExitXZ, new Vector2(mazeDeckInnerX, mazeExitXZ.y)) < 1.7f + r) return true;
                if (q.x > mazeStairX0 - 0.6f - r && q.x < trackX + 6f && q.y > mazeExitXZ.y - 9f && q.y < mazeExitXZ.y + 9f) return true;
                return TreeTrackGap(new Vector3(q.x, H(q.x, q.y), q.y), 18f, r) < 0.9f;
            }

            // wall cells of the maze (and two rings round it): one tall spruce each, understory between the trunks
            for (int r = -1; r < MazeR + 1; r++)
                for (int c = -1; c < MazeCols + 1; c++)
                {
                    var g = new Vector2Int(c, r);
                    bool inside = MazeInside(g);
                    if (inside && MazeRows[r][c] != '#') continue;
                    int seed = (c + 7) * 73 + (r + 7) * 47;
                    Vector2 p = MazeCellXZ(c, r) + new Vector2(MHash(seed + 15) - 0.5f, MHash(seed + 42) - 0.5f) * 0.7f;
                    if ((!inside || MazeTrailDist(p) > 1.25f) && !KeepClear(p, TallR)) PlantTall(p, seed);
                    for (int n = 0; n < (inside ? 3 : 2); n++)
                    {
                        int s2 = seed * 5 + n * 131;
                        Vector2 o = new Vector2(MHash(s2 + 1) - 0.5f, MHash(s2 + 2) - 0.5f) * MazeCell * 0.95f;
                        Vector2 u = MazeCellXZ(c, r) + o;
                        float sc = inside ? 0.52f + 0.34f * MHash(s2 + 3) : 0.6f + 0.5f * MHash(s2 + 3);
                        float rad = 1.25f * sc;
                        if (MazeTrailDist(u) < 0.95f + rad || KeepClear(u, rad)) continue;
                        if (trunks.Any(t => (t - u).sqrMagnitude < 0.8f)) continue;
                        PlantUnder(u, s2, sc);
                    }
                }

            // ---- the rest of the misty forest (round the mist stop, the maze and the pickup): her tall spruces on a jittered
            //      grid, an understory spruce now and then; clear of the track, the walk lines, the giant and the lake
            int ringTall = nTall;
            const float FillStep = 4.3f;
            Vector2 giantXZ = new Vector2(80f, -38.4f);
            foreach (var sct in coaster.sections) if (sct.label == "Station_MistDrop" && sct.hasBossPos) giantXZ = new Vector2(sct.bossPos.x, sct.bossPos.z);
            for (float fx = 58f + FillStep * 0.5f; fx < 130f; fx += FillStep)
                for (float fz = -62f + FillStep * 0.5f; fz < -4f; fz += FillStep)
                {
                    int seed = Mathf.RoundToInt(fx * 13f) * 7919 + Mathf.RoundToInt(fz * 17f) * 104729;
                    Vector2 p = new Vector2(fx, fz) + new Vector2(MHash(seed + 1) - 0.5f, MHash(seed + 2) - 0.5f) * FillStep * 0.8f;
                    if (!TallForest(p) || InMazeArea(p, MazeCell * 0.9f)) continue;
                    if (LakeSDF(p.x, p.y) < 6f || Vector2.Distance(p, giantXZ) < 6.5f) continue;
                    if (Vector2.Distance(p, ForestSignXZ) < 3f || Vector2.Distance(p, ForestBarrierXZ) < 3.5f) continue;
                    if (KeepClear(p, TallR)) continue;
                    PlantTall(p, seed & 0x7fffffff);
                    if (MHash(seed + 3) < 0.35f)
                    {
                        Vector2 u = p + new Vector2(MHash(seed + 4) - 0.5f, MHash(seed + 5) - 0.5f) * 2.6f;
                        float sc = 0.6f + 0.5f * MHash(seed + 6);
                        if (!KeepClear(u, 1.25f * sc) && !InMazeArea(u, 0.5f)) PlantUnder(u, (seed + 9) & 0x7fffffff, sc);
                    }
                }
            Log("  levels L2 misty forest: " + (nTall - ringTall) + " tall spruces round the mist stop, the maze and the pickup (" + ringTall + " in and round the maze)");

            // At closures a single snow spruce identifies the impassable path.
            var gates = Group("L2_MazeObstacles", forest);
            int nObs = PlantMistGateTrees(gates, forestPaths, q => H(q.x, q.y), tall, tallLod, canopy);
            LMat("M_L2_Bark", new Color(.46f, .33f, .34f), .16f);

            // ---- the way out: steps up onto the pickup deck, her two lanterns at the maze exit (glow only)
            var smb = new MeshBuilder(2);
            float stepW = (mazeDeckOuterX - mazeStairX0) / MazeStairSteps;
            for (int k = 0; k < MazeStairSteps; k++)
            {
                float x0 = mazeStairX0 + k * stepW;
                float gnd = Mathf.Min(H(x0, mazeExitXZ.y - 1.3f), H(x0, mazeExitXZ.y + 1.3f)) - 0.25f;
                float tread = Mathf.Lerp(H(mazeStairX0, mazeExitXZ.y), mazeDeckTop, (k + 1f) / (MazeStairSteps + 1f));
                smb.Box(0, new Vector3(x0 + stepW * 0.5f + 0.02f, (tread + gnd) * 0.5f, mazeExitXZ.y), new Vector3(stepW + 0.04f, tread - gnd, MazeStairW));
                smb.Box(1, new Vector3(x0 + 0.06f, tread + 0.01f, mazeExitXZ.y), new Vector3(0.1f, 0.02f, MazeStairW));
            }
            LevelMesh("L2_PickupSteps", forest, smb, true, "M_StoneLavender", "M_Gold");
            var lmb = new MeshBuilder(3);
            Vector2 gate = new Vector2(MazeC.x + MazeR * MazeCell * 0.5f + 0.2f, mazeExitXZ.y);
            foreach (float sd in new[] { -1f, 1f })
            {
                Vector3 lp = new Vector3(gate.x, H(gate.x, gate.y + sd * 1.25f), gate.y + sd * 1.25f);
                lmb.Tube(0, new[] { lp + Vector3.down * 0.2f, lp + Vector3.up * 1.52f }, 0.06f, 8);
                lmb.Sphere(1, lp + Vector3.up * 1.62f, new Vector3(0.15f, 0.16f, 0.15f), 2);
                lmb.Push(lp + Vector3.up * 1.79f, Quaternion.identity, Vector3.one); lmb.Lathe(2, new[] { V2(0.19f, 0f), V2(0.02f, 0.08f) }, 10, true, false); lmb.Pop();
            }
            LevelMesh("L2_MazeExitLanterns", forest, lmb, false, "M_L2_Bark", "M_L_LanternAmber", "M_L_Iron");

            // ---- Isabel's layout: the stage at the maze centre facing east, her rows, the walk out onto the deck
            var lay = new GameObject("L2_MazeLayout");
            lay.transform.SetParent(root, false);
            var origin = new GameObject("PlayOrigin").transform;
            origin.SetParent(lay.transform, false);
            origin.SetPositionAndRotation(new Vector3(MazeC.x, H(MazeC.x, MazeC.y), MazeC.y), MazeRot);
            var layout = lay.AddComponent<ShowcaseStageLayout>();
            layout.stationNumber = 2;
            layout.playOrigin = origin;
            layout.mazeRows = MazeRows.ToArray();
            layout.mazeCellSize = MazeCell;
            layout.mazeEyeHeight = 0.99f;
            layout.playInWorld = true;
            layout.treeBlockedRoutes = true;
            layout.canopyMaterials = canopy;
            exitWalk = new List<Vector3>();
            // the maze's east edge, the foot of the steps, the top of the steps, the boarding spot on the deck (beside the elephant coach)
            float edgeX = MazeC.x + MazeR * MazeCell * 0.5f;
            var outPts = new[] { new Vector2(Mathf.Min(edgeX, mazeStairX0 - 0.2f), mazeExitXZ.y), new Vector2(mazeStairX0 - 0.05f, mazeExitXZ.y),
                                 new Vector2(mazeDeckOuterX + 0.6f, mazeExitXZ.y), new Vector2((mazeDeckOuterX + mazeDeckInnerX) * 0.5f, mazeExitXZ.y - 1.2f) };
            var way = new List<Transform>();
            for (int i = 0; i < outPts.Length; i++)
            {
                var w = new GameObject("GuideWaypoint_" + i).transform;
                w.SetParent(lay.transform, false);
                w.position = new Vector3(outPts[i].x, MazeGround(outPts[i].x, outPts[i].y), outPts[i].y);
                way.Add(w);
                exitWalk.Add(w.position);
            }
            layout.guideWaypoints = way.ToArray();
            // ground heights under the stage (stage-local XZ square), world heights
            const int res = 161;
            float half = 40f;
            layout.groundRes = res; layout.groundHalf = half;
            layout.groundHeights = new float[res * res];
            var oPos = origin.position;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    Vector3 l = new Vector3(-half + 2f * half * x / (res - 1), 0f, -half + 2f * half * z / (res - 1));
                    Vector3 w = oPos + MazeRot * l;
                    layout.groundHeights[z * res + x] = MazeGround(w.x, w.z);
                }

            // the solution: start -> the light's clearings in order -> final meeting -> exit (world, on the ground)
            solution = new List<Vector3>();
            var at = MazeFind('S');
            var stops = new List<Vector2Int>();
            for (char m = '1'; m <= '9'; m++) { var p = MazeFind(m); if (p.x >= 0) stops.Add(p); }
            stops.Add(MazeFind('F')); stops.Add(E);
            Vector2 s0 = MazeCellXZ(at);
            solution.Add(new Vector3(s0.x, H(s0.x, s0.y) + 0.02f, s0.y));
            int routeCells = 0;
            foreach (var st in stops)
            {
                var route = MazeRoute(at, st);
                if (route == null) { Log("  WARN levels L2 maze: no trail from " + at + " to " + st); break; }
                foreach (var c in route) { Vector2 q = MazeCellXZ(c); solution.Add(new Vector3(q.x, H(q.x, q.y) + 0.02f, q.y)); }
                routeCells += route.Count;
                at = st;
            }
            Log("  levels L2 maze: " + MazeR + " x " + MazeCols + " cells of " + MazeCell + " m at " + MazeC + " (entry " + entryXZ.ToString("F1") + ", exit " + mazeExitXZ.ToString("F1") +
                "), light route " + routeCells + " cells (" + (routeCells * MazeCell).ToString("F0") + " m); " + nTall + " tall spruces (" + (tallTris / 1000) + "k LOD0 tris, " +
                tall.Min(m => m.bounds.size.y).ToString("F1") + "-" + tall.Max(m => m.bounds.size.y).ToString("F1") + " m), " + nUnder + " understory spruces, " + nObs + " obstacles; pickup deck top " +
                mazeDeckTop.ToString("F2") + " (steps x " + mazeStairX0.ToString("F2") + ".." + mazeDeckOuterX.ToString("F2") + ")");
            return layout;
        }
    }
}
