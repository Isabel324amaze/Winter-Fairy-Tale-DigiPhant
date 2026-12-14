// Winter Fairy Tale - the five story levels on the Snow Ridge map (v1.18, scene side only: layout, effects, reserved
// points and paths for the game to drive; the gameplay itself is the game side's).
//   L1 kitchen     the opening fight in the villa kitchen: stove fire / smoke / coal embers as three StageFX, the
//                  elephant and the giraffes' marks, head-icon marks, spray paths, the walk out of the open front door
//                  to the parked train
//   L2 forest      drop-off station, closed track (barrier + sign), a walkable fir maze with lit junctions, the campfire
//                  (the giant's friendly form) and its hide spots, the meeting clearing, the exit and the walk to the
//                  pickup station (the track between is hidden: the game teleports the train, DigiPhantTrackBridge)
//   L3 mine        a cave mountain north of the snow ridge (signed-distance rock, surface nets), getting darker inside,
//                  mine lanterns, the ghost's alcove, a claw gantry over a mining strip with targets and obstacles
//   L4 castle      the birthday hall starts dark (PartyHallMood), the candle's slide path and landing, the puzzle panel,
//                  the cake photo for the puzzle (rendered from the riders' view in the party look)
//   L5 party       gift vending machine, exchange UI / output slot / pickup marks, gift hand-off marks, the walk
//                  round the cake, the results panel
// Everything the game uses is a StageMark / StagePath / StageFX / ... named L<n>_...; the list with notes is written to
// Assets/WinterFairyTale/STAGE_HOOKS.md (and .json) on every build.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        /// <summary>The story levels are built on the Snow Ridge map only.</summary>
        static bool LevelsOn { get { return SnowRidge && PastelLook; } }

        const string LevelsRootName = "Zone9_Levels";
        const string LevelsDynName = "_LevelsDynamic";       // animated / driven objects: never static
        const string StagePreviewName = "_StagePreview";     // editor-only stand-ins for the characters (shown in the level previews)

        // ---- L1 villa (house local frame = HouseC, PlazaY + 0.55; the kitchen floor is HouseBase above it)
        static Vector3 HouseO { get { return new Vector3(HouseC.x, PlazaY + 0.55f, HouseC.y); } }
        static Vector3 HL(float x, float y, float z) { return HouseO + new Vector3(x, y, z); }
        static float KitchenFloorY { get { return HouseO.y + HouseBase; } }

        // ---- L2 v3: the mist stop (platform x 64..79 on z -45 heading east, barrier at x ~85); the closed track runs on into
        //      the misty forest round the campfire maze (WFT_Builder_Levels_MistMaze: x 88.5..114.5, z -43.5..-14.5) to the
        //      forest pickup station on its east side (x 119.5, heading north)
        static readonly Vector2 ForestSignXZ = new Vector2(76.8f, -49.4f);
        static readonly Vector2 ForestBarrierXZ = new Vector2(85.1f, -45.0f);
        // the mist banks: from the mist stop's seats over the whole misty forest (MistZoneFog thickens the fog in it too)
        static readonly Vector2 MistMin = new Vector2(60f, -56f), MistMax = new Vector2(128f, -6f);
        // walk lines the trees keep clear of (2D, metres): the mist stop's north deck (the giant's side) -> past the giant's
        // east side -> the maze entry (west edge); the maze exit (east edge) -> the steps -> the pickup station's west deck
        static readonly Vector2[] WalkInXZ = { new Vector2(77.5f, -42.4f), new Vector2(81.2f, -42.6f), new Vector2(83.1f, -39.75f), new Vector2(83.1f, -37.75f) };
        static readonly Vector2[] WalkOutXZ = { new Vector2(113.1f, -21.75f), new Vector2(115.2f, -21.75f), new Vector2(117.0f, -21.75f) };

        /// <summary>L2 v3: the tall misty forest round the mist stop, the maze and the pickup: Isabel's tall spruces (14.5-20 m,
        /// planted by BuildMistMaze) instead of the Snow Ridge firs, close enough that they shut out the sun.</summary>
        static bool TallForest(Vector2 q) { return LevelsOn && q.x > 58f && q.x < 130f && q.y > -62f && q.y < -4f; }

        // ---- L3 mine: cave mountain north of the ridge
        const float MineX0 = 92f, MineX1 = 144f, MineZ0 = 38f, MineZ1 = 102f;
        const float MineSouthFace = 41f, MineCliffZ = 99f;
        static readonly Vector2 MineHallXZ = new Vector2(124f, 76f);
        static readonly Vector2 MineAlcoveXZ = new Vector2(107.5f, 74f);
        const float ClawX = 123f, ClawZ = 76f, ClawPivotH = 5.6f, ClawMaxLen = 8.4f, ClawMaxAngle = 50f;

        static List<Vector3> caveC;          // tube centre line (track samples + N * CaveLift)
        static List<float> caveTrackY;       // WFT: L3 v3 - the rail height under each centre point
        static List<Vector3> caveShafts;     // pairs: where the bore passes over itself
        static Vector3 caveGhost;            // the ghost on the track (NaN: none)
        const float CaveLift = 2.1f, CaveR = 3.2f;    // narrow bore: centre 2.1 m over the track, radius 3.2 m (WFT: L3 v3, was 2.3 / 3.15)
        static float caveFloorRef;           // terrain height at the hall centre
        // L3 v3: the mine is dug down into the ground. Each bore has a flat floor just under the rails and a ceiling at most
        // CaveCeil over them (the spiral's layers are 7.5 m apart: >= 1.4 m of rock between them); nowhere (but at the two
        // portals) does the air come closer than MineRockTop to the mountain's outer surface, so the only openings are the
        // entrance and the exit.
        const float CaveCeil = 4.6f, CaveFloorDrop = 1.0f, MineRockTop = 2.0f, MinePortalBand = 4f;
        // the ore hall at the bottom (the ghost's claw game is played here with the main camera): Isabel's ore face, scaled by
        // MineHallK, with its stage origin MineHallO and forward MineHallF (from the stopped train towards the winch)
        const float MineHallK = 0.55f;
        static bool mineHallOn;
        static Vector3 mineHallO, mineHallF, mineHallR, mineHallTrain;
        static float mineHallTrackY;

        static readonly List<StageMark> levelMarks = new List<StageMark>();
        static readonly List<StagePath> levelPaths = new List<StagePath>();
        static readonly List<string> levelHookNotes = new List<string>();
        static Transform levelsDyn, stagePreview;
        static PartyHallMood partyMood;
        static KitchenFight kitchenFight;
        static ClawRig clawRig;
        static readonly List<Light> levelLights = new List<Light>();

        static void ResetLevels()
        {
            caveC = null; caveTrackY = null; caveShafts = null; caveFloorRef = 0f; mineHallOn = false; memoX = memoZ = float.NaN; camLevelSpecs.Clear();
            levelMarks.Clear(); levelPaths.Clear(); levelHookNotes.Clear(); levelLights.Clear();
            levelsDyn = null; stagePreview = null; partyMood = null; kitchenFight = null; clawRig = null;
            sceneTris = null;
            l4RoomDoor = null; l4HallDoor = null; l4FrontDoor = null; l4Layout = null; l4Candles = null;
        }

        // ================================================================== called from the Snow Ridge exterior builder
        /// <summary>Trees / grass / lanterns of the Blender scene that must go: inside the maze, on the walk lines, inside
        /// the cave mountain.</summary>
        static bool LevelsKeepOut(Vector3 p, float r)
        {
            if (!LevelsOn) return false;
            var q = new Vector2(p.x, p.z);
            if (DistPolyline(WalkInXZ, q) < 3.5f + r || DistPolyline(WalkOutXZ, q) < 3.5f + r) return true;
            if (InMazeArea(q, 3f + r)) return true;                       // L2 v3: the campfire maze builds its own forest
            if (Vector2.Distance(q, ForestSignXZ) < 2.5f + r || Vector2.Distance(q, ForestBarrierXZ) < 3f + r) return true;
            if (p.x > MineX0 && p.x < MineX1 && p.z > MineZ0 && p.z < MineCliffZ + 2f && MineHeight(p.x, p.z) > H(p.x, p.z) + 0.3f) return true;
            return false;
        }

        static float DistPolyline(Vector2[] pts, Vector2 q)
        {
            float best = float.MaxValue;
            for (int i = 1; i < pts.Length; i++) best = Mathf.Min(best, DistSeg(q, pts[i - 1], pts[i]));
            return best;
        }

        /// <summary>WFT: L3 v3 - a frost-grass chunk without the blades under the cave mountain (the mine is dug through the
        /// ground there: blades on the old ground would stand in the bores).</summary>
        static WftMesh LevelsCutUnderMine(WftMesh w, out int dropped)
        {
            dropped = 0;
            if (!LevelsOn) return w;
            var res = new WftMesh { name = w.name, mats = w.mats, v = w.v, n = w.n, col = w.col, subs = new int[w.subs.Length][] };
            for (int s = 0; s < w.subs.Length; s++)
            {
                var a = w.subs[s];
                var keep = new List<int>(a.Length);
                for (int t = 0; t + 2 < a.Length; t += 3)
                {
                    Vector3 c = (w.v[a[t]] + w.v[a[t + 1]] + w.v[a[t + 2]]) / 3f;
                    if (c.x > MineX0 && c.x < MineX1 && c.z > MineZ0 && c.z < MineCliffZ + 1f && (MineHeight(c.x, c.z) > H(c.x, c.z) + 0.2f || CaveAir(c) < 0.5f)) { dropped++; continue; }
                    keep.Add(a[t]); keep.Add(a[t + 1]); keep.Add(a[t + 2]);
                }
                res.subs[s] = keep.ToArray();
            }
            return res;
        }

        /// <summary>The ridge mesh without the triangles inside the mine's air (and the lanterns past the mine gate go too).</summary>
        static WftMesh LevelsCutRidge(WftMesh w, out int dropped)
        {
            dropped = 0;
            if (!LevelsOn) return w;
            var res = new WftMesh { name = w.name, mats = w.mats, v = w.v, n = w.n, col = w.col, subs = new int[w.subs.Length][] };
            for (int s = 0; s < w.subs.Length; s++)
            {
                var a = w.subs[s];
                var keep = new List<int>(a.Length);
                for (int t = 0; t + 2 < a.Length; t += 3)
                {
                    Vector3 c = (w.v[a[t]] + w.v[a[t + 1]] + w.v[a[t + 2]]) / 3f;
                    // inside the mine: the cave air, and the old bore behind the mine gate (our rock is the tunnel there)
                    bool InMine(Vector3 p) => p.z > MineZ0 && p.x > MineX0 && p.x < MineX1
                        && (CaveAir(p) < 0.15f || (p.z > MineSouthFace + 0.3f && MineRock(p) < -0.4f));
                    bool cut = InMine(c);
                    if (!cut && c.z > MineSouthFace - 1.5f && c.z < MineCliffZ + 1f)
                        cut = InMine(w.v[a[t]]) || InMine(w.v[a[t + 1]]) || InMine(w.v[a[t + 2]]);
                    if (cut) { dropped++; continue; }
                    keep.Add(a[t]); keep.Add(a[t + 1]); keep.Add(a[t + 2]);
                }
                res.subs[s] = keep.ToArray();
            }
            return res;
        }

        // ================================================================== mine rock (signed distances, negative = inside)
        static float memoX = float.NaN, memoZ = float.NaN, memoH;
        /// <summary>H(x, z) remembered for the last column (the cave field walks y innermost).</summary>
        static float HM(float x, float z)
        {
            if (x != memoX || z != memoZ) { memoX = x; memoZ = z; memoH = H(x, z); }
            return memoH;
        }

        /// <summary>Height of the cave mountain's outer surface (below the terrain outside its footprint).</summary>
        static float MineHeight(float x, float z)
        {
            float d = Mathf.Min(Mathf.Min(x - (MineX0 + 2f), (MineX1 - 2f) - x), z - (MineZ0 - 2f));
            float bump = Smooth01(0f, 9f, d);
            float n = WNoise.Fbm2(x * 0.06f, z * 0.06f, 3, 71);
            return HM(x, z) - 2.5f + bump * (17.5f + 4.5f * n + 3f * Mathf.Sin(x * 0.11f + z * 0.05f));
        }

        static float MineRock(Vector3 p)
        {
            float m = (p.y - MineHeight(p.x, p.z)) * 0.7f;
            float cliff = p.z - (MineCliffZ + 0.7f * WNoise.Fbm2(p.x * 0.2f, p.y * 0.2f, 2, 72) + 0.05f * (p.y - caveFloorRef));
            float south = (MineSouthFace + 0.4f * WNoise.Fbm2(p.x * 0.2f, p.y * 0.2f, 2, 73)) - p.z;
            return Mathf.Max(m, Mathf.Max(cliff, south));
        }

        static void PrepareCave()
        {
            if (caveC != null || coaster == null) return;
            caveC = new List<Vector3>();
            caveTrackY = new List<float>();
            caveShafts = new List<Vector3>();
            caveGhost = new Vector3(float.NaN, 0f, 0f);
            caveFloorRef = H(MineHallXZ.x, MineHallXZ.y);
            var sIdx = new List<int>();
            for (int i = 0; i < coaster.n; i++)
            {
                Vector3 p = coaster.P[i];
                if (CoasterHidden(coaster, i)) continue;
                if (p.z < MineZ0 - 10f || p.z > MineZ1 + 6f || p.x < MineX0 || p.x > MineX1) continue;
                caveC.Add(p + coaster.N[i] * CaveLift);
                caveTrackY.Add(p.y);
                sIdx.Add(i);
            }
            // where the bore passes over / under itself with too little rock between (WFT: L3 v3 - only when the two bores
            // are 3..6.5 m apart; the spiral's layers are 7.5 m apart and keep their rock): a short vertical shaft joins the
            // two tubes, so no paper-thin slab of rock is left between them
            for (int a = 0; a < caveC.Count; a += 2)
                for (int b = a + 1; b < caveC.Count; b += 2)
                {
                    if (Mathf.Abs(sIdx[a] - sIdx[b]) * coaster.sp < 25f) continue;
                    Vector3 pa = caveC[a], pb = caveC[b];
                    float dy = Mathf.Abs(pa.y - pb.y);
                    if (new Vector2(pa.x - pb.x, pa.z - pb.z).magnitude < 1.6f && dy > 3f && dy < 6.5f) { caveShafts.Add(pa); caveShafts.Add(pb); }
                }
            foreach (var s in coaster.sections)
                if (s.label == "Boss_Mine")
                {
                    if (s.hasBossPos) caveGhost = s.bossPos;
                    // WFT: L3 v3 - the ore hall beside the stopped train: the showcase ride parks the train's front 5 m past the
                    // stop section's end, so the train's middle is 2.5 m past it; the hall opens to the right of the train
                    int iT = Mathf.Clamp(Idx(coaster, s.last) + Mathf.RoundToInt(2.5f / coaster.sp), 0, coaster.n - 1);
                    Vector3 f = coaster.Rt[iT]; f.y = 0f;
                    if (f.sqrMagnitude > 1e-6f)
                    {
                        mineHallOn = true;
                        mineHallTrain = coaster.P[iT];
                        mineHallTrackY = coaster.P[iT].y;
                        mineHallF = f.normalized;
                        mineHallR = Vector3.Cross(Vector3.up, mineHallF);
                        // Isabel's view: the lens at stage (0, 4.48, -14.90) x K. Put it 0.9 m right of the train's middle, 2.9 m
                        // over the rails (above the riders), so the stage origin is 0.9 + 14.90 K along F, (2.9 - 4.48 K) up
                        mineHallO = mineHallTrain + mineHallF * (0.9f + 14.90f * MineHallK) + Vector3.up * (2.9f - 4.48f * MineHallK);
                    }
                }
        }

        /// <summary>L3 v3: a point in the ore hall's stage frame (x right, y up, z towards the winch; metres).</summary>
        static Vector3 MineHallLocal(Vector3 p)
        {
            Vector3 d = p - mineHallO;
            return new Vector3(Vector3.Dot(d, mineHallR), d.y, Vector3.Dot(d, mineHallF));
        }

        /// <summary>L3 v3: the ore hall's air (signed, negative inside). Its floor is Isabel's sloping ore face (the deposits sit
        /// on it: the face plane through the winch pivot, RockHeight -0.56 under it, everything x MineHallK) and, nearer the
        /// track, a flat floor just under the rails; a low dome over it, rough walls.</summary>
        static float MineHallAir(Vector3 p)
        {
            if (!mineHallOn) return 99f;
            Vector3 q = MineHallLocal(p);
            if (Mathf.Abs(q.x) > 12f || q.z > 8f || q.z < -18f || Mathf.Abs(q.y) > 12f) return 9f;
            float k = MineHallK;
            Vector3 pivot = new Vector3(0f, 3.12f * k, 0.05f * k);
            Vector3 n = new Vector3(0f, 0.65f, -0.76f).normalized;   // Isabel's FaceNormal (out of the rock)
            float face = -(Vector3.Dot(q - pivot, n) + 0.56f * k);    // > 0 under the face
            float trackLocal = mineHallTrackY - mineHallO.y;
            float flat = (trackLocal - CaveFloorDrop - 0.1f) - q.y;
            float floor = Mathf.Max(face, flat);
            float wn = 0.35f * WNoise.Fbm(p * 0.3f, 2, 77);
            float side = Mathf.Abs(q.x) - (6.6f + wn);
            float back = q.z - (1.4f + wn);
            float front = (-0.9f - 14.90f * k - 1.6f) - q.z;
            float ceil = q.y - (trackLocal + 5.0f - 0.03f * q.x * q.x - 0.012f * (q.z + 4f) * (q.z + 4f) + wn);
            return Mathf.Max(Mathf.Max(floor, side), Mathf.Max(Mathf.Max(back, front), ceil));
        }

        static float SegDist3(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector3.Distance(p, a + ab * t);
        }

        static float Ellipsoid(Vector3 p, Vector3 c, Vector3 r)
        {
            Vector3 q = new Vector3((p.x - c.x) / r.x, (p.y - c.y) / r.y, (p.z - c.z) / r.z);
            return (q.magnitude - 1f) * Mathf.Min(r.x, Mathf.Min(r.y, r.z));
        }

        static float SMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        /// <summary>Cave air (story v2): a narrow bore along the track, the shafts where it crosses itself, a small chamber
        /// round the ghost who stands on the track. WFT: L3 v3 - dug into the ground: each bore has a flat floor just under its
        /// rails and a ceiling at most CaveCeil over them; the ore hall at the bottom; never closer than MineRockTop to the
        /// mountain's outside except at the two portals.</summary>
        static float CaveAir(Vector3 p)
        {
            float ty;
            return CaveAir(p, out ty);
        }

        /// <summary>Cave air, and the rail height of the nearest bore (NaN when there is no track near).</summary>
        static float CaveAir(Vector3 p, out float trackY)
        {
            trackY = float.NaN;
            PrepareCave();
            if (caveC == null || caveC.Count < 2) return 99f;
            float tube = float.MaxValue;
            for (int i = 1; i < caveC.Count; i++)
            {
                Vector3 a = caveC[i - 1], b = caveC[i];
                if (Mathf.Abs(p.z - a.z) > 12f && Mathf.Abs(p.z - b.z) > 12f) continue;
                Vector3 ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                float d = Vector3.Distance(p, a + ab * t);
                if (d < tube) { tube = d; trackY = Mathf.Lerp(caveTrackY[i - 1], caveTrackY[i], t); }
            }
            if (float.IsNaN(trackY)) return 99f;
            float nz = WNoise.Fbm(p * 0.35f, 2, 74);
            tube -= CaveR + 0.3f * nz * Smooth01(trackY - 0.6f, trackY + 0.6f, p.y);   // rough walls, a clean floor under the rails
            tube = Mathf.Max(tube, p.y - (trackY + CaveCeil + 0.25f * nz));       // flat-ish ceiling over the rails
            for (int i = 0; i + 1 < caveShafts.Count; i += 2)
                tube = SMin(tube, SegDist3(p, caveShafts[i], caveShafts[i + 1]) - (CaveR + 0.2f), 1.5f);
            if (!float.IsNaN(caveGhost.x))
            {
                float room = Ellipsoid(p, caveGhost + new Vector3(0f, 2.4f, 0f), new Vector3(4.6f, 4.4f, 4.6f)) + 0.5f * WNoise.Fbm(p * 0.3f, 2, 76);
                room = Mathf.Max(room, p.y - (MineHeight(p.x, p.z) - 2.4f));
                tube = SMin(tube, room, 2.0f);
            }
            float floor = (trackY - CaveFloorDrop) - p.y;                          // flat floor just under the rails
            float air = Mathf.Max(tube, floor);
            air = Mathf.Min(air, MineHallAir(p));
            // the rock over the mine is never thinner than MineRockTop (the old full turn broke through the top at (118, 68))
            if (p.z > MineSouthFace + MinePortalBand && p.z < MineCliffZ - MinePortalBand && p.x > MineX0 && p.x < MineX1)
                air = Mathf.Max(air, p.y - (MineHeight(p.x, p.z) - MineRockTop));
            return air;
        }

        /// <summary>L3 v3: the cave floor under (x, fromY, z) when that point is in the mine's air (the bores run under the
        /// terrain); NaN otherwise.</summary>
        static float MineFloorBelow(float x, float z, float fromY)
        {
            if (!LevelsOn || coaster == null || x <= MineX0 || x >= MineX1 || z <= MineSouthFace + 0.5f || z >= MineCliffZ + 1f) return float.NaN;
            PrepareCave();
            if (caveC == null || caveC.Count < 2) return float.NaN;
            var p = new Vector3(x, fromY, z);
            if (CaveAir(p) > 0f) return float.NaN;
            for (float y = fromY; y > fromY - 14f; y -= 0.1f)
                if (CaveAir(new Vector3(x, y, z)) > 0f) return y + 0.05f;
            return float.NaN;
        }

        /// <summary>L3 v3: terrain quads deep under the cave mountain are left out (the bores run through the ground there and
        /// the mountain covers it anyway).</summary>
        static bool TerrainUnderMine(float x, float z)
        {
            if (!LevelsOn || x <= MineX0 + 3f || x >= MineX1 - 3f || z <= MineSouthFace + 1.5f || z >= MineCliffZ - 1.5f) return false;
            return MineHeight(x, z) > H(x, z) + 1.0f;
        }

        // ================================================================== entry: after BuildCoaster, before the static flags
        static void BuildLevels(Transform envRoot)
        {
            if (!LevelsOn) return;
            var root = Group(LevelsRootName, envRoot);
            levelsDyn = Group(LevelsDynName, envRoot);
            stagePreview = new GameObject(StagePreviewName).transform;
            stagePreview.gameObject.tag = "EditorOnly";
            MakeFolder(Gen + "/Prefabs/Levels");
            LevelMaterials();
            int cleared = ClearLevelAreas(envRoot);
            CollectSceneTris();
            BuildLevel1(Group("L1_Kitchen", root));
            BuildLevel2(Group("L2_Forest", root), envRoot);
            BuildLevel3(Group("L3_Mine", root));
            BuildLevel4(Group("L4_CastleHall", root));
            BuildLevel5(Group("L5_Party", root));
            stagePreview.gameObject.SetActive(false);
            Log("  levels: " + levelMarks.Count + " marks, " + levelPaths.Count + " paths, point lights added " + levelLights.Count + "; " + cleared + " generated props cleared from the maze / walk lines / cave mountain");
        }

        /// <summary>The generator's own props (rocks, bushes, frost grass, mounds ...) inside the maze, on the walk lines or
        /// inside the cave mountain go: the levels place their own.</summary>
        static int ClearLevelAreas(Transform envRoot)
        {
            var kill = new List<GameObject>();
            foreach (var t in envRoot.GetComponentsInChildren<Transform>(true))
            {
                var go = t.gameObject;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                bool skip = false;
                for (var p = t; p != null; p = p.parent)
                    if (p.name == "Zone7_RollerCoaster" || p.name == LevelsRootName || p.name == SnowRidgeTreesName || p.name == "Zone1_CastleEntrancePlaza" || p.name == "Zone5_FairyCastle") { skip = true; break; }
                if (skip) continue;
                if (LevelsKeepOut(t.position, 0.5f)) kill.Add(go);
            }
            foreach (var go in kill) UnityEngine.Object.DestroyImmediate(go);
            return kill.Count;
        }

        static Material LMat(string name, Color c, float smooth = 0.3f, float metal = 0f)
        {
            Material m;
            if (mats.TryGetValue(name, out m)) return m;
            return Lit(name, c, smooth, metal);
        }

        static Material LGlow(string name, Color hdr)
        {
            Material m;
            if (mats.TryGetValue(name, out m)) return m;
            return Glow(name, hdr);
        }

        static void LevelMaterials()
        {
            LMat("M_L_Timber", new Color(0.62f, 0.44f, 0.46f), 0.2f);
            Fx("M_L_ForestMist", texs["T_MistPuff"], new Color(0.97f, 0.93f, 1f, 0.5f), false);   // the misty forest (much thicker than M_FX_Mist)
            LMat("M_L_TimberLight", new Color(0.82f, 0.66f, 0.62f), 0.25f);
            LMat("M_L_Iron", new Color(0.46f, 0.42f, 0.56f), 0.5f, 0.6f);
            LMat("M_L_BarrierRed", new Color(0.92f, 0.42f, 0.52f), 0.4f);
            LMat("M_L_BarrierWhite", new Color(1.0f, 0.97f, 0.98f), 0.4f);
            LMat("M_L_Gold", new Color(1.0f, 0.80f, 0.42f), 0.75f, 0.9f);
            LMat("M_L_Rock", new Color(0.56f, 0.52f, 0.66f), 0.15f);
            LMat("M_L_Coal", new Color(0.22f, 0.20f, 0.26f), 0.35f);
            LMat("M_L_VendBody", new Color(0.98f, 0.76f, 0.86f), 0.5f);
            LMat("M_L_VendTrim", new Color(1.0f, 0.95f, 0.97f), 0.5f);
            LMat("M_L_VendDark", new Color(0.42f, 0.32f, 0.52f), 0.4f);
            LMat("M_L_GiftA", new Color(0.70f, 0.86f, 1.0f), 0.45f);
            LMat("M_L_GiftB", new Color(1.0f, 0.86f, 0.55f), 0.45f);
            LMat("M_L_GiftC", new Color(0.82f, 0.72f, 1.0f), 0.45f);
            LGlow("M_L_LanternAmber", new Color(3.0f, 1.8f, 0.8f));
            LGlow("M_L_LanternPink", new Color(2.6f, 1.2f, 1.9f));
            LGlow("M_L_LanternLilac", new Color(1.7f, 1.3f, 2.8f));
            LGlow("M_L_LanternMint", new Color(1.1f, 2.4f, 1.9f));
            LGlow("M_L_LanternGold", new Color(2.8f, 2.1f, 0.9f));
            LGlow("M_L_LampRed", new Color(3.0f, 0.7f, 0.9f));
            // the mine's glowing gems (story v2): the cave's light besides the miners' lamps (ghost-fire purple, never blue)
            LMat("M_L_FoyerWall", new Color(0.93f, 0.84f, 0.90f), 0.35f);      // blush plaster (castle foyer)
            LMat("M_L_DoorWood", new Color(0.62f, 0.42f, 0.50f), 0.3f);       // rosewood planks (hall doors)
            LMat("M_L_GemLilac", new Color(0.47f, 0.26f, 0.72f), 0.66f, 0.22f);
            LMat("M_L_GemPink", new Color(0.69f, 0.36f, 0.54f), 0.64f, 0.18f);
            LMat("M_L_GemMint", new Color(0.32f, 0.59f, 0.55f), 0.65f, 0.18f);
            LMat("M_L_GemGold", new Color(0.73f, 0.54f, 0.37f), 0.62f, 0.20f);
            LGlow("M_L_MineGlint", new Color(1.65f, 1.32f, 2.25f));
            LGlow("M_L_Crystal", new Color(1.3f, 1.6f, 2.6f));
            LGlow("M_L_VendScreen", new Color(1.5f, 1.3f, 2.0f));
            if (!mats.ContainsKey("M_L_VendGlass")) Glass("M_L_VendGlass", new Color(0.95f, 0.92f, 1.0f, 0.28f));
            LGlow("M_L_Ember", new Color(2.6f, 0.9f, 0.4f));
            if (!mats.ContainsKey("M_L_StoveFlame"))
            {
                var sh = Shader.Find("WinterFairyTale/CandleFlame");
                if (sh != null && !ShaderUtil.ShaderHasError(sh))
                {
                    var fm = new Material(sh) { name = "M_L_StoveFlame" };
                    fm.SetFloat("_Intensity", 1.7f);                               // x vertex colour: ~1.7 max channel, brighter washes out to cream
                    fm.SetColor("_CoreColor", new Color(1.9f, 1.35f, 0.75f, 1f));
                    fm.SetFloat("_CoreAmount", 0.18f);
                    fm.SetFloat("_EdgeSoft", 0.55f);
                    fm.SetFloat("_HaloAmount", 0.25f);
                    fm.SetFloat("_HaloPower", 3f);
                    fm.SetFloat("_Sway", 0.03f);
                    fm.SetFloat("_Breath", 0.08f);
                    if (fm.HasProperty("_Speed")) fm.SetFloat("_Speed", 2.2f);
                    fm.renderQueue = 3000;
                    AssetDatabase.CreateAsset(fm, Gen + "/Materials/M_L_StoveFlame.mat");
                    mats["M_L_StoveFlame"] = fm;
                }
                else LGlow("M_L_StoveFlame", new Color(2.8f, 1.2f, 0.45f));
            }
            Fx("M_L_Smoke", texs["T_MistPuff"], new Color(0.42f, 0.37f, 0.48f, 1.0f), false);   // a soft plum-grey: reads against the pale walls
            Fx("M_L_Sparks", texs["T_SoftDot"], new Color(2.6f, 1.1f, 0.45f, 1f), true);
            Fx("M_L_StoveHalo", texs["T_SoftDot"], new Color(1.2f, 0.55f, 0.25f, 0.55f), true);
        }

        // ================================================================== helpers: marks, paths, meshes, stand-ins
        static StageMark Mark(Transform parent, string name, int level, StageMark.Kind kind, Vector3 pos, float yaw, float radius, string note)
        {
            return Mark(parent, name, level, kind, pos, Quaternion.Euler(0f, yaw, 0f), radius, note, Vector2.zero);
        }

        static StageMark Mark(Transform parent, string name, int level, StageMark.Kind kind, Vector3 pos, Quaternion rot, float radius, string note, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var m = go.AddComponent<StageMark>();
            m.kind = kind; m.level = level; m.radius = radius; m.note = note; m.size = size;
            levelMarks.Add(m);
            return m;
        }

        static StagePath MakePath(Transform parent, string name, int level, List<Vector3> pts, float width, float speed, bool loop, string note)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pts[0];
            var p = go.AddComponent<StagePath>();
            p.level = level; p.points = pts; p.width = width; p.speed = speed; p.closedLoop = loop; p.note = note;
            levelPaths.Add(p);
            return p;
        }

        static GameObject LevelMesh(string name, Transform parent, MeshBuilder mb, bool shadows, params string[] matNames)
        {
            var go = SceneMesh(name, parent, mb, matNames);
            go.GetComponent<MeshRenderer>().shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static void Note(string s) { levelHookNotes.Add(s); }

        /// <summary>Editor-only stand-in: a rounded body + head in the character's colour, with its head-icon diamond.</summary>
        static void StandIn(string name, Vector3 foot, float yaw, float height, float width, Color col, Vector3? icon)
        {
            var mb = new MeshBuilder(2);
            mb.Push(foot, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            mb.Sphere(0, new Vector3(0f, height * 0.36f, 0f), new Vector3(width * 0.5f, height * 0.36f, width * 0.42f), 2);
            mb.Sphere(0, new Vector3(0f, height * 0.84f, width * 0.12f), Vector3.one * width * 0.3f, 2);
            mb.Sphere(1, new Vector3(0f, height * 0.88f, width * 0.12f + width * 0.3f), Vector3.one * width * 0.06f, 1);   // nose = facing
            mb.Pop();
            if (icon.HasValue)
            {
                Vector3 c = icon.Value;
                mb.Push(c, Quaternion.identity, Vector3.one);
                var top = mb.V(new Vector3(0f, 0.18f, 0f)); var bot = mb.V(new Vector3(0f, -0.18f, 0f));
                var ring = new int[4];
                for (int i = 0; i < 4; i++) ring[i] = mb.V(new Vector3(Mathf.Cos(i * Mathf.PI / 2f) * 0.13f, 0f, Mathf.Sin(i * Mathf.PI / 2f) * 0.13f));
                for (int i = 0; i < 4; i++) { mb.Tri(1, top, ring[(i + 1) % 4], ring[i]); mb.Tri(1, bot, ring[i], ring[(i + 1) % 4]); }
                mb.Pop();
            }
            string mn = "M_L_Stand_" + name.Split('_').Last();
            LMat(mn, col, 0.4f);
            var go = SceneMesh("Preview_" + name, stagePreview, mb, mn, "M_L_LanternGold");
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void PreviewTube(string name, List<Vector3> pts, float r, string mat)
        {
            var mb = new MeshBuilder(1);
            mb.Tube(0, pts, r, 6);
            var go = SceneMesh("Preview_" + name, stagePreview, mb, mat);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static List<Vector3> Arc(Vector3 a, Vector3 b, float lift, int n)
        {
            var res = new List<Vector3>();
            for (int i = 0; i <= n; i++) { float t = i / (float)n; res.Add(Vector3.Lerp(a, b, t) + Vector3.up * (4f * lift * t * (1f - t))); }
            return res;
        }

        // ================================================================== scene triangles (floors and clearance checks)
        class TriSet { public List<Vector3> v = new List<Vector3>(); public List<string> owner = new List<string>(); public Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>(); }
        static TriSet sceneTris;
        const float TriCell = 2f;

        static long TriKey(int x, int z) { return ((long)x << 32) ^ (uint)z; }

        /// <summary>Every visible static mesh triangle of the environment (not the train, bosses, effects or stand-ins).</summary>
        static void CollectSceneTris()
        {
            sceneTris = new TriSet();
            // only where the levels are: the villa, the forest drop-off and maze, the mine, the castle hall
            var regions = new[]
            {
                new Bounds(new Vector3(0f, 6f, -126f), new Vector3(44f, 30f, 44f)),
                new Bounds(new Vector3(57f, 6f, -55f), new Vector3(92f, 40f, 96f)),
                new Bounds(new Vector3(118f, 12f, 70f), new Vector3(60f, 50f, 76f)),
                new Bounds(new Vector3(0f, 32f, 178f), new Vector3(44f, 34f, 44f)),
            };
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                var b = mr.bounds;
                if (regions.Any(r => r.Intersects(b))) AddTris(mr);
            }
        }

        static void AddTris(MeshRenderer mr)
        {
            if (sceneTris == null || mr == null || !mr.enabled || mr.shadowCastingMode == ShadowCastingMode.ShadowsOnly) return;
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            if (mr.name.EndsWith("_LOD1") || mr.name.EndsWith("_LOD2")) return;   // the full-detail LOD is enough
            for (var t = mr.transform; t != null; t = t.parent)
                if (t.name == DigiPhantTrainName || t.name == "Coaster_Bosses" || t.name == "Train_Placeholder" || t.name == StagePreviewName || t.name == "Coaster_Diamonds" || t.name == LevelsDynName) return;
            var ms = mr.sharedMaterials;
            foreach (var m in ms) if (m != null && m.shader != null && (m.shader.name.Contains("Particle") || m.shader.name.Contains("CandleFlame") || m.shader.name.Contains("Glass"))) return;
            var mesh = mf.sharedMesh;
            if (!mesh.isReadable) return;
            var mtx = mr.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var wv = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++) wv[i] = mtx.MultiplyPoint3x4(verts[i]);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = wv[tris[t]], b = wv[tris[t + 1]], c = wv[tris[t + 2]];
                    int id = sceneTris.v.Count / 3;
                    sceneTris.v.Add(a); sceneTris.v.Add(b); sceneTris.v.Add(c);
                    sceneTris.owner.Add(mr.name);
                    int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / TriCell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / TriCell);
                    int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / TriCell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / TriCell);
                    if ((x1 - x0) * (z1 - z0) > 4000) continue;   // the terrain-sized skirt: H() covers it
                    for (int x = x0; x <= x1; x++)
                        for (int z = z0; z <= z1; z++)
                        {
                            List<int> l;
                            long k = TriKey(x, z);
                            if (!sceneTris.grid.TryGetValue(k, out l)) sceneTris.grid[k] = l = new List<int>();
                            l.Add(id);
                        }
                }
            }
        }

        static void AddTrisUnder(Transform root)
        {
            if (root == null) return;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>()) AddTris(mr);
        }

        static IEnumerable<int> TrisNear(Vector3 p, float r)
        {
            var seen = new HashSet<int>();
            int x0 = Mathf.FloorToInt((p.x - r) / TriCell), x1 = Mathf.FloorToInt((p.x + r) / TriCell);
            int z0 = Mathf.FloorToInt((p.z - r) / TriCell), z1 = Mathf.FloorToInt((p.z + r) / TriCell);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    List<int> l;
                    if (sceneTris.grid.TryGetValue(TriKey(x, z), out l)) foreach (int id in l) if (seen.Add(id)) yield return id;
                }
        }

        /// <summary>Highest surface under p (between p.y + up and p.y - down); the terrain when nothing else is there.</summary>
        static float FloorAt(Vector3 p, float up = 1.2f, float down = 8f)
        {
            float best = H(p.x, p.z);
            if (best > p.y + up || best < p.y - down) best = float.NegativeInfinity;
            if (sceneTris != null)
                foreach (int id in TrisNear(p, 0.01f))
                {
                    Vector3 a = sceneTris.v[id * 3], b = sceneTris.v[id * 3 + 1], c = sceneTris.v[id * 3 + 2];
                    float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    float l1 = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / det;
                    float l2 = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / det;
                    float l3 = 1f - l1 - l2;
                    if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                    float y = l1 * a.y + l2 * b.y + l3 * c.y;
                    if (y <= p.y + up && y >= p.y - down && y > best) best = y;
                }
            return float.IsNegativeInfinity(best) ? p.y : best;
        }

        static Vector3 OnFloor(Vector3 p, float up = 1.2f) { return new Vector3(p.x, FloorAt(p, up), p.z); }

        static Vector3 ClosestOnTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float den = 1f / (va + vb + vc);
            return a + ab * (vb * den) + ac * (vc * den);
        }

        /// <summary>Free radius round a standing character: the distance from its vertical axis (from 0.2 m above its feet
        /// to its height) to the nearest obstacle (floors / ground facing up are not obstacles). 'who' gets the owner.</summary>
        /// <summary>The frost grass along the walk paths is mown (its chunk meshes lose those blades, and the collision set too).</summary>
        static int ClearBladesAlong(StagePath[] paths, float r)
        {
            var pts = new List<Vector3>();
            foreach (var p in paths) for (float d = 0f; d <= p.Length; d += 0.5f) pts.Add(p.Evaluate(d));
            return ClearBladesNear(pts, r);
        }

        /// <summary>Mows the frost grass within r (horizontally) of any of the points.</summary>
        static int ClearBladesNear(List<Vector3> pts, float r)
        {
            Func<Vector3, bool> near = q => { foreach (var p in pts) if ((p.x - q.x) * (p.x - q.x) + (p.z - q.z) * (p.z - q.z) < r * r) return true; return false; };
            var lo = pts.Aggregate(Vector3.positiveInfinity, Vector3.Min) - Vector3.one * (r + 1f);
            var hi = pts.Aggregate(Vector3.negativeInfinity, Vector3.Max) + Vector3.one * (r + 1f);
            int cut = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                if (mr.name != "Blades") continue;
                var b = mr.bounds;
                if (b.max.x < lo.x || b.min.x > hi.x || b.max.z < lo.z || b.min.z > hi.z) continue;
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var mtx = mr.transform.localToWorldMatrix;
                var v = mesh.vertices;
                bool changed = false;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var t = mesh.GetTriangles(s);
                    var keep = new List<int>(t.Length);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 c = mtx.MultiplyPoint3x4((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
                        if (near(c)) { cut++; changed = true; continue; }
                        keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
                    }
                    if (keep.Count != t.Length) mesh.SetTriangles(keep, s, true);
                }
                if (changed) EditorUtility.SetDirty(mesh);
            }
            if (sceneTris != null)
                for (int id = 0; id < sceneTris.owner.Count; id++)
                {
                    if (sceneTris.owner[id] != "Blades") continue;
                    Vector3 c = (sceneTris.v[id * 3] + sceneTris.v[id * 3 + 1] + sceneTris.v[id * 3 + 2]) / 3f;
                    if (near(c)) { sceneTris.v[id * 3] = sceneTris.v[id * 3 + 1] = sceneTris.v[id * 3 + 2] = c; }   // degenerate: ignored
                }
            return cut;
        }

        static Vector3 freeHit, freeFoot;   // nearest obstacle point of the last FreeRadius (for the WARN lines)

        static float FreeRadius(Vector3 foot, float height, out string who, float search = 3f, float stepOver = 0.45f)
        {
            who = "-";
            float best = search;
            if (sceneTris == null) return best;
            float h0 = Mathf.Max(0.2f, Mathf.Min(stepOver, 0.45f));
            foreach (int id in TrisNear(foot, search))
            {
                Vector3 a = sceneTris.v[id * 3], b = sceneTris.v[id * 3 + 1], c = sceneTris.v[id * 3 + 2];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) continue;
                if (Mathf.Abs(n.normalized.y) > 0.75f && Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < foot.y + 0.25f) continue;   // floor under the feet
                float ymin = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), ymax = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                if (ymax < foot.y + stepOver || ymin > foot.y + height) continue;   // steps, kerbs and grass can be stepped over
                for (float h = h0 * 0.5f; h <= height + 1e-3f; h += 0.2f)
                {
                    Vector3 q = foot + Vector3.up * h;
                    Vector3 cp = ClosestOnTri(q, a, b, c);
                    if (cp.y < foot.y + Mathf.Min(0.2f, stepOver) || cp.y > foot.y + height) continue;
                    float d = new Vector2(cp.x - q.x, cp.z - q.z).magnitude;
                    if (d < best) { best = d; who = sceneTris.owner[id]; freeHit = cp; freeFoot = foot; }
                }
            }
            return best;
        }

        /// <summary>Narrowest free radius along a path for characters of a height; logs the result.</summary>
        static float PathClearance(StagePath p, float height, float need)
        {
            float L = p.Length, best = float.MaxValue;
            string who = "-"; float at = 0f; Vector3 hit = Vector3.zero, ft = Vector3.zero;
            for (float d = 0f; d <= L; d += 0.5f)
            {
                Vector3 q = p.Evaluate(d);
                Vector3 foot = OnFloor(q, 0.6f);
                string w;
                float r = FreeRadius(foot, height, out w);
                if (r < best) { best = r; who = w; at = d; hit = freeHit; ft = foot; }
            }
            Log("  " + (best < need ? "WARN " : "") + "levels path " + p.name + ": " + L.ToString("F1") + " m, narrowest free radius " + best.ToString("F2") + " m at " + at.ToString("F1") + " m (" + who + "), needs " + need.ToString("F2")
                + (best < need ? "; foot " + ft.ToString("F2") + " obstacle point " + hit.ToString("F2") : ""));
            return best;
        }

        static void CheckMark(StageMark m, float height)
        {
            string who;
            float r = FreeRadius(m.transform.position, height, out who);
            Log("  " + (r < m.radius ? "WARN " : "") + "levels mark " + m.name + ": free radius " + r.ToString("F2") + " m (" + who + "), needs " + m.radius.ToString("F2"));
        }
    }
}
