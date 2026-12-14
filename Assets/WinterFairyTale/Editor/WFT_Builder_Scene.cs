// Winter Fairy Tale environment builder - world layout, terrain, scattering, lighting, FX, cameras.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        // ------------------------------------------------------------------ layout (metres, XZ plane; +Z = north, castle side)
        static readonly Vector2 WorldC = new Vector2(0f, 15f);
        const float RimStart = 165f, RimEnd = 255f, CastleScale = 1.3f;
        static readonly Vector2 PlazaC = new Vector2(0f, -132f);
        const float PlazaY = 1.0f;
        static readonly Vector2 CourtC = new Vector2(-78f, 62f);
        const float CourtY = 1.6f;
        static readonly Vector2 CastleC = new Vector2(0f, 180f);
        const float CastleY = 17f;
        static readonly Vector2 LakeC = new Vector2(15f, 15f);
        const float LakeRX = 48f, LakeRZ = 34f;
        static readonly Vector2 ChanA = new Vector2(4f, -14f), ChanB = new Vector2(4f, -44f);
        const float ChanW = 7f;
        static readonly Vector2 IslandC = new Vector2(31f, 24f);
        const float IslandR = 5.5f;
        static readonly Vector3 BridgePos = new Vector3(4f, 0f, -32f);
        const float TerrainSize = 540f;
        const int TerrainRes = 320;

        static readonly Vector2[] CorridorCtrl =
        {
            new Vector2(0, -108), new Vector2(-4, -82), new Vector2(12, -62), new Vector2(42, -48), new Vector2(66, -22),
            new Vector2(80, 10), new Vector2(74, 46), new Vector2(46, 78), new Vector2(14, 95), new Vector2(-20, 98),
            new Vector2(-46, 90), new Vector2(-50, 50), new Vector2(-60, 10), new Vector2(-64, -30), new Vector2(-50, -70),
            new Vector2(-28, -100), new Vector2(-12, -116)
        };
        static readonly Vector2[] FootpathCtrl =
        {
            new Vector2(-62, -34), new Vector2(-40, -36), new Vector2(-22, -33), new Vector2(-9.5f, -32),
            new Vector2(17.5f, -32), new Vector2(30, -36), new Vector2(42, -46)
        };

        static List<Vector2> corridor, footpath;
        static bool corridorClosed = true;   // false when the coaster track is a one-way ride
        // Snow Ridge: the ground keeps the shape the Blender scene was modelled on (flattened along the classic demo track),
        // so the Blender firs, grass and ridge sit where they were placed; the new route only drives placement checks
        static List<Vector2> terrainCorridor;
        // palace house (coaster start station building) and the garden statue by the pond
        static readonly Vector2 HouseC = new Vector2(0f, -132f);
        static readonly Vector2 StatueC = new Vector2(-21f, -22f);
        static Vector3 heroCamPos, heroCamTarget;

        struct CamSpec { public string name; public Vector3 pos, target; public float fov, near; } // near > 0: cutaway (clips what is closer)
        static List<CamSpec> camSpecs;

        static void DefineCameras()
        {
            heroCamPos = new Vector3(-3f, 7.6f, -72f);
            heroCamTarget = new Vector3(7f, 15f, 165f);
            Vector2 toward = (new Vector2(-38f, 36f) - CourtC).normalized;
            camSpecs = new List<CamSpec>
            {
                new CamSpec { name = "Cam01_Hero_Bridge_Lake_Castle", pos = heroCamPos, target = heroCamTarget, fov = 50f },
                new CamSpec { name = "Cam02_Overview_Aerial", pos = new Vector3(165f, 135f, -215f), target = new Vector3(-8f, 0f, 25f), fov = 50f },
                new CamSpec { name = "Cam03_PalaceHouse_Spiral", pos = new Vector3(HouseC.x + 40f, 26f, HouseC.y - 42f), target = new Vector3(HouseC.x + 2f, 11f, HouseC.y + 2f), fov = 55f },
                new CamSpec { name = "Cam04_SnowForest", pos = G(-62f, -12f, 3.2f), target = G(-48f, -72f, 4f), fov = 55f },
                new CamSpec { name = "Cam05_CircleCourtyard", pos = new Vector3(CourtC.x + toward.x * 44f, CourtY + 13f, CourtC.y + toward.y * 44f), target = new Vector3(CourtC.x, CourtY + 1f, CourtC.y), fov = 50f },
                new CamSpec { name = "Cam06_Castle_Closeup", pos = new Vector3(42f, 15f, 92f), target = new Vector3(0f, CastleY + 30f, CastleC.y), fov = 50f },
                new CamSpec { name = "Cam07_LakeShore_East", pos = G(70f, 22f, 2.6f), target = new Vector3(-20f, 6f, -10f), fov = 55f },
                // palace house interior: kitchen, a cutaway "doll's house" section from the east, the bedroom, the front door.
                // The coaster runs from the foot of the stairs (house local z 1.3) along x = 0 out of the front door (z 6.8).
                new CamSpec { name = "Cam14_House_Kitchen", pos = new Vector3(HouseC.x + 2.3f, PlazaY + 0.55f + 0.6f + 2.1f, HouseC.y - 0.5f), target = new Vector3(HouseC.x - 2.0f, PlazaY + 0.55f + 0.6f + 0.9f, HouseC.y + 1.6f), fov = 70f },
                new CamSpec { name = "Cam15_House_Cutaway", pos = new Vector3(HouseC.x + 17.6f, PlazaY + 0.55f + 4.7f, HouseC.y + 1.6f), target = new Vector3(HouseC.x, PlazaY + 0.55f + 4.7f, HouseC.y + 1.6f), fov = 52f, near = 10.7f },
                new CamSpec { name = "Cam16_House_Bedroom", pos = new Vector3(HouseC.x - 1.8f, PlazaY + 0.55f + 5.0f + 1.8f, HouseC.y + 4.4f), target = new Vector3(HouseC.x + 5.0f, PlazaY + 0.55f + 5.0f + 1.4f, HouseC.y - 0.4f), fov = 66f },
                new CamSpec { name = "Cam17_House_Entrance", pos = new Vector3(HouseC.x + 0.35f, PlazaY + 0.55f + 0.6f + 3.65f, HouseC.y + 6.55f), target = new Vector3(HouseC.x - 0.2f, PlazaY + 0.55f + 0.6f + 0.9f, HouseC.y - 0.2f), fov = 68f },
                // section along the ride's first metres: the (slightly tilted) near plane cuts the villa at x = +2.15 at floor level
                // and x = +1.6 at door height (inside the east wall of the entrance vestibule, outside the 1.56 m wide train), so the whole route shows - stair foot, parked train, hall doorway, vestibule, front
                // door, porch and the curl onto the spiral (Cam15 keeps the full-width dollhouse view)
                new CamSpec { name = "Cam25_House_TrackSection", pos = new Vector3(HouseC.x + 17.6f, PlazaY + 0.55f + 6.3f, HouseC.y + 5.8f), target = new Vector3(HouseC.x, PlazaY + 0.55f + 3.4f, HouseC.y + 5.8f), fov = 40f, near = 16.1f },
                new CamSpec { name = "Cam09_Statue_Pond", pos = G(StatueC.x - 7.5f, StatueC.y - 11f, 3.4f), target = new Vector3(StatueC.x + 1.2f, 4.4f, StatueC.y + 1.5f), fov = 50f },
            };
            if (PartyHallOn)
            {
                // the castle's birthday hall: inside overview, and the last picture of the game (the four-colour candle)
                camSpecs.Add(new CamSpec { name = "Cam23_PartyHall_Interior", pos = PartyOrigin + new Vector3(-4.5f, 3.5f, -4.3f), target = PartyOrigin + new Vector3(0.7f, 4.6f, 1.8f), fov = 66f, near = 0.1f });
                camSpecs.Add(new CamSpec { name = "Cam24_Finale_Candle", pos = PartyOrigin + new Vector3(0f, 5.9f, -4.6f), target = PartyOrigin + new Vector3(0f, 9.4f, 0.8f), fov = 36f, near = 0.1f });
            }
            if (coaster != null) AddCoasterCameras();
        }

        static bool NearCam(Vector2 p, float r = 14f)
        {
            foreach (var c in camSpecs)
                if (c.pos.y < 60f && Vector2.Distance(p, new Vector2(c.pos.x, c.pos.z)) < r) return true;
            return false;
        }

        static float Smooth01(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        static float DistPath(List<Vector2> path, Vector2 p, bool closed)
        {
            float d = float.MaxValue;
            int n = path.Count;
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++) d = Mathf.Min(d, DistSeg(p, path[i], path[(i + 1) % n]));
            return d;
        }

        static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        static List<Vector2> CatmullRom(Vector2[] ctrl, bool closed, int sub)
        {
            var res = new List<Vector2>();
            int n = ctrl.Length;
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                Vector2 p0 = ctrl[closed ? (i - 1 + n) % n : Mathf.Max(0, i - 1)];
                Vector2 p1 = ctrl[i];
                Vector2 p2 = ctrl[(i + 1) % n];
                Vector2 p3 = ctrl[closed ? (i + 2) % n : Mathf.Min(n - 1, i + 2)];
                for (int k = 0; k < sub; k++)
                {
                    float t = k / (float)sub, t2 = t * t, t3 = t2 * t;
                    res.Add(0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            if (!closed) res.Add(ctrl[n - 1]);
            return res;
        }

        /// <summary>Signed distance to lake water edge (negative = water).</summary>
        static float LakeSDF(float x, float z)
        {
            var p = new Vector2(x, z);
            float qx = (x - LakeC.x) / LakeRX, qz = (z - LakeC.y) / LakeRZ;
            float dm = (Mathf.Sqrt(qx * qx + qz * qz) - 1f) * 38f + WNoise.Fbm2(x * 0.035f, z * 0.035f, 3, 11) * 6f;
            float dc = DistSeg(p, ChanA, ChanB) - ChanW + WNoise.Fbm2(x * 0.08f, z * 0.08f, 2, 12) * 1.0f;
            float d = SmoothMin(dm, dc, 8f);
            float di = Vector2.Distance(p, IslandC) - IslandR;
            return Mathf.Max(d, -di);
        }

        static float BaseNoiseHeight(float x, float z)
        {
            return Mathf.Max(0.7f, 1.5f + 1.1f * WNoise.Fbm2(x * 0.012f, z * 0.012f, 3, 1));
        }

        /// <summary>Ground height function shared by the terrain mesh and every placement.</summary>
        static float H(float x, float z)
        {
            var p = new Vector2(x, z);
            float b = Mathf.Max(0.7f, BaseNoiseHeight(x, z) + 0.35f * WNoise.Fbm2(x * 0.05f, z * 0.05f, 2, 2));
            float r = Vector2.Distance(p, WorldC);
            float e = Smooth01(RimStart, RimEnd, r);
            b += e * e * 46f + e * 18f * (0.5f + 0.5f * WNoise.Fbm2(x * 0.02f + 5f, z * 0.02f, 3, 3));
            float hill = 1f - Smooth01(54f, 102f, Vector2.Distance(p, CastleC));
            b = Mathf.Lerp(b, CastleY, hill);
            float dcor = terrainCorridor != null ? DistPath(terrainCorridor, p, false) : DistPath(corridor, p, corridorClosed);
            b = Mathf.Lerp(b, BaseNoiseHeight(x, z), (1f - Smooth01(5f, 14f, dcor)) * 0.75f * (1f - hill));
            if (SnowRidge && PastelLook) b += ForestHills(x, z);
            b = Mathf.Lerp(b, PlazaY, 1f - Smooth01(24f, 36f, Vector2.Distance(p, PlazaC)));
            b = Mathf.Lerp(b, CourtY, 1f - Smooth01(26f, 38f, Vector2.Distance(p, CourtC)));
            float s = LakeSDF(x, z);
            if (s < 7f)
            {
                float shore = Smooth01(-4f, 6f, s);
                float bed = -2.4f + Mathf.Clamp(s, -20f, 0f) * 0.04f;
                b = Mathf.Lerp(bed, b, shore);
            }
            return b;
        }

        /// <summary>Story v2: small rounded hills on the flat the forest run crosses (villa -> mist stop). Deterministic bumps
        /// on a jittered 17 m grid; flattened at the two forest stations, round the villa and towards the lake.</summary>
        static float ForestHills(float x, float z)
        {
            float mask = Smooth01(0f, 12f, x - 2f) * (1f - Smooth01(-12f, 0f, x - 112f)) * Smooth01(0f, 12f, z + 128f) * (1f - Smooth01(-12f, 0f, z + 6f));
            if (mask <= 0f) return 0f;
            var p = new Vector2(x, z);
            mask *= Smooth01(30f, 42f, Vector2.Distance(p, PlazaC));
            mask *= Smooth01(4f, 16f, DistSeg(p, new Vector2(60f, -45f), new Vector2(88f, -45f)));      // mist stop platform + stub
            mask *= Smooth01(4f, 16f, DistSeg(p, new Vector2(96f, -11.5f), new Vector2(115f, -0.5f)));  // forest pickup platform
            mask *= Smooth01(6f, 20f, LakeSDF(x, z));
            if (mask <= 0f) return 0f;
            const float cell = 17f;
            int cx = Mathf.FloorToInt(x / cell), cz = Mathf.FloorToInt(z / cell);
            float h = 0f;
            for (int i = cx - 1; i <= cx + 1; i++)
                for (int j = cz - 1; j <= cz + 1; j++)
                {
                    uint k = (uint)(i * 73856093) ^ (uint)(j * 19349663) ^ 0x5bd1e995u;
                    k ^= k >> 13; k *= 0x2c1b3c6du; k ^= k >> 12; k *= 0x297a2d39u; k ^= k >> 15;
                    float r1 = (k & 1023) / 1023f, r2 = ((k >> 10) & 1023) / 1023f, r3 = ((k >> 20) & 1023) / 1023f;
                    if (r3 < 0.3f) continue;                                   // some cells stay flat
                    Vector2 c = new Vector2((i + 0.2f + 0.6f * r1) * cell, (j + 0.2f + 0.6f * r2) * cell);
                    float rad = 6.5f + 5.5f * r3, ht = 1.1f + 1.9f * r1 * r3;
                    float d2 = (p - c).sqrMagnitude / (rad * rad);
                    if (d2 < 4f) h += ht * Mathf.Exp(-2.2f * d2);
                }
            return h * mask;
        }

        static Vector3 G(float x, float z, float yOffset = 0f) { return new Vector3(x, H(x, z) + yOffset, z); }

        // ------------------------------------------------------------------ scene
        static void BuildScene()
        {
            // Ride corridor: derived from the coaster track file when present (CorridorCtrl is only the fallback).
            corridor = CatmullRom(CorridorCtrl, true, 8);
            corridorClosed = true;
            footpath = CatmullRom(FootpathCtrl, false, 6);
            coaster = null;
            terrainCorridor = null;
            ResetSnowRidge();
            ResetLevels();
            if (SnowRidge)
            {
                try
                {
                    var classic = JsonUtility.FromJson<CoasterTrackFile>(File.ReadAllText(Path.Combine(ProjectRoot, Root + "/TrackData/CoasterTrack.json")));
                    if (classic != null && classic.nodes != null && classic.nodes.Length > 3) terrainCorridor = CoasterNodeRouteXZ(classic);
                }
                catch (Exception e) { Log("  WARN snow ridge: classic track for the terrain shape not readable: " + e.Message); }
            }
            try
            {
                var trackFile = LoadCoasterFile();
                if (trackFile != null)
                {
                    corridorClosed = trackFile.closed;
                    corridor = CoasterNodeRouteXZ(trackFile);   // pass 1: rough footprint so H() can resolve relative heights
                    PrepareCoaster(trackFile);
                    corridor = CoasterCorridorXZ(coaster);      // pass 2: exact footprint of the generated track
                }
            }
            catch (Exception e)
            {
                Log("  WARN coaster track file could not be used, building without track: " + e.Message);
                coaster = null;
                corridor = CatmullRom(CorridorCtrl, true, 8);
                corridorClosed = true;
            }
            DefineCameras();

            var scene = SceneManager.GetActiveScene();
            var envRoot = new GameObject("WinterFairyTale_Environment").transform;

            var terrainRoot = Group("Terrain", envRoot);
            BuildTerrain(terrainRoot);
            BuildPaths(terrainRoot);

            var plaza = Group("Zone1_CastleEntrancePlaza", envRoot);
            BuildPlazaZone(plaza);
            var lake = Group("Zone3_DreamLake_Bridge", envRoot);
            BuildLakeZone(lake);
            var court = Group("Zone4_CircleCourtyard", envRoot);
            BuildCourtyardZone(court);
            var castle = Group("Zone5_FairyCastle", envRoot);
            ExternalCastleBounds = default;
            if (UseExternalCastle) BuildExternalCastle(castle);
            else Place("FairyCastle", castle, new Vector3(CastleC.x, CastleY, CastleC.y), 0f, CastleScale);
            var forest = Group("Zone2_SnowForest", envRoot);
            BuildForest(forest);
            var bg = Group("Zone6_Background", envRoot);
            BuildBackground(bg);
            if (SnowRidge) BuildSnowRidgeExterior(envRoot);   // Blender scene: its own trees, frost grass, snow ridge + tunnel
            if (coaster != null) BuildCoaster(Group("Zone7_RollerCoaster", envRoot));
            if (coaster != null) BuildLevels(envRoot);       // Snow Ridge story levels (kitchen, forest maze, mine, dark hall, party)

            foreach (Transform child in envRoot) SetStaticRecursive(child.gameObject);

            BuildLighting();
            BuildAtmosphere();
            if (DreamLook) BuildDreamFX();
            if (PastelLook && !SnowRidge) BuildCloudSea();   // Snow Ridge: clear foothill haze like the Blender scene
            if (SnowRidge) SnowRidgeLighting();
            BuildReservedZones();
            BuildCameras();
            if (SnowRidge) AddSnowRidgeCameras();
            FinishLevels();           // level cameras, the puzzle's cake photo, STAGE_HOOKS.md
            FinishDigiPhantTrain();   // follow camera + clearance sweep (needs the whole scene)
            BakeLakeReflection();
            LogRenderCost();

            EditorSceneManager.MarkSceneDirty(scene);
            foreach (var m in mats.Values) if (m != null) EditorUtility.SetDirty(m); // materials tweaked during scene build
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
            Log("  scene saved: " + ScenePath);
        }

        static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static void SetStaticRecursive(GameObject go)
        {
            if (go.name == "Coaster_Diamonds" || go.name == "Coaster_Bosses" || go.name == "Train_Placeholder" || go.name == DigiPhantTrainName || go.name == SnowRidgeTreesName
                || go.name == LevelsDynName) return; // animated / moving: must stay dynamic
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            foreach (Transform c in go.transform) SetStaticRecursive(c.gameObject);
        }

        // ------------------------------------------------------------------ terrain
        static void BuildTerrain(Transform parent)
        {
            var mb = new MeshBuilder(1);
            int n = TerrainRes;
            float x0 = WorldC.x - TerrainSize * 0.5f, z0 = WorldC.y - TerrainSize * 0.5f;
            // grid lines are 1 m apart across the lake and about 2.1 m elsewhere: with even 2 m cells the water's edge was
            // a row of straight facets (very visible from the hero camera, 20 m from the near shore)
            float[] gx = TerrainLines(n, x0, TerrainSize, LakeC.x - LakeRX - 14f, LakeC.x + LakeRX + 16f);
            float[] gz = TerrainLines(n, z0, TerrainSize, ChanB.y - ChanW - 10f, LakeC.y + LakeRZ + 12f);
            var idx = new int[n + 1, n + 1];
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = gx[i], z = gz[j];
                    idx[i, j] = mb.V(new Vector3(x, H(x, z), z));
                }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    // WFT: L3 v3 - the mine is dug into the ground under the cave mountain: no terrain inside it
                    if (TerrainUnderMine(gx[i], gz[j]) && TerrainUnderMine(gx[i + 1], gz[j]) && TerrainUnderMine(gx[i], gz[j + 1]) && TerrainUnderMine(gx[i + 1], gz[j + 1])) continue;
                    mb.Quad(0, idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1]);
                }
            var ground = SceneMesh("Ground_SnowTerrain", parent, mb, SnowRidge ? "M_SR_Terrain" : "M_Snow");
            ground.AddComponent<MeshCollider>();
            // the terrain only receives shadows: casting them from the whole 540 m mesh costs a lot and adds nothing
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var skirt = new MeshBuilder(1);
            // Keep the horizon skirt outside the playable area so it cannot cut through the mine below ground.
            skirt.Lathe(0, new[] { V2(1200f, -1.5f), V2(240f, -1.5f) }, 48);
            var sk = SceneMesh("Ground_FarSkirt", parent, skirt, "M_Snow");
            sk.transform.position = new Vector3(WorldC.x, 0, WorldC.y);
            sk.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>n + 1 grid coordinates from start to start + size, 1 m apart inside [fineA, fineB] and evenly spread outside.</summary>
        static float[] TerrainLines(int n, float start, float size, float fineA, float fineB)
        {
            int nFine = Mathf.RoundToInt(fineB - fineA);
            float lenA = fineA - start, lenB = start + size - fineB;
            int nA = Mathf.RoundToInt((n - nFine) * lenA / (lenA + lenB)), nB = n - nFine - nA;
            var g = new float[n + 1];
            for (int i = 0; i <= n; i++)
                g[i] = i <= nA ? start + lenA * i / nA
                     : i <= nA + nFine ? fineA + (fineB - fineA) * (i - nA) / nFine
                     : fineB + lenB * (i - nA - nFine) / nB;
            return g;
        }

        static void Ribbon(MeshBuilder mb, List<Vector2> pts, float width, bool closed, float lift)
        {
            int n = pts.Count;
            var L = new int[n]; var Rr = new int[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = pts[closed ? (i - 1 + n) % n : Mathf.Max(0, i - 1)];
                Vector2 next = pts[closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1)];
                Vector2 d = (next - prev).normalized;
                Vector2 side = new Vector2(-d.y, d.x) * (width * 0.5f);
                Vector2 a = pts[i] + side, b = pts[i] - side;
                L[i] = mb.V(G(a.x, a.y, lift));
                Rr[i] = mb.V(G(b.x, b.y, lift));
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int i1 = (i + 1) % n;
                mb.TriFacing(0, L[i], Rr[i], Rr[i1], Vector3.up);
                mb.TriFacing(0, L[i], Rr[i1], L[i1], Vector3.up);
            }
        }

        static void BuildPaths(Transform parent)
        {
            // Packed-snow path along the reserved ride corridor + footpath to the bridge.
            var mb = new MeshBuilder(1);
            var dense = new List<Vector2>();
            for (int i = 0; i < corridor.Count; i++)
            {
                Vector2 a = corridor[i], b = corridor[(i + 1) % corridor.Count];
                int k = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 2f));
                for (int s = 0; s < k; s++) dense.Add(Vector2.Lerp(a, b, s / (float)k));
            }
            // skip the part that lies on the plaza platform
            var segments = new List<List<Vector2>>();
            var cur = new List<Vector2>();
            foreach (var p in dense)
            {
                bool onPlaza = Vector2.Distance(p, PlazaC) < 22.5f;
                if (onPlaza) { if (cur.Count > 1) segments.Add(cur); cur = new List<Vector2>(); }
                else cur.Add(p);
            }
            if (cur.Count > 1) segments.Add(cur);
            // the pink guide path only marks the reserved corridor; once the real track exists it is not drawn
            if (coaster == null) foreach (var s in segments) Ribbon(mb, s, 6.5f, false, 0.12f);
            var fp = new List<Vector2>();
            for (int i = 0; i < footpath.Count - 1; i++)
            {
                Vector2 a = footpath[i], b = footpath[i + 1];
                int k = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 2f));
                for (int s = 0; s < k; s++) fp.Add(Vector2.Lerp(a, b, s / (float)k));
            }
            fp.Add(footpath[footpath.Count - 1]);
            var west = fp.FindAll(p => p.x <= -9.5f);
            var east = fp.FindAll(p => p.x >= 17.5f);
            if (west.Count > 1) Ribbon(mb, west, 3.2f, false, 0.1f);
            if (east.Count > 1) Ribbon(mb, east, 3.2f, false, 0.1f);
            var go = SceneMesh("Paths_PackedSnow", parent, mb, "M_SnowPath");
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ zones
        static bool NearCorridor(Vector2 p, float d) { return DistPath(corridor, p, corridorClosed) < d; }

        static void BuildPlazaZone(Transform parent)
        {
            Vector3 c = new Vector3(PlazaC.x, PlazaY + 0.55f, PlazaC.y);
            Place("PlazaPlatform", parent, c);
            // three-storey palace house in the middle of the plaza: the coaster departs from here and spirals around it
            Place("PalaceHouse", parent, new Vector3(HouseC.x, PlazaY + 0.55f, HouseC.y), 0f);
            // rooms inside (separate object; it sits in the shell's shadow and is lit by its own lamps)
            var inside = Place("PalaceHouse_Interior", parent, new Vector3(HouseC.x, PlazaY + 0.55f, HouseC.y), 0f);
            foreach (var r in inside.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            // grand departure arch on the north edge, spanning the corridor
            Place("EntranceArch", parent, new Vector3(PlazaC.x, PlazaY + 0.55f, PlazaC.y + 21.5f), 0f);
            var lights = new MeshBuilder(2);
            var lampTops = new List<Vector3>();
            for (int i = 0; i < 12; i++)
            {
                float a = Mathf.PI * 0.5f + (i + 0.5f) * Mathf.PI * 2f / 12f;
                var p2 = PlazaC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 20.3f;
                bool blocked = NearCorridor(p2, 7.5f) || Mathf.Abs(p2.x - PlazaC.x) < 9f && p2.y > PlazaC.y;
                if (blocked) { lampTops.Add(Vector3.zero); continue; }
                var pos = new Vector3(p2.x, PlazaY + 0.55f, p2.y);
                Place("Lamppost", parent, pos, R(0, 360));
                lampTops.Add(pos + Vector3.up * 4.0f);
                // planter between lamps
                float a2 = a + Mathf.PI / 12f;
                var q2 = PlazaC + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * 20.6f;
                if (!NearCorridor(q2, 7.5f) && !(Mathf.Abs(q2.x - PlazaC.x) < 9f && q2.y > PlazaC.y))
                {
                    var pl = new Vector3(q2.x, PlazaY + 0.55f, q2.y);
                    Place("Planter", parent, pl, R(0, 360));
                    Place(i % 3 == 0 ? "Tree_PinkSmall" : "Bush_A", parent, pl + Vector3.up * 0.7f, R(0, 360), i % 3 == 0 ? 0.8f : 0.7f);
                }
            }
            for (int i = 0; i < lampTops.Count; i++)
            {
                var a = lampTops[i]; var b = lampTops[(i + 1) % lampTops.Count];
                if (a == Vector3.zero || b == Vector3.zero) continue;
                StringLights(lights, 0, 1, a, b, 0.9f, 0.9f, 0.08f);
            }
            var lg = SceneMesh("Plaza_StringLights", parent, lights, "M_GlowWarm", "M_Wire");
            lg.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // benches facing the centre (outer ring, centre kept open)
            foreach (float deg in new[] { 200f, 250f, 290f, 340f })
            {
                float a = deg * Mathf.Deg2Rad;
                var p2 = PlazaC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 17.2f;
                if (NearCorridor(p2, 6f)) continue;
                float rotY = Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg + 180f;
                Place("Bench", parent, new Vector3(p2.x, PlazaY + 0.55f, p2.y), rotY);
            }
            // trees & bushes around the plaza rim (off the platform)
            for (int i = 0; i < 26; i++)
            {
                float a = R(0, Mathf.PI * 2f);
                var p2 = PlazaC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R(25f, 33f);
                if (NearCorridor(p2, 8f) || NearCam(p2, 9f)) continue;
                string pf = i % 4 == 0 ? "Tree_Pink" : i % 4 == 1 ? "Tree_Lavender" : i % 4 == 2 ? "Bush_B" : "Pine_Small";
                Place(pf, parent, G(p2.x, p2.y, -0.15f), R(0, 360), R(0.8f, 1.15f));
            }
        }

        static void BuildLakeZone(Transform parent)
        {
            // water surface
            var mb = new MeshBuilder(1);
            mb.Face(0, new Vector3(-52f, 0f, -66f), new Vector3(134f, 0, 0), new Vector3(0, 0, 132f));   // wider than every shore: no straight cut-off edges
            var water = SceneMesh("Lake_Water", parent, mb, SnowRidge ? "M_SR_Lake" : "M_LakeWater");
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // decorative footbridge across the channel
            Place("ArchBridge", parent, BridgePos, 0f);
            // shoreline decoration
            int rocks = 0, grass = 0, trees = 0, guard = 0;
            while ((rocks < 46 || grass < 70 || trees < 30) && guard++ < 20000)
            {
                float x = R(-55f, 85f), z = R(-58f, 66f);
                float s = LakeSDF(x, z);
                var p2 = new Vector2(x, z);
                if (NearCorridor(p2, 7f) || DistPath(footpath, p2, false) < 3f || NearCam(p2, 8f) || Vector2.Distance(p2, StatueC) < 7f) continue;
                if (Mathf.Abs(x - BridgePos.x) < 15f && Mathf.Abs(z - BridgePos.z) < 4.5f) continue;
                if (s > 0.2f && s < 2.6f && rocks < 46)
                {
                    string pf = rocks % 3 == 0 ? "Rock_C" : rocks % 3 == 1 ? "Rock_A" : "Rock_B";
                    Place(pf, parent, G(x, z, -0.35f), R(0, 360), R(0.5f, 1.2f), R(-8, 8), R(-8, 8));
                    rocks++;
                }
                else if (s > 1.5f && s < 6f && grass < 70)
                {
                    Place("FrostGrass", parent, G(x, z), R(0, 360), R(0.8f, 1.5f));
                    grass++;
                }
                else if (s > 7f && s < 15f && trees < 30)
                {
                    if (InHeroView(p2)) continue;
                    string pf = trees % 5 == 0 ? "Tree_Golden" : trees % 5 == 1 ? "Tree_Pink" : trees % 5 == 2 ? "Tree_Lavender" : trees % 5 == 3 ? "Pine_Frost" : "Tree_PinkSmall";
                    Place(pf, parent, G(x, z, -0.15f), R(0, 360), R(0.85f, 1.2f));
                    trees++;
                }
            }
            // garden statue on the west shore near the bridge, turned towards the hero camera
            Vector3 toCam = new Vector3(heroCamPos.x - StatueC.x, 0f, heroCamPos.z - StatueC.y);
            Place("GardenStatue", parent, G(StatueC.x, StatueC.y, -0.05f), Quaternion.LookRotation(toCam).eulerAngles.y);
            // island
            Place("Tree_Golden", parent, G(IslandC.x, IslandC.y, -0.1f), 30f, 1.1f);
            Place("Rock_A", parent, G(IslandC.x + 3f, IslandC.y - 1.5f, -0.3f), 60f, 0.9f);
            Place("SnowMound", parent, G(IslandC.x - 1.5f, IslandC.y + 1f, -0.2f), 10f, 0.8f);
            // lakeside bench near the bridge (reference: bench under the snowy tree)
            Place("Bench", parent, G(-16f, -40f, 0f), 35f);
            Place("Tree_Pink", parent, G(-19f, -44f, -0.1f), 0f, 1.1f);
            Place("Lamppost", parent, G(-13f, -37f, 0f), 0f, 0.8f);
            Place("Lamppost", parent, G(21f, -36f, 0f), 0f, 0.8f);
        }

        static void BuildCourtyardZone(Transform parent)
        {
            Vector3 c = new Vector3(CourtC.x, CourtY + 0.3f, CourtC.y);
            Vector2 toward = (new Vector2(-38f, 36f) - CourtC).normalized; // front faces the corridor / lake
            float rotY = Quaternion.LookRotation(new Vector3(-toward.x, 0, -toward.y)).eulerAngles.y;
            var court = Place("CircleCourtyard", parent, c, rotY);
            var lights = new MeshBuilder(2);
            var tops = new List<Vector3>();
            // colonnade on the back half only, the front stays open
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.Lerp(40f, 320f, i / 10f) * Mathf.Deg2Rad; // measured from the front direction
                Vector3 local = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * 21.6f;
                Vector3 world = court.transform.TransformPoint(local);
                Place("DecorColumn", parent, world, R(0, 360));
                tops.Add(world + Vector3.up * 5.9f);
            }
            for (int i = 0; i < tops.Count - 1; i++) StringLights(lights, 0, 1, tops[i], tops[i + 1], 1.0f, 0.9f, 0.085f);
            var lg = SceneMesh("Courtyard_StringLights", parent, lights, "M_GlowWarm", "M_Wire");
            lg.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // backdrop trees behind the colonnade
            for (int i = 0; i < 22; i++)
            {
                float a = R(70f, 290f) * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * R(27f, 36f);
                Vector3 w = court.transform.TransformPoint(local);
                var p2 = new Vector2(w.x, w.z);
                if (NearCorridor(p2, 8f)) continue;
                string pf = i % 3 == 0 ? "Tree_Lavender" : i % 3 == 1 ? "Pine_Pink" : "Pine_Frost";
                Place(pf, parent, G(w.x, w.z, -0.15f), R(0, 360), R(0.9f, 1.25f));
            }
            for (int i = 0; i < 8; i++)
            {
                float a = R(60f, 300f) * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * R(23f, 25f);
                Vector3 w = court.transform.TransformPoint(local);
                Place(i % 2 == 0 ? "SnowMound" : "Bush_A", parent, G(w.x, w.z, -0.1f), R(0, 360), R(0.4f, 0.7f));
            }
        }

        /// <summary>Top surface of the procedural castle base (two elliptical terraces + the grand stairs, see
        /// BuildCastleBase) at a world position, or -infinity outside it.</summary>
        static float CastleBaseTop(float x, float z)
        {
            float lx = (x - CastleC.x) / CastleScale, lz = (z - CastleC.y) / CastleScale;
            float top = float.NegativeInfinity;
            if ((lx / 34f) * (lx / 34f) + (lz / 24f) * (lz / 24f) <= 1f) top = 5f;
            if ((lx / 26f) * (lx / 26f) + (lz / 17f) * (lz / 17f) <= 1f) top = 9f;
            if (Mathf.Abs(lx) <= 5f && lz >= -33f && lz < -24f) top = Mathf.Max(top, (Mathf.Min(9, Mathf.FloorToInt((lz + 33f) / 0.9f)) + 1) * 0.5f);
            if (Mathf.Abs(lx) <= 4.5f && lz >= -23.4f && lz < -17f) top = Mathf.Max(top, 5f + (Mathf.Min(7, Mathf.FloorToInt((lz + 23.4f) / 0.8f)) + 1) * 0.5f);
            return float.IsNegativeInfinity(top) ? top : CastleY + CastleScale * top;
        }

        static bool InHeroView(Vector2 p)
        {
            // keep the lake + castle sight line from the hero camera clear of tall trees
            Vector2 cam = new Vector2(heroCamPos.x, heroCamPos.z);
            Vector2 dir = (new Vector2(heroCamTarget.x, heroCamTarget.z) - cam).normalized;
            Vector2 d = p - cam;
            float along = Vector2.Dot(d, dir);
            if (along < 0f) return false;
            float across = Mathf.Abs(d.x * dir.y - d.y * dir.x);
            return across < 9f + along * 0.14f && along < 270f && along > 14f;
        }

        // Forest density and colour. ForestKeep is the share of the trees that are planted (1 = all). Thinning takes the
        // loose edges of the groves first, so what is left reads as groves with open snow between them rather than an even
        // sprinkle; it is decided from the position alone, so every remaining tree stays exactly where it was.
        // ForestColour adds the extra pink / lavender / golden trees through the forest and beside the ride.
        static float ForestKeep = 0.67f;     // 380 of 688 forest trees, 424 of 822 far trees
        static bool ForestColour = false;

        static bool ForestThinned(float x, float z, float dens)
        {
            if (ForestKeep >= 0.999f) return false;
            float h = Mathf.Abs(Mathf.Sin(x * 12.9898f + z * 78.233f) * 43758.5453f) % 1f;
            return h > ForestKeep * Mathf.Lerp(0.6f, 1.4f, Smooth01(0.5f, 0.8f, dens));
        }

        static void BuildForest(Transform parent)
        {
            var trees = Group("Trees", parent);
            var under = Group("Undergrowth", parent);
            var stages = BossStageCentresXZ();
            int count = 0;
            float spacing = 6.2f;
            for (float gz = -175f; gz < 185f; gz += spacing)
                for (float gx = -180f; gx < 180f; gx += spacing)
                {
                    float x = gx + R(-2.6f, 2.6f), z = gz + R(-2.6f, 2.6f);
                    var p = new Vector2(x, z);
                    if (Vector2.Distance(p, WorldC) > RimStart + 12f) continue;
                    if (Vector2.Distance(p, PlazaC) < 36f) continue;
                    if (Vector2.Distance(p, CourtC) < 38f) continue;
                    if (Vector2.Distance(p, CastleC) < 68f) continue;
                    float s = LakeSDF(x, z);
                    if (s < 10f) continue;
                    float dc = DistPath(corridor, p, corridorClosed);
                    if (dc < 9f) continue;
                    if (DistPath(footpath, p, false) < 5f) continue;
                    if (Vector2.Distance(p, StatueC) < 10f) continue;
                    if (Mathf.Abs(x) < 24f && z > 45f && z < 160f) continue; // meadow in front of the castle
                    if (InHeroView(p)) continue;
                    if (NearCam(p)) continue;
                    {
                        // no big trees in the near part of the hero frame (they would cover a third of Cam01)
                        Vector2 hc = new Vector2(heroCamPos.x, heroCamPos.z), hd = (new Vector2(heroCamTarget.x, heroCamTarget.z) - hc).normalized, dp = p - hc;
                        float al = Vector2.Dot(dp, hd), ac = Mathf.Abs(dp.x * hd.y - dp.y * hd.x);
                        if (al > 0f && al < 32f && ac < al * 0.95f) continue;
                    }
                    float dens = 0.5f + 0.5f * WNoise.Fbm2(x * 0.018f, z * 0.018f, 3, 77);
                    float edge = Smooth01(9f, 22f, dc);
                    float prob = Smooth01(0.38f, 0.62f, dens) * (0.35f + 0.65f * edge);
                    if (R(0f, 1f) > prob) continue;
                    float v = WNoise.Fbm2(x * 0.03f + 100f, z * 0.03f, 2, 78);
                    string pf;
                    float roll = R(0f, 1f);
                    // colour is spread through the whole forest and concentrated beside the ride (it used to be almost all
                    // white firs away from the lake); only 'roll' and 'v' decide, no extra random numbers are drawn
                    bool colour = ForestColour && PastelLook;
                    if (roll < (colour ? 0.06f : 0.05f)) pf = "Tree_Lavender";
                    else if (roll < (colour ? 0.12f : 0.09f)) pf = "Tree_Pink";
                    else if (colour && roll < 0.145f && edge > 0.9f) pf = "Tree_Golden";
                    else if (colour && edge < 0.75f && roll > 0.80f) pf = roll > 0.90f ? "Pine_Pink" : "Tree_PinkSmall";
                    else if (v > (colour ? 0.22f : 0.32f)) pf = PastelLook && roll > 0.55f ? (roll < 0.8f ? "Pine_Mid" : "Pine_Tall") : "Pine_Frost"; // pastel: opal trees mixed with white firs
                    else if (v < (colour ? -0.26f : -0.38f)) pf = "Pine_Pink";
                    else if (edge < 0.4f) pf = roll < 0.6f ? "Pine_Small" : "Pine_Mid";
                    else pf = roll < 0.35f ? "Pine_Tall" : roll < 0.6f ? "Pine_Slender" : roll < 0.85f ? "Pine_Mid" : "Pine_Small";
                    bool onStage = OnBossStage(stages, p, 4f);     // keep the boss stages clear (random numbers are still drawn)
                    float tRot = R(0, 360), tScale = R(0.78f, 1.3f), tTiltX = R(-2.5f, 2.5f), tTiltZ = R(-2.5f, 2.5f);
                    if (!onStage && !ForestThinned(x, z, dens)) { Place(pf, trees, G(x, z, -0.2f), tRot, tScale, tTiltX, tTiltZ); count++; }
                    float u = R(0f, 1f);
                    if (u < 0.18f)
                    {
                        float ox = x + R(-3f, 3f), oz = z + R(-3f, 3f);
                        if (DistPath(corridor, new Vector2(ox, oz), corridorClosed) > 8f)
                        {
                            string up = u < 0.06f ? "SnowMound" : u < 0.11f ? "Rock_B" : u < 0.15f ? "Bush_B" : "FrostGrass";
                            float uRot = R(0, 360), uScale = R(0.5f, 1.1f);
                            if (!OnBossStage(stages, new Vector2(ox, oz), 1.5f)) Place(up, under, G(ox, oz, -0.2f), uRot, uScale);
                        }
                    }
                }
            // along the corridor edges: bushes, rocks, frost grass (gives the path a soft border)
            for (int i = 0; i < corridor.Count; i += 2)
            {
                if (!corridorClosed && i + 1 >= corridor.Count) break;
                Vector2 a = corridor[i], b = corridor[(i + 1) % corridor.Count];
                if ((b - a).sqrMagnitude < 0.25f) continue; // vertical track sections project to ~zero length
                Vector2 d = (b - a).normalized; Vector2 side = new Vector2(-d.y, d.x);
                foreach (float sgn in new[] { -1f, 1f })
                {
                    if (R(0, 1) > 0.45f) continue;
                    Vector2 p = a + side * sgn * R(8.5f, 11f);
                    if (NearCorridor(p, 8f)) continue; // would land on another part of the track
                    if (LakeSDF(p.x, p.y) < 2f || Vector2.Distance(p, PlazaC) < 26f || Vector2.Distance(p, CourtC) < 27f) continue;
                    if (InHeroView(p) && R(0, 1) < 0.7f) continue;
                    string pf = R(0, 1) < 0.4f ? "FrostGrass" : R(0, 1) < 0.6f ? "Bush_A" : "Rock_B";
                    float bRot = R(0, 360), bScale = R(0.6f, 1.1f);
                    if (!OnBossStage(stages, p, 1.5f)) Place(pf, under, G(p.x, p.y, -0.15f), bRot, bScale);
                }
            }
            Log("  forest trees: " + count);
        }

        static void BuildBackground(Transform parent)
        {
            var far = Group("FarForest_LowDetail", parent);
            int count = 0;
            for (float gz = -260f; gz < 290f; gz += 9f)
                for (float gx = -275f; gx < 275f; gx += 9f)
                {
                    float x = gx + R(-3.5f, 3.5f), z = gz + R(-3.5f, 3.5f);
                    float r = Vector2.Distance(new Vector2(x, z), WorldC);
                    if (r < RimStart + 5f || r > RimEnd + 6f) continue;
                    if (Vector2.Distance(new Vector2(x, z), CastleC) < 82f) continue;
                    if (Vector2.Distance(new Vector2(x, z), PlazaC) < 40f || NearCam(new Vector2(x, z), 16f)) continue;
                    float dens = 0.5f + 0.5f * WNoise.Fbm2(x * 0.02f, z * 0.02f, 2, 91);
                    if (R(0, 1) > Smooth01(0.3f, 0.55f, dens)) continue;
                    string farPf = R(0, 1) < 0.18f ? "Pine_FarFrost" : "Pine_Far";
                    float farRot = R(0, 360), farScale = R(0.9f, 1.7f);
                    if (ForestThinned(x, z, dens)) continue;
                    Place(farPf, far, G(x, z, -0.3f), farRot, farScale);
                    count++;
                }
            Log("  far trees: " + count);
            var mts = Group("Mountains", parent);
            var rnd = new System.Random(5);
            // main ring (tall, behind the castle tallest) + lower foothills in front for layered silhouettes
            for (int ring = 0; ring < 2; ring++)
            {
                int mCount = ring == 0 ? 18 : 16;
                for (int i = 0; i < mCount; i++)
                {
                    float a = (i + (ring == 0 ? 0f : 0.5f)) * Mathf.PI * 2f / mCount + (float)rnd.NextDouble() * 0.18f;
                    bool behindCastle = Mathf.Sin(a) > 0.55f;
                    float dist, h, br;
                    if (ring == 0)
                    {
                        dist = 380f + (float)rnd.NextDouble() * 90f + (behindCastle ? 40f : 0f);
                        h = 110f + (float)rnd.NextDouble() * 80f + (behindCastle ? 70f : 0f);
                        br = 120f + (float)rnd.NextDouble() * 70f;
                    }
                    else
                    {
                        dist = 320f + (float)rnd.NextDouble() * 40f;
                        h = 55f + (float)rnd.NextDouble() * 40f;
                        br = 90f + (float)rnd.NextDouble() * 40f;
                    }
                    var pos = new Vector3(WorldC.x + Mathf.Cos(a) * dist, -6f, WorldC.y + 30f + Mathf.Sin(a) * dist);
                    string pf = ring == 0 ? "Mountain_" + (char)('A' + (i % 2) * 2) : "Mountain_" + (char)('B' + (i % 2) * 2);
                    var m = Place(pf, mts, pos, (float)rnd.NextDouble() * 360f);
                    m.transform.localScale = new Vector3(br, h, br * (0.8f + 0.4f * (float)rnd.NextDouble()));
                    m.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        // ------------------------------------------------------------------ lighting & atmosphere
        static void BuildLighting()
        {
            var root = new GameObject("_Lighting").transform;
            // warm key light, low and raking from camera-left in the hero shot (same side as the moon)
            var sunGo = new GameObject("Sun_WarmKey");
            sunGo.transform.SetParent(root, false);
            bool pastel = PastelLook;
            sunGo.transform.rotation = pastel ? Quaternion.Euler(PastelSunEuler) : Quaternion.Euler(18f, 70f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            // Cinematic grade (Pastel only): the key carries the picture. Stronger and warmer sun, ambient cut to roughly
            // half and pulled toward blue, so lit : shade goes from about 1.2 : 1 to about 1.8 : 1 on the white forest and
            // from 1.3 : 1 to 1.55 : 1 on the snow, while sunlit snow keeps its lavender value.
            bool cine = Cinematic;
            sun.color = cine ? new Color(1.00f, 0.84f, 0.74f) : pastel ? new Color(1.00f, 0.86f, 0.82f) : new Color(1.00f, 0.82f, 0.76f); // rose-gold, keeps the pinks pink
            sun.intensity = cine ? 1.85f : pastel ? 1.35f : 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = cine ? 0.8f : pastel ? 0.6f : 0.85f; // pastel: soft light lavender shadows
            RenderSettings.sun = sun;

            RenderSettings.skybox = Mat("M_Sky");
            // cool periwinkle fill so shadows read blue-lavender against the warm sun (lit:shadow about 2.3:1)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            bool dream = Y2KLook;
            RenderSettings.ambientSkyColor = pastel ? new Color(0.78f, 0.78f, 0.95f) : dream ? new Color(0.62f, 0.54f, 0.84f) : new Color(0.52f, 0.54f, 0.80f);
            RenderSettings.ambientEquatorColor = pastel ? new Color(0.94f, 0.85f, 0.91f) : dream ? new Color(0.80f, 0.58f, 0.80f) : new Color(0.62f, 0.55f, 0.74f);
            RenderSettings.ambientGroundColor = pastel ? new Color(0.86f, 0.80f, 0.92f) : dream ? new Color(0.48f, 0.72f, 0.68f) : new Color(0.56f, 0.52f, 0.70f); // dream: mint bounce
            if (cine)
            {
                RenderSettings.ambientSkyColor = new Color(0.60f, 0.63f, 0.93f);       // cool sky fill
                RenderSettings.ambientEquatorColor = new Color(0.70f, 0.63f, 0.85f);
                RenderSettings.ambientGroundColor = new Color(0.58f, 0.52f, 0.74f);    // dim lavender bounce off the snow
            }
            // exponential fog tinted from the sky band so distant hills melt into the horizon glow
            var skyM = Mat("M_Sky");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            // cinematic: more aerial haze so the forest, the castle hill and the mountains separate into layers
            // (transmission at the castle from the hero camera, about 250 m: 0.88 -> 0.82; mountains at 400 m: 0.73 -> 0.60)
            RenderSettings.fogDensity = cine ? 0.0018f : pastel ? 0.0014f : dream ? 0.0015f : 0.0019f;
            // dream: pearl fog, decoupled from the magenta sky so silhouettes separate from the horizon
            RenderSettings.fogColor = cine ? new Color(0.91f, 0.81f, 0.92f) : pastel ? new Color(0.95f, 0.84f, 0.90f) : dream ? new Color(0.93f, 0.89f, 0.97f)
                : skyM.HasProperty("_HorizonColor") ? Color.Lerp(skyM.GetColor("_HorizonColor"), skyM.GetColor("_MidColor"), 0.5f)
                : new Color(0.78f, 0.67f, 0.84f);

            // a few warm point lights where people look (kept small for student PCs: range 10, no shadows)
            var pts = new List<Vector3>
            {
                new Vector3(PlazaC.x - 10f, PlazaY + 2.6f, PlazaC.y + 14f), new Vector3(PlazaC.x + 10f, PlazaY + 2.6f, PlazaC.y + 14f),
                G(-13f, -37f, 2.9f), G(21f, -36f, 2.9f),                                     // bridge-end lamp posts
                new Vector3(CourtC.x, CourtY + 4.5f, CourtC.y),
                new Vector3(CastleC.x, CastleY + 9f * CastleScale + 4.5f, CastleC.y - 9f * CastleScale), // inside the open castle gate
                G(StatueC.x + 1.5f, StatueC.y - 1.5f, 4.5f),
                new Vector3(HouseC.x, PlazaY + 0.55f + 4f, HouseC.y + 10.5f),                // palace house door
            };
            if (coaster != null)
            {
                CoasterSection last = null;
                foreach (var sct in coaster.sections) if (sct.kind == "station") last = sct;
                if (last != null && last != coaster.sections[0])
                {
                    int im = Idx(coaster, last.first);
                    pts.Add(coaster.P[im] + Vector3.up * 3f);                                // castle end station (platform start)
                }
            }
            int pointLights = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                // story levels: the bridge-end lamps, the courtyard and the statue lamp make way for the mine (3) and the forest drop-off (1)
                if (LevelsOn && (i == 2 || i == 3 || i == 4 || i == 6)) continue;
                pointLights++;
                var go = new GameObject("WarmLight_" + i);
                go.transform.SetParent(root, false);
                go.transform.position = pts[i];
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.78f, 0.55f);
                l.range = 10f;                      // CLAUDE.md: point lights <= 10 m
                l.intensity = i == 5 ? 6f : 4f;
                l.shadows = LightShadows.None;
            }
            // one soft lamp per storey inside the palace house, at mid-height (a warm pool on floor and furniture)
            float[] floorTops = HouseFloorY, ceils = HouseCeilY;
            var lampXZ = new[] { new Vector2(1.6f, 0.4f), new Vector2(2.2f, 0.8f) };   // kitchen (between island and coaster), bedroom
            for (int f = 0; f < floorTops.Length; f++)
            {
                var go = new GameObject("WarmLight_HouseFloor" + (f + 1));
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(HouseC.x + lampXZ[f].x, PlazaY + 0.55f + (floorTops[f] + ceils[f]) * 0.5f, HouseC.y + lampXZ[f].y);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.84f, 0.70f);
                l.range = 8.5f;
                l.intensity = cine ? 3.2f : 2.6f;   // cinematic rooms take less sun (_SunAmount), the lamp carries more
                l.shadows = LightShadows.None;
            }
            int extraLights = 0;
            if (cine && HighQuality)
            {
                // second lamp per storey on the west side of the villa: with the sun cut down the far half of each room
                // would fall flat; cooler and weaker than the main lamp, so the rooms keep a warm side and a soft side
                for (int f = 0; f < floorTops.Length; f++)
                {
                    ScenePointLight(root, "FillLight_HouseFloor" + (f + 1),
                        new Vector3(HouseC.x - 4.2f, PlazaY + 0.55f + (floorTops[f] + ceils[f]) * 0.5f, HouseC.y + 0.5f),
                        new Color(1.0f, 0.88f, 0.86f), 2.0f, 8.5f, 0f);
                    extraLights++;
                }
            }
            // the castle's birthday hall: one warm lamp in front of the cake (the 12th and last point light of the budget)
            if (PartyHallOn)
            {
                var go = new GameObject("WarmLight_PartyHall");
                go.transform.SetParent(root, false);
                go.transform.position = PartyOrigin + new Vector3(0f, 6.9f, -2.0f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.80f, 0.60f);
                l.range = 10f;
                l.intensity = 3.4f;   // warm pool round the cake without bleaching the icing
                l.shadows = LightShadows.None;
                if (cine && HighQuality)
                {
                    // the finale is lit by its own fires (hall frame, metres): the four-colour candle flame from just in front
                    // of it, the dinner hearth on the north-west wall in ember coral and the crystal campfire on the north-east
                    // side in ice cyan - warm on the left, cool on the right, the cake in the middle
                    ScenePointLight(root, "FireLight_PartyCandle", PartyOrigin + CakeC + new Vector3(0f, 6.55f + FlameH * 0.5f, -1.3f),
                        new Color(1.0f, 0.84f, 0.62f), 5f, 12f, 0.10f);
                    ScenePointLight(root, "FireLight_PartyHearth", PartyOrigin + new Vector3(-3.7f, HF + 1.1f, 3.7f),
                        new Color(1.0f, 0.62f, 0.42f), 2.2f, 7f, 0.20f);
                    ScenePointLight(root, "FireLight_PartyCrystal", PartyOrigin + new Vector3(3.5f, HF + 1.5f, 2.9f),
                        new Color(0.55f, 0.93f, 1.0f), 2.0f, 7f, 0.10f);
                    extraLights += 3;
                }
                int total = pointLights + floorTops.Length + 1 + extraLights + levelLights.Count;
                Log("  " + (total - extraLights > 12 ? "WARN " : "") + "party hall: lamp at " + go.transform.position.ToString("F1") + ", point lights " + total +
                    (extraLights > 0 ? " (" + extraLights + " cinematic High-quality extras)" : "") + (levelLights.Count > 0 ? " (" + levelLights.Count + " of them in the story levels)" : "") + " (+ one per boss in High quality)");
            }
            else Log("  party hall: skipped (" + (UseExternalCastle ? "external castle" : "not the Pastel look") + ")");

            // post processing
            var volGo = new GameObject("Global_Volume_Pastel");
            volGo.transform.SetParent(root, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            string ppath = Gen + "/Settings/VP_WinterFairyTale.asset";
            AssetDatabase.CreateAsset(profile, ppath);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.8f);    // windows, lamps and stars bloom; sunlit snow does not
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.72f);
            bloom.clamp.Override(8f);
            bloom.tint.Override(new Color(1.0f, 0.88f, 0.80f));
            bloom.highQualityFiltering.Override(false);
            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0f);
            ca.contrast.Override(12f);
            ca.saturation.Override(0f);
            ca.colorFilter.Override(Color.white);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(dream ? new Vector4(0.97f, 1f, 1f, 0f) : new Vector4(0.98f, 0.97f, 1.04f, 0f)); // cool shadows
            smh.highlights.Override(new Vector4(1.03f, 0.99f, 0.99f, 0f));   // warm highlights
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.28f);
            vig.smoothness.Override(0.5f);
            vig.rounded.Override(false);
            vig.color.Override(new Color(0.55f, 0.47f, 0.70f));
            foreach (var comp in profile.components) AssetDatabase.AddObjectToAsset(comp, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            if (pastel)
            {
                // pastel dream: clean, soft and glowy - no grain or fringes, gentle contrast, wide pink bloom
                bloom.threshold.Override(1.8f); bloom.intensity.Override(0.7f); bloom.scatter.Override(0.7f);
                bloom.tint.Override(new Color(1f, 0.86f, 0.88f));
                ca.contrast.Override(21f); ca.saturation.Override(7f); ca.postExposure.Override(0f);
                smh.shadows.Override(new Vector4(0.98f, 0.97f, 1.03f, 0f)); smh.highlights.Override(new Vector4(1.04f, 0.99f, 0.97f, 0f));
                vig.intensity.Override(0.17f); vig.color.Override(new Color(0.70f, 0.62f, 0.82f));
            }
            if (cine)
            {
                // bloom belongs to light sources (windows, lamps, flames, stars: all far above 2 in linear HDR), not to sunlit
                // snow and white trees, which now peak just under 2 in their red channel; a wider, slightly stronger glow sells them as lights
                bloom.threshold.Override(2.0f); bloom.intensity.Override(0.8f); bloom.scatter.Override(0.75f);
                ca.contrast.Override(20f); ca.saturation.Override(10f);
                smh.shadows.Override(new Vector4(0.96f, 0.96f, 1.06f, 0f)); smh.highlights.Override(new Vector4(1.06f, 1.00f, 0.95f, 0f)); // warm key, cool shade
                vig.intensity.Override(0.24f);
            }
            // the look-specific overrides above are set after the profile was saved: without marking the components dirty
            // they only lived in memory (previews showed them, the saved profile kept the storybook base values)
            foreach (var comp in profile.components) EditorUtility.SetDirty(comp);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            vol.sharedProfile = profile;
            if (dream) BuildDreamVolume(root);
            if (cine) BuildRideLight(root, sun);

            ConfigureRenderPipeline();
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>Cinematic grade: the light follows the ride (RideLightDirector, play mode only). The scene as built - and
        /// every preview picture - shows the "day" key; the keys before and after it only shift the same light:
        ///   0.00  morning at the villa: higher, paler sun, cooler and mistier (the elephant wakes up alone)
        ///   0.40  day: exactly the values BuildLighting set
        ///   0.78  golden: lower, warmer sun, pink haze (the climb toward the castle)
        ///   1.00  castle: the warmest and lowest light of the ride, just before the birthday hall</summary>
        static void BuildRideLight(Transform root, Light sun)
        {
            var coasterGo = GameObject.Find("Zone7_RollerCoaster");
            var director = coasterGo != null ? coasterGo.GetComponentInChildren<BossDirector>() : null;
            var track = coasterGo != null ? coasterGo.GetComponentInChildren<CoasterTrack>() : null;
            if (director == null || track == null) { Log("  ride light: skipped (no coaster)"); return; }
            var rl = root.gameObject.AddComponent<RideLightDirector>();
            rl.sun = sun; rl.director = director; rl.track = track;
            var day = new RideLightDirector.Key
            {
                t = 0.40f, sunColor = sun.color, sunIntensity = sun.intensity, sunPitch = PastelSunEuler.x,
                fogColor = RenderSettings.fogColor, fogDensity = RenderSettings.fogDensity,
                ambientSky = RenderSettings.ambientSkyColor, ambientEquator = RenderSettings.ambientEquatorColor, ambientGround = RenderSettings.ambientGroundColor,
            };
            rl.keys.Add(new RideLightDirector.Key
            {
                t = 0f, sunColor = new Color(1.00f, 0.88f, 0.84f), sunIntensity = day.sunIntensity * 0.89f, sunPitch = day.sunPitch + 6f,
                fogColor = new Color(0.86f, 0.82f, 0.95f), fogDensity = day.fogDensity * 1.1f,
                ambientSky = new Color(0.58f, 0.64f, 0.96f), ambientEquator = new Color(0.66f, 0.64f, 0.90f), ambientGround = new Color(0.55f, 0.53f, 0.78f),
            });
            rl.keys.Add(day);
            rl.keys.Add(new RideLightDirector.Key
            {
                t = 0.78f, sunColor = new Color(1.00f, 0.79f, 0.64f), sunIntensity = day.sunIntensity * 1.05f, sunPitch = day.sunPitch - 5f,
                fogColor = new Color(0.95f, 0.80f, 0.86f), fogDensity = day.fogDensity * 1.1f,
                ambientSky = new Color(0.60f, 0.60f, 0.90f), ambientEquator = new Color(0.74f, 0.62f, 0.80f), ambientGround = new Color(0.60f, 0.51f, 0.70f),
            });
            rl.keys.Add(new RideLightDirector.Key
            {
                t = 1f, sunColor = new Color(1.00f, 0.76f, 0.60f), sunIntensity = day.sunIntensity * 1.08f, sunPitch = day.sunPitch - 7f,
                fogColor = new Color(0.97f, 0.80f, 0.84f), fogDensity = day.fogDensity * 1.15f,
                ambientSky = new Color(0.60f, 0.58f, 0.88f), ambientEquator = new Color(0.76f, 0.62f, 0.78f), ambientGround = new Color(0.62f, 0.51f, 0.68f),
            });
            Log("  ride light: " + rl.keys.Count + " keys (morning / day / golden / castle), daylight dims " + Mathf.RoundToInt(rl.bossDim * 100f) + " % in front of an unbeaten boss");
        }

        /// <summary>One unshadowed point light in the scene; flicker &gt; 0 adds FireFlicker (firelight).</summary>
        static Light ScenePointLight(Transform root, string name, Vector3 pos, Color color, float intensity, float range, float flicker)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            if (flicker > 0f)
            {
                var fl = go.AddComponent<FireFlicker>();
                fl.target = l; fl.amount = flicker; fl.speed = 5f;
            }
            return l;
        }

        /// <summary>
        /// Dreamcore / Y2K ("millennium") filter as a separate overlay volume on top of the storybook grade:
        /// film grain, light chromatic aberration, softer wider pink bloom, faded (lifted) blacks, mint shadows /
        /// pink highlights. Disable "Global_Volume_DreamY2K" to get the plain storybook look back.
        /// </summary>
        static void BuildDreamVolume(Transform root)
        {
            var go = new GameObject("Global_Volume_DreamY2K");
            go.transform.SetParent(root, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.weight = 1f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, Gen + "/Settings/VP_DreamY2K.asset");
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin2);
            grain.intensity.Override(0.14f);
            grain.response.Override(0.85f);
            var chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.05f);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.6f);   // only HDR chrome highlights, stars, glints and windows bloom
            bloom.intensity.Override(0.75f);
            bloom.scatter.Override(0.65f);
            bloom.clamp.Override(6f);
            bloom.tint.Override(new Color(1f, 0.86f, 0.96f));
            bloom.highQualityFiltering.Override(false);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(0f);
            wb.tint.Override(6f);                                            // a touch of magenta
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.42f, 0.92f, 0.80f));          // mint shadows
            split.highlights.Override(new Color(1.0f, 0.72f, 0.90f));        // pink highlights
            split.balance.Override(-20f);
            var lgg = profile.Add<LiftGammaGain>(true);
            lgg.lift.Override(new Vector4(1f, 1f, 1f, 0f));                  // fog and mist already lift the blacks
            lgg.gain.Override(new Vector4(1.02f, 0.99f, 1.02f, 0.04f));      // highlights reach pearl white
            var ca = profile.Add<ColorAdjustments>(true);
            ca.contrast.Override(18f);   // this volume overrides the base contrast, so it carries the full value
            ca.saturation.Override(22f);
            ca.postExposure.Override(0f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(new Color(0.55f, 0.22f, 0.52f));               // magenta edges
            foreach (var comp in profile.components) AssetDatabase.AddObjectToAsset(comp, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            vol.sharedProfile = profile;
        }

        /// <summary>
        /// URP asset + renderer settings (applied every build so they live in code):
        /// shadows reach the castle (290 m, 2 cascades, 2048), unused features are switched off to pay for it,
        /// SSAO runs after opaques, depth-only and downsampled (cheap contact shadows).
        /// </summary>
        static void ConfigureRenderPipeline()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) { Log("  WARN no URP asset active"); return; }
            bool hq = HighQuality;
            urp.shadowDistance = 290f;
            urp.shadowCascadeCount = hq ? 4 : 2;
            urp.cascade2Split = 0.15f;
            urp.mainLightShadowmapResolution = hq ? 4096 : 2048;
            urp.shadowDepthBias = 0.8f;
            urp.shadowNormalBias = 0.8f;
            urp.supportsCameraOpaqueTexture = false;
            urp.supportsCameraDepthTexture = false;
            urp.msaaSampleCount = hq ? 4 : 1;
            var so = new SerializedObject(urp);
            so.Update();
            SetProp(so, "m_SoftShadowQuality", hq ? 3 : 2); // high : medium
            SetProp(so, "m_SupportsLightLayers", 0);
            SetProp(so, "m_AdditionalLightShadowsSupported", 0);
            if (hq)
            {
                // four cascades ending at about 10 / 32 / 100 / 290 m: each covers a 2048 tile of the 4096 atlas, so the
                // shadows right around the train are about ten times sharper than with two cascades at 2048
                var c4 = so.FindProperty("m_Cascade4Split");
                if (c4 != null && c4.propertyType == SerializedPropertyType.Vector3) c4.vector3Value = new Vector3(0.035f, 0.11f, 0.34f);
                else Log("  WARN property not found: m_Cascade4Split");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);

            string ssao = "not found";
            var list = so.FindProperty("m_RendererDataList");
            var idx = so.FindProperty("m_DefaultRendererIndex");
            if (list != null && list.arraySize > 0)
            {
                var data = list.GetArrayElementAtIndex(idx != null ? Mathf.Clamp(idx.intValue, 0, list.arraySize - 1) : 0).objectReferenceValue as ScriptableRendererData;
                if (data != null)
                    foreach (var feature in data.rendererFeatures)
                    {
                        if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                        var fso = new SerializedObject(feature);
                        fso.Update();
                        SetProp(fso, "m_Settings.AOMethod", 1);       // interleaved gradient
                        SetProp(fso, "m_Settings.AfterOpaque", 1);
                        SetProp(fso, "m_Settings.Source", 0);         // depth
                        SetProp(fso, "m_Settings.NormalSamples", hq ? 2 : 1);   // normals rebuilt from depth: high : medium
                        SetProp(fso, "m_Settings.Downsample", hq ? 0 : 1);      // full resolution : half
                        SetProp(fso, "m_Settings.BlurQuality", hq ? 0 : 1);     // high : medium
                        SetProp(fso, "m_Settings.Samples", hq ? 0 : 1);         // high : medium
                        SetProp(fso, "m_Settings.Radius", Cinematic ? 1.4f : 1.0f);
                        SetProp(fso, "m_Settings.Intensity", Cinematic ? 0.7f : 0.4f);   // cinematic: contact shadows under trees, cars and props
                        SetProp(fso, "m_Settings.Falloff", 100f);
                        fso.ApplyModifiedPropertiesWithoutUndo();
                        feature.SetActive(true);
                        EditorUtility.SetDirty(feature);
                        EditorUtility.SetDirty(data);
                        ssao = "after-opaque, depth, " + (hq ? "full-res" : "half-res") + (Cinematic ? ", radius 1.4, intensity 0.7" : ", radius 1.0, intensity 0.4");
                    }
            }
            AssetDatabase.SaveAssets();
            Log("  URP '" + urp.name + "' (quality " + Quality + "): shadows 290 m, " + (hq ? "4 cascades, 4096, soft high, MSAA 4x" : "2 cascades (split 0.15), 2048, soft medium, no MSAA") + "; opaque/depth textures off; SSAO " + ssao);
        }

        static void SetProp(SerializedObject so, string path, float value)
        {
            var p = so.FindProperty(path);
            if (p == null) { Log("  WARN property not found: " + path); return; }
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean: p.boolValue = value != 0f; break;
                case SerializedPropertyType.Enum: p.enumValueIndex = (int)value; break;
                case SerializedPropertyType.Integer: p.intValue = (int)value; break;
                case SerializedPropertyType.Float: p.floatValue = value; break;
                default: Log("  WARN unsupported property type for " + path + ": " + p.propertyType); break;
            }
        }

        static ParticleSystem MakePS(string name, Transform parent, Vector3 pos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static ParticleSystem Snow(Transform parent, string name, Vector3 center, float size, float rate)
        {
            var ps = MakePS(name, parent, center + Vector3.up * 24f, Mat("M_FX_Snow"));
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(13f, 17f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.17f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.95f), new Color(1f, 0.9f, 0.96f, 0.75f));
            main.maxParticles = 2200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(size, 1f, size);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.45f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.9f, -1.2f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var nz = ps.noise; nz.enabled = true; nz.strength = 0.35f; nz.frequency = 0.25f;
            return ps;
        }

        static void BuildAtmosphere()
        {
            var root = new GameObject("_Atmosphere_FX").transform;
            // one snow emitter that follows the camera (parented to the main camera in BuildCameras; the preview
            // capture moves it in front of each camera) instead of four fixed patches - ~70% fewer particles
            var snow = Snow(root, "Snow_FollowCamera", heroCamPos + Vector3.down * 10f, 40f, 110f);
            var snowMain = snow.main; snowMain.maxParticles = 1800;
            var snowNoise = snow.noise; snowNoise.quality = ParticleSystemNoiseQuality.Low;
            var snowShape = snow.shape; snowShape.scale = new Vector3(44f, 1f, 36f); // nearest flakes ~8 m from the lens
            snow.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.01f;
            snowMain.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;

            // starry sparkles over the lake surface
            var sp = MakePS("Sparkles_Lake", root, new Vector3(LakeC.x - 4f, 0.35f, LakeC.y - 6f), Mat("M_FX_Sparkle"));
            var m = sp.main;
            m.loop = true; m.prewarm = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.75f), new Color(0.85f, 0.95f, 1f));
            m.maxParticles = 160;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = sp.emission; e.rateOverTime = 45f;
            var s = sp.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(80f, 0.4f, 56f);
            var sol = sp.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));

            // low mist drifting over the lake and forest floor
            var mist = MakePS("Mist_Low", root, new Vector3(0f, 1.8f, -10f), Mat("M_FX_Mist"));
            var mm = mist.main;
            mm.loop = true; mm.prewarm = true;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(30f, 42f);
            mm.startSpeed = 0f;
            mm.startSize = new ParticleSystem.MinMaxCurve(10f, 20f);
            mm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 1f, 0.55f), new Color(0.9f, 0.88f, 1f, 0.4f));
            mm.maxParticles = Y2KLook ? 10 : 18;
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            var me = mist.emission; me.rateOverTime = 1.2f;
            var ms = mist.shape; ms.shapeType = ParticleSystemShapeType.Box; ms.scale = new Vector3(170f, 2f, 150f);
            var mv = mist.velocityOverLifetime; mv.enabled = true; mv.space = ParticleSystemSimulationSpace.World;
            mv.x = new ParticleSystem.MinMaxCurve(0.2f, 0.5f); mv.y = new ParticleSystem.MinMaxCurve(0f, 0f); mv.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var mcol = mist.colorOverLifetime; mcol.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            mcol.color = new ParticleSystem.MinMaxGradient(grad);
            mist.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.6f;
            // a thin pink mist band at the foot of the castle hill: separates the castle from the snow field
            var band = MakePS("Mist_CastleBand", root, new Vector3(CastleC.x, CastleY - 6f, 130f), Mat("M_FX_Mist"));
            var bm = band.main;
            bm.loop = true; bm.prewarm = true;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(40f, 55f);
            bm.startSpeed = 0f;
            bm.startSize = new ParticleSystem.MinMaxCurve(14f, 20f);
            bm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            bm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.95f, 0.6f));
            bm.maxParticles = 10;
            bm.simulationSpace = ParticleSystemSimulationSpace.World;
            var be = band.emission; be.rateOverTime = 0.3f;
            var bs = band.shape; bs.shapeType = ParticleSystemShapeType.Box; bs.scale = new Vector3(220f, 4f, 40f);
            var bcol = band.colorOverLifetime; bcol.enabled = true; bcol.color = new ParticleSystem.MinMaxGradient(grad);
            band.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.6f;

            // big painted sparkle stars in the sky (static cards, no fog)
            var stars = Group("SkyStars_Painted", root);
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var rnd = new System.Random(9);
            Vector3 look = (heroCamTarget - heroCamPos).normalized;
            for (int i = 0; i < 14; i++)
            {
                float yaw = Mathf.Atan2(look.x, look.z) + ((float)rnd.NextDouble() - 0.5f) * 2.4f;
                float pitch = (14f + (float)rnd.NextDouble() * 36f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                var go = new GameObject("Star_" + i);
                go.transform.SetParent(stars, false);
                go.transform.position = heroCamPos + dir * 650f;
                go.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, (float)rnd.NextDouble() * 20f - 10f);
                float sz = 7f + (float)rnd.NextDouble() * (i < 3 ? 16f : 7f);
                go.transform.localScale = Vector3.one * sz;
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mat("M_FX_SkyStar");
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            // soft halos around the castle star and plaza arch star
            Halo(root, new Vector3(CastleC.x, CastleY + (9f + 48f + 3.6f) * CastleScale, CastleC.y + 2f * CastleScale), 18f);
            Halo(root, new Vector3(PlazaC.x, PlazaY + 0.55f + 5.9f + 7.75f + 1.5f, PlazaC.y + 21.5f), 6f);
            // big faint warm glow behind the castle (focal point)
            BillboardPoints(root, "Glow_Castle", new List<Vector3> { new Vector3(CastleC.x, CastleY + 25f, CastleC.y + 40f * CastleScale) }, 110f, "M_FX_CastleGlow", 0.7f);
            BuildLampGlows(root);
            if (Cinematic && HighQuality) BuildSunShafts(root);
        }

        // ------------------------------------------------------------------ dreamcore / Y2K decorations
        /// <summary>
        /// Dreamcore / Y2K ("millennium") touches: drifting soap bubbles, twinkling four-point glints and floating
        /// iridescent pearls. Everything lives under "_Dream_Y2K_FX" so it can be switched off in one click.
        /// </summary>
        static void BuildDreamFX()
        {
            var root = new GameObject("_Dream_Y2K_FX").transform;
            float castleTop = CastleY + 9f * CastleScale;
            // a few big bubbles in front of the landmarks rather than dust everywhere
            Bubbles(root, "Bubbles_Castle", new Vector3(CastleC.x, castleTop + 6f, CastleC.y - 45f), new Vector3(80f, 16f, 24f), 1.2f, 22, 1.2f, 4.5f);
            Bubbles(root, "Bubbles_Lake", new Vector3(LakeC.x, 8f, LakeC.y - 6f), new Vector3(80f, 6f, 52f), 1.2f, 24, 0.8f, 3.0f);
            Bubbles(root, "Bubbles_House", new Vector3(HouseC.x, PlazaY + 9f, HouseC.y), new Vector3(50f, 12f, 50f), 2f, 14, 0.8f, 2.6f);
            var sb = Bubbles(root, "Bubbles_Statue", G(StatueC.x, StatueC.y, 4.5f), Vector3.one, 0.8f, 5, 0.4f, 1.0f);
            var sbs = sb.shape; sbs.shapeType = ParticleSystemShapeType.Donut; sbs.radius = 6f; sbs.donutRadius = 1.5f;
            sbs.rotation = new Vector3(90f, 0f, 0f); sbs.scale = Vector3.one;
            // sparse bubbles that travel with the main camera (parented in BuildCameras like the snow)
            Bubbles(root, "Bubbles_FollowCamera", heroCamPos + Vector3.forward * 12f, new Vector3(30f, 10f, 30f), 0.8f, 10, 0.5f, 2.0f);
            Glints(root, "Glints_Castle", new Vector3(CastleC.x, castleTop + 18f, CastleC.y - 14f), new Vector3(70f, 40f, 30f), PastelLook ? 10f : 6f, 2.5f, 5.4f);
            Glints(root, "Glints_House", new Vector3(HouseC.x, PlazaY + 12f, HouseC.y), new Vector3(42f, 24f, 42f), 6f, 1.4f, 3.2f);
            Glints(root, "Glints_Statue", G(StatueC.x, StatueC.y, 5f), new Vector3(10f, 8f, 10f), 3f, 1.1f, 2.5f);
            Glints(root, "Glints_Lake", new Vector3(LakeC.x, 3f, LakeC.y - 8f), new Vector3(90f, 4f, 60f), 2f, 1.1f, 2.5f);
            if (PastelLook)
            {
                // fairy sparkles drifting between the snow-white trees
                Glints(root, "Glints_Forest_West", G(-55f, -45f, 5f), new Vector3(50f, 9f, 70f), 6f, 1.0f, 2.2f);
                Glints(root, "Glints_Forest_East", G(70f, -60f, 5f), new Vector3(50f, 9f, 50f), 4f, 1.0f, 2.2f);
            }

            // a few large chrome pearls, each crowned by a four-point star flare; pearls never touch buildings
            var blockers = new List<Bounds>();
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                var t = mr.transform;
                while (t != null && t.name != "FairyCastle" && t.name != "ImportedCastle" && t.name != "PalaceHouse" && t.name != "GardenStatue") t = t.parent;
                if (t != null) blockers.Add(mr.bounds);
            }
            var mb = new MeshBuilder(3); // pearl (iridescent / frosted), gold, clear glass
            bool pastelBalls = PastelLook;
            var rnd = new System.Random(2000);
            Func<float, float, float> rr = (lo, hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            var flareSmall = new List<Vector3>(); var flareBig = new List<Vector3>();
            int count = 0;
            Action<Vector3, float, float, float, float, int, float, float, bool> ring = (c, r0, r1, h0, h1, n, s0, s1, beads) =>
            {
                for (int i = 0; i < n; i++)
                {
                    bool gold = beads && i % 4 == 3;
                    float size = gold ? rr(0.15f, 0.35f) : rr(s0, s1);
                    Vector3 p = Vector3.zero; bool ok = false;
                    for (int tries = 0; tries < 8 && !ok; tries++)
                    {
                        float ang = rr(0f, Mathf.PI * 2f);
                        p = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rr(r0, r1) + Vector3.up * rr(h0, h1);
                        ok = true;
                        foreach (var bd in blockers) if (bd.SqrDistance(p) < (size + 0.5f) * (size + 0.5f)) { ok = false; break; }
                        if (ok)
                        {
                            // keep pearls off the castle silhouette as seen from the hero camera
                            Vector2 hc = new Vector2(heroCamPos.x, heroCamPos.z);
                            Vector2 toP = new Vector2(p.x, p.z) - hc, toC = CastleC - hc;
                            float half = Mathf.Atan2(36f, toC.magnitude) * Mathf.Rad2Deg;
                            if (Vector2.Angle(toP, toC) < half && p.y < castleTop + 62f) ok = false;
                        }
                    }
                    if (!ok) continue;
                    int sub = gold ? 1 : pastelBalls && i % 2 == 0 ? 2 : 0; // pastel: half clear glass, half frosted pearl
                    mb.Sphere(sub, p, Vector3.one * size, size > 1.5f ? 3 : 2);
                    if (!gold) (size > 1.5f ? flareBig : flareSmall).Add(p + Vector3.up * size * 0.55f);
                    count++;
                }
            };
            float castleR = Mathf.Max(22f, Mathf.Max(ExternalCastleBounds.extents.x, ExternalCastleBounds.extents.z) + 5f);
            ring(new Vector3(CastleC.x, castleTop, CastleC.y), castleR, castleR + 18f, 15f, 45f, 8, 2.4f, 4.5f, false);
            ring(new Vector3(HouseC.x, PlazaY, HouseC.y), 10f, 13.5f, 8f, 20f, 5, 1.2f, 2.2f, true);
            ring(new Vector3(LakeC.x, 0f, LakeC.y), 8f, 30f, 3f, 9f, 6, 1.0f, 2.0f, true);
            // (no floating pearls around the pearl statue: it stays uncluttered in every look)
            var pearls = SceneMesh("Dream_FloatingPearls", root, mb, "M_Pearl", "M_Gold", "M_GlassBall");
            pearls.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (flareBig.Count > 0) BillboardPoints(root, "Dream_PearlFlares_Big", flareBig, 8f, "M_FX_SkyStar", 0.15f);
            if (flareSmall.Count > 0) BillboardPoints(root, "Dream_PearlFlares_Small", flareSmall, 3.5f, "M_FX_SkyStar", 0.1f);
            Log("  dream FX: 5 bubble emitters, 4 glint emitters, " + count + " floating pearls/beads, " + (flareBig.Count + flareSmall.Count) + " pearl flares");
        }

        /// <summary>Pastel Dream: a sea of soft pink clouds around the horizon and the castle hill (static billboards).</summary>
        static void BuildCloudSea()
        {
            var root = GameObject.Find("_Dream_Y2K_FX");
            Transform parent = root != null ? root.transform : new GameObject("_Dream_Y2K_FX").transform;
            var rnd = new System.Random(77);
            Func<float, float, float> rr = (lo, hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            var far = new List<Vector3>(); var near = new List<Vector3>();
            for (int i = 0; i < 46; i++)
            {
                float a = i / 46f * Mathf.PI * 2f + rr(-0.05f, 0.05f);
                float r = rr(200f, 245f);
                float fx = WorldC.x + Mathf.Cos(a) * r, fz = WorldC.y + Mathf.Sin(a) * r;
                far.Add(new Vector3(fx, H(fx, fz) + rr(13f, 30f), fz)); // above the rim hills, in front of the mountains
            }
            // a sea of clouds wrapped around the castle hill so the castle seems to float (like the reference);
            // the front sector where the coaster's end station and track arrive stays clear
            for (int i = 0; i < 70; i++)
            {
                float a = rr(0f, Mathf.PI * 2f);
                float r = rr(54f, 100f);
                float cx = CastleC.x + Mathf.Cos(a) * r, cz = CastleC.y + Mathf.Sin(a) * r * 0.85f;
                var p = new Vector3(cx, H(cx, cz) + rr(3f, 10f), cz); // heights are above the local ground, never buried
                if (p.z < CastleC.y - 20f && p.x > -26f && p.x < 44f) continue; // keep the stairs / end station visible
                near.Add(p);
            }
            CloudBank(parent, "Clouds_Horizon", far, 40f, 72f);
            CloudBank(parent, "Clouds_CastleHill", near, 28f, 56f);
            Log("  pastel cloud sea: " + far.Count + " horizon + " + near.Count + " castle-hill clouds");
            // warm bokeh orbs drifting in front of the castle
            var bok = MakePS("Bokeh_Castle", parent, new Vector3(CastleC.x, CastleY + 18f, CastleC.y - 50f), Mat("M_FX_Bokeh"));
            var bm = bok.main;
            bm.loop = true; bm.prewarm = true;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(10f, 18f);
            bm.startSpeed = 0f;
            bm.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            bm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.78f), new Color(1f, 0.78f, 0.92f));
            bm.maxParticles = 50;
            bm.simulationSpace = ParticleSystemSimulationSpace.World;
            var be = bok.emission; be.rateOverTime = 4f;
            var bs = bok.shape; bs.shapeType = ParticleSystemShapeType.Box; bs.scale = new Vector3(100f, 40f, 40f);
            var bv = bok.velocityOverLifetime; bv.enabled = true; bv.space = ParticleSystemSimulationSpace.World;
            bv.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f); bv.y = new ParticleSystem.MinMaxCurve(0.05f, 0.3f); bv.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var bc = bok.colorOverLifetime; bc.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            bc.color = new ParticleSystem.MinMaxGradient(g);
            bok.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.08f;
        }

        static void CloudBank(Transform parent, string name, List<Vector3> points, float sMin, float sMax)
        {
            BillboardPoints(parent, name, points, sMax, "M_FX_Cloud", 1.5f);
            var ps = parent.Find(name).GetComponent<ParticleSystem>();
            var m = ps.main;
            m.startSize = new ParticleSystem.MinMaxCurve(sMin, sMax);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.96f), new Color(1f, 0.92f, 0.97f));   // pink-white (a lavender tint turned them purple up close)
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sortMode = ParticleSystemSortMode.Distance;
            r.flip = new Vector3(0.5f, 0f, 0f);
        }

        static ParticleSystem Bubbles(Transform parent, string name, Vector3 centre, Vector3 box, float rate, int max, float sMin, float sMax)
        {
            var ps = MakePS(name, parent, centre, Mat("M_FX_Bubble"));
            var m = ps.main;
            m.loop = true; m.prewarm = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(18f, 28f);
            m.startSpeed = 0f;
            // mostly small bubbles with the odd big one
            m.startSize = new ParticleSystem.MinMaxCurve(sMax, new AnimationCurve(new Keyframe(0f, sMin / sMax), new Keyframe(0.8f, Mathf.Lerp(sMin / sMax, 1f, 0.3f)), new Keyframe(1f, 1f)));
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.maxParticles = max;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f); vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.5f); vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var nz = ps.noise; nz.enabled = true; nz.strength = 0.3f; nz.frequency = 0.15f; nz.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.35f;
            return ps;
        }

        static void Glints(Transform parent, string name, Vector3 centre, Vector3 box, float rate, float sMin, float sMax)
        {
            var ps = MakePS(name, parent, centre, Mat("M_FX_Sparkle"));
            var m = ps.main;
            m.loop = true; m.prewarm = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(sMin, sMax);
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.98f), new Color(0.85f, 0.95f, 1f));
            m.maxParticles = 40;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.2f;
        }

        /// <summary>Cinematic grade, High quality: faint shafts of sunlight in the haze along the ride. No volumetrics: each
        /// shaft is one long, slowly drifting particle, stretched along the sun's direction and turned toward the camera
        /// (stretched billboard), additive and very transparent. One small emitter about every 70 m of track, none near
        /// the villa or the castle keep (a shaft must not cut through a room). Delete "SunShafts" to switch them off.</summary>
        static void BuildSunShafts(Transform root)
        {
            if (coaster == null || RenderSettings.sun == null) return;
            var group = Group("SunShafts", root);
            Quaternion sunRot = RenderSettings.sun.transform.rotation;
            Vector3 fwd = sunRot * Vector3.forward;                    // the way the light travels
            int step = Mathf.Max(1, Mathf.RoundToInt(70f / coaster.sp)), made = 0;
            for (int i = step / 2; i < coaster.n; i += step)
            {
                Vector3 p = coaster.P[i];
                var xz = new Vector2(p.x, p.z);
                if (Vector2.Distance(xz, HouseC) < 30f || Vector2.Distance(xz, CastleC) < 45f) continue;
                var ps = MakePS("SunShaft_" + made, group, p + Vector3.up * 7f - fwd * 6f, Mat("M_FX_SunShaft"));
                ps.transform.rotation = sunRot;                        // the box emits along its +Z = along the light
                var main = ps.main;
                main.loop = true; main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
                main.startSpeed = 0.2f;                                // just enough to give the stretch a direction
                main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.5f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 1f), new Color(1f, 0.92f, 0.86f, 0.6f));
                main.maxParticles = 6;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
                var em = ps.emission; em.rateOverTime = 0.3f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(34f, 30f, 3f);
                var grad = new Gradient();
                grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
                var col = ps.colorOverLifetime; col.enabled = true; col.color = new ParticleSystem.MinMaxGradient(grad);
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 11f;                                   // 25 - 50 m long, 2 - 4.5 m wide
                r.velocityScale = 0f;
                r.cameraVelocityScale = 0f;
                r.maxParticleSize = 2f;
                made++;
            }
            Log("  sun shafts: " + made + " emitters, " + made * 6 + " particles");
        }

        /// <summary>Soft camera-facing halos on every lamp head and the statue, plus warm light pools on flat decks.</summary>
        static void BuildLampGlows(Transform root)
        {
            var heads = new List<Vector3>();
            var statueStar = new List<Vector3>();
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (t.name == "Lamppost") heads.Add(t.position + Vector3.up * 3.62f * t.localScale.y);
                else if (t.name == "GardenStatue")
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float a = Mathf.PI / 4f + i * Mathf.PI / 2f;
                        heads.Add(t.TransformPoint(new Vector3(Mathf.Cos(a) * 1.75f, 0.98f, Mathf.Sin(a) * 1.75f)));
                    }
                    statueStar.Add(t.TransformPoint(new Vector3(0f, 9.05f, 0f)));
                }
            }
            if (heads.Count > 0) BillboardPoints(root, "Glow_LampHalos", heads, 3.0f, "M_FX_LampHalo", 0.25f);
            if (statueStar.Count > 0) BillboardPoints(root, "Glow_StatueStar", statueStar, 6f, "M_FX_LampHalo", 0.4f);

            // warm pools of light lying on flat decks only (they would clip into sloped terrain)
            var pools = new List<Vector4>(); // xyz + size
            pools.Add(new Vector4(PlazaC.x - 10f, PlazaY + 0.58f, PlazaC.y + 14f, 7f));
            pools.Add(new Vector4(PlazaC.x + 10f, PlazaY + 0.58f, PlazaC.y + 14f, 7f));
            pools.Add(new Vector4(HouseC.x, PlazaY + 0.58f, HouseC.y + 11.5f, 7f));
            if (coaster != null)
                foreach (var sct in coaster.sections)
                {
                    if (sct.kind != "station" || sct.noPlatform) continue;   // no deck to lie on (the villa station: porch / hall floor)
                    int im = Idx(coaster, (sct.first + sct.last) / 2);
                    Vector3 pc = coaster.P[im];
                    Vector3 side = new Vector3(coaster.Rt[im].x, 0f, coaster.Rt[im].z).normalized;
                    float off = coaster.file.gauge * 0.5f + 0.45f + 1.6f;
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        Vector3 q = pc + side * sg * off;
                        pools.Add(new Vector4(q.x, pc.y - 0.45f + 0.03f, q.z, 5f));
                    }
                }
            var mesh = new Mesh { name = "FX_LightPools" };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            foreach (var p in pools)
            {
                int b = v.Count; float h = p.w * 0.5f;
                v.Add(new Vector3(p.x - h, p.y, p.z - h)); v.Add(new Vector3(p.x - h, p.y, p.z + h));
                v.Add(new Vector3(p.x + h, p.y, p.z + h)); v.Add(new Vector3(p.x + h, p.y, p.z - h));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/FX_LightPools.asset");
            var go = new GameObject("Glow_LightPools");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat("M_FX_LightPool");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>Static camera-facing glow sprites at fixed world points (one particle per point, never dies).</summary>
        static void BillboardPoints(Transform parent, string name, List<Vector3> points, float size, string mat, float maxScreen)
        {
            var mesh = new Mesh { name = name + "_Points" };
            mesh.SetVertices(points);
            // one degenerate triangle per point: the particle shape module needs a triangle mesh
            // (a point-topology mesh made every particle spawn at the origin)
            var idx = new int[points.Count * 3];
            for (int i = 0; i < points.Count; i++) { idx[i * 3] = i; idx[i * 3 + 1] = i; idx[i * 3 + 2] = i; }
            mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/" + name + "_Points.asset");
            var ps = MakePS(name, parent, Vector3.zero, Mat(mat));
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.duration = 1f;
            main.startLifetime = 3600f; // long but valid (a 1e6 s lifetime made Unity emit nothing)
            main.startSpeed = 0f;
            main.startSize = size;
            main.maxParticles = points.Count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)points.Count) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Mesh;
            sh.meshShapeType = ParticleSystemMeshShapeType.Vertex;
            sh.mesh = mesh;
            sh.meshSpawnMode = ParticleSystemShapeMultiModeValue.Loop;
            ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = maxScreen;
        }

        static void Halo(Transform parent, Vector3 pos, float size)
        {
            var go = new GameObject("Halo");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(pos - heroCamPos);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat("M_FX_Halo");
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Performance guardrail: what the scene costs, written to the build log.</summary>
        static void LogRenderCost()
        {
            long tris = 0; int casters = 0, renderers = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                var lod = mr.GetComponentInParent<LODGroup>();
                if (lod != null && !mr.name.EndsWith("_LOD0")) continue; // count only the most detailed LOD
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                renderers++;
                long t = 0;
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) t += (long)mf.sharedMesh.GetIndexCount(i) / 3;
                tris += t;
                if (mr.shadowCastingMode != ShadowCastingMode.Off) casters++;
            }
            int particles = 0; float maxSize = 0f;
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude))
            {
                particles += ps.main.maxParticles;
                maxSize = Mathf.Max(maxSize, ps.GetComponent<ParticleSystemRenderer>().maxParticleSize);
            }
            int points = 0;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (l.type == LightType.Point) points++;
            // skinned meshes (the DigiPhant riders) are not MeshRenderers: count them too, and the train's share of everything
            long skinTris = 0, trainTris = 0; int skinned = 0, skinCasters = 0, trainRenderers = 0, trainCasters = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled) continue;
                Mesh m = null;
                if (r is SkinnedMeshRenderer smr) m = smr.sharedMesh;
                else if (r is MeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) m = f.sharedMesh; }
                if (m == null) continue;
                long t = 0;
                for (int i = 0; i < m.subMeshCount; i++) t += (long)m.GetIndexCount(i) / 3;
                if (r is SkinnedMeshRenderer) { skinned++; skinTris += t; if (r.shadowCastingMode != ShadowCastingMode.Off) skinCasters++; }
                bool inTrain = false;
                for (var p = r.transform; p != null; p = p.parent) if (p.name == DigiPhantTrainName) { inTrain = true; break; }
                if (inTrain) { trainRenderers++; trainTris += t; if (r.shadowCastingMode != ShadowCastingMode.Off) trainCasters++; }
            }
            Log("  render cost: " + renderers + " mesh renderers, LOD0 triangles " + (tris / 1000) + "k, shadow casters " + casters +
                ", particle budget " + particles + " (largest screen size " + maxSize.ToString("F1") + "), point lights " + points);
            Log("  render cost (skinned): " + skinned + " skinned meshes, " + (skinTris / 1000) + "k triangles, " + skinCasters + " shadow casters; " +
                DigiPhantTrainName + " (coach + riders, mesh + skinned): " + trainRenderers + " renderers, " + (trainTris / 1000) + "k triangles, " +
                trainCasters + " shadow casters");
        }

        // ------------------------------------------------------------------ reserved space markers
        static void BuildReservedZones()
        {
            var root = new GameObject("_ReservedSpaces (Future content)").transform;
            if (coaster != null)
            {
                // track and stations are real geometry now; bosses appear at the coaster's stop stages
                int k = 0;
                foreach (var s in coaster.sections)
                {
                    if ((s.kind != "stop" && s.boss.Length == 0) || s.stageCentre == Vector3.zero) continue;
                    k++;
                    var go = new GameObject(s.label + "_Reserved");
                    go.transform.SetParent(root, false);
                    go.transform.position = s.stageCentre;
                    var zb = go.AddComponent<ReservedZone>();
                    zb.kind = ReservedZone.Kind.Circle; zb.radius = s.kind == "stop" ? StageR + 4f : 2.2f; zb.color = new Color(1f, 0.35f, 0.45f, 0.9f);
                    zb.note = "The train stops here. Boss " + s.boss + " stands here" + (s.kind == "stop" ? " on a platform with a radius of " + StageR + " m." : " at the indoor station.");
                }
                var guide = new GameObject("Scene guide: Assets/WinterFairyTale/SCENE_GUIDE.md");
                guide.transform.SetParent(root, false);
                return;
            }
            var cor = new GameObject("RideCorridor_Reserved");
            cor.transform.SetParent(root, false);
            var rz = cor.AddComponent<ReservedZone>();
            rz.kind = ReservedZone.Kind.Path;
            rz.width = 12f;
            rz.closedLoop = true;
            rz.color = new Color(0.25f, 0.85f, 1f, 0.9f);
            rz.note = "Reserved coaster corridor, a cleared loop about 12 m wide. From the north plaza arch, follow the east lake shore, castle meadow, round courtyard and west forest back to the plaza.";
            foreach (var p in corridor) rz.points.Add(G(p.x, p.y));

            var st = new GameObject("Station_Area_Reserved");
            st.transform.SetParent(root, false);
            st.transform.position = new Vector3(PlazaC.x, PlazaY + 0.6f, PlazaC.y);
            var rs = st.AddComponent<ReservedZone>();
            rs.kind = ReservedZone.Kind.Circle; rs.radius = 13f; rs.color = new Color(1f, 0.85f, 0.3f, 0.9f);
            rs.note = "Departure station reserve. Keep a radius of about 13 m clear in the middle of the plaza for station equipment and coaches.";
            BuildBossReserved(root);
        }

        static void BuildBossReserved(Transform root)
        {
            var boss = new GameObject("Boss_Arena_Reserved");
            boss.transform.SetParent(root, false);
            boss.transform.position = new Vector3(CourtC.x, CourtY + 0.3f + 0.76f, CourtC.y);
            var rb = boss.AddComponent<ReservedZone>();
            rb.kind = ReservedZone.Kind.Circle; rb.radius = 13f; rb.color = new Color(1f, 0.35f, 0.45f, 0.9f);
            rb.note = "Boss reserve. The central courtyard platform is 13.2 m in radius and 0.76 m high. It faces the southeast shore. Keep the approach and opening in the railing clear.";

            var guide = new GameObject("Scene guide: Assets/WinterFairyTale/SCENE_GUIDE.md");
            guide.transform.SetParent(root, false);
        }

        // ------------------------------------------------------------------ preview cameras
        static void BuildCameras()
        {
            var root = new GameObject("_PreviewCameras").transform;
            for (int i = 0; i < camSpecs.Count; i++)
            {
                var cam = Cam(root, camSpecs[i].name, camSpecs[i].pos, camSpecs[i].target, camSpecs[i].fov, i == 0);
                if (camSpecs[i].near > 0f) cam.nearClipPlane = camSpecs[i].near;
            }
            // falling snow travels with the main camera
            var snow = GameObject.Find("Snow_FollowCamera");
            var mainCam = root.childCount > 0 ? root.GetChild(0) : null;
            if (snow != null && mainCam != null)
            {
                snow.transform.SetParent(mainCam, true);
                snow.transform.localPosition = new Vector3(0f, 14f, 26f);
                snow.transform.localRotation = Quaternion.Inverse(mainCam.rotation);
            }
            var camBubbles = GameObject.Find("Bubbles_FollowCamera");
            if (camBubbles != null && mainCam != null)
            {
                camBubbles.transform.SetParent(mainCam, true);
                camBubbles.transform.localPosition = new Vector3(0f, 2f, 18f);
                camBubbles.transform.localRotation = Quaternion.Inverse(mainCam.rotation);
            }
            var top = Cam(root, "Cam08_TopDown_LayoutMap", new Vector3(0f, 420f, 22f), new Vector3(0f, 0f, 22f), 50f, false);
            top.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            top.orthographic = true;
            top.orthographicSize = 205f;
        }

        static Camera Cam(Transform parent, string name, Vector3 pos, Vector3 target, float fov, bool main)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(target - pos);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1600f;
            cam.enabled = main;
            if (main) { go.tag = "MainCamera"; go.AddComponent<AudioListener>(); }
            var cd = cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cd.antialiasingQuality = AntialiasingQuality.High;
            cd.dithering = true; // removes banding in the sky gradient and fog
            return cam;
        }

        static void BakeLakeReflection()
        {
            try
            {
                var go = new GameObject("ReflectionProbe_Lake");
                go.transform.position = new Vector3(LakeC.x - 5f, 1.5f, LakeC.y - 10f); // just above the water for mirror reflections
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Baked;
                probe.size = new Vector3(260f, 120f, 260f);
                probe.resolution = PastelLook ? 512 : 256;
                probe.boxProjection = false; // reflected subjects (castle, mountains, sky) are far away
                probe.intensity = PastelLook ? 1.15f : 1f;
                probe.importance = 2;
                string path = Gen + "/Textures/LakeReflection.exr";
                if (Lightmapping.BakeReflectionProbe(probe, path))
                {
                    AssetDatabase.ImportAsset(path);
                    var cube = AssetDatabase.LoadAssetAtPath<Texture>(path);
                    if (cube != null)
                    {
                        probe.bakedTexture = cube;
                        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                        RenderSettings.customReflectionTexture = cube;
                    }
                    Log("  reflection probe baked");
                }
                else Log("  WARN reflection probe bake returned false");
            }
            catch (Exception e) { Log("  WARN reflection bake: " + e.Message); }
        }
    }
}
