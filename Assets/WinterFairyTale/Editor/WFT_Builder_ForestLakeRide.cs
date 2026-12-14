using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        const string LakeRidePrefix = "ForestLakeRide";

        // Bake the updated route into the team scene without rebuilding its sets, cutscenes or characters.
        public static void BakeForestLakeRide()
        {
            var scene = EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene);
            var track = UnityEngine.Object.FindAnyObjectByType<CoasterTrack>();
            if (!track || track.transform.Find(LakeRidePrefix + "_Track_00"))
                throw new InvalidOperationException("Use the team scene before the lake route was baked.");

            var previousLook = Look;
            bool previousRidge = SnowRidge;
            try
            {
                SnowRidge = true;
                Look = LookStyle.Pastel;
                log = new StringBuilder();
                ResetSnowRidge();
                ResetLevels();
                footpath = CatmullRom(FootpathCtrl, false, 6);
                var terrainRoute = JsonUtility.FromJson<CoasterTrackFile>(
                    System.IO.File.ReadAllText(Root + "/TrackData/CoasterTrack.json"));
                terrainCorridor = CoasterNodeRouteXZ(terrainRoute);
                var file = LoadCoasterFile();
                corridor = CoasterNodeRouteXZ(file);
                corridorClosed = file.closed;
                PrepareCoaster(file);
                corridor = CoasterCorridorXZ(coaster);

                float added = coaster.length - track.length;
                if (added < 150f || added > 260f)
                    throw new InvalidOperationException($"Unexpected change in track length: {added:F2} m");

                float oldEntry = track.NearestS(new Vector3(119.07f, 3.05f, -13.94f));
                float oldExit = track.NearestS(new Vector3(119.5f, 6.1f, 64.5f));
                float Project(Vector3 world, float hint)
                {
                    int center = Mathf.RoundToInt(hint / coaster.sp);
                    int radius = Mathf.CeilToInt(8f / coaster.sp);
                    int first = Mathf.Clamp(center - radius, 0, coaster.n - 2);
                    int last = Mathf.Clamp(center + radius, 0, coaster.n - 2);
                    float nearest = float.PositiveInfinity, result = 0f;
                    for (int i = first; i <= last; i++)
                    {
                        Vector3 a = coaster.P[i], span = coaster.P[i+1] - a;
                        float t = Mathf.Clamp01(Vector3.Dot(world - a, span) / span.sqrMagnitude);
                        float error = (world - (a + span * t)).sqrMagnitude;
                        if (error >= nearest) continue;
                        nearest = error;
                        result = (i+t) * coaster.sp;
                    }
                    return result;
                }
                track.Evaluate(oldEntry, out var entry, out _);
                track.Evaluate(oldExit, out var exit, out _);
                float newEntry = Project(entry, oldEntry), newExit = Project(exit, oldExit + added);
                float Remap(float s)
                {
                    if (s <= 0f) return s;
                    if (s >= oldEntry && s <= oldExit)
                        return Mathf.Lerp(newEntry, newExit, Mathf.InverseLerp(oldEntry, oldExit, s));
                    track.Evaluate(s, out var point, out _);
                    return Project(point, s + (s > oldExit ? added : 0f));
                }

                var root = track.transform;
                var oldRails = root.Cast<Transform>().Where(t => t.name.StartsWith("SnowForestRide_Track_", StringComparison.Ordinal) || t.name.StartsWith("Coaster_Track_", StringComparison.Ordinal)).ToArray();
                var oldSupports = root.Find("Supports");
                if (oldRails.Length == 0 || !oldSupports) throw new InvalidOperationException("Missing original track meshes.");
                mats.Clear();
                foreach (var meshRenderer in oldRails[0].GetComponentsInChildren<MeshRenderer>().Concat(oldSupports.GetComponentsInChildren<MeshRenderer>()))
                    foreach (var material in meshRenderer.sharedMaterials)
                        mats[material.name] = material;

                BuildCoasterTrackMeshes(coaster, root, LakeRidePrefix);
                oldSupports.name = "OldSupports";
                BuildCoasterSupports(coaster, root, LakeRidePrefix);
                foreach (var rail in oldRails) UnityEngine.Object.DestroyImmediate(rail.gameObject);
                UnityEngine.Object.DestroyImmediate(oldSupports.gameObject);

                var diamonds = UnityEngine.Object.FindObjectsByType<CollectibleDiamond>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var newDiamonds = new List<(CollectibleDiamond gem, Vector3 offset, bool moves)>();
                foreach (var gem in diamonds)
                {
                    bool moves = gem.trackS >= oldEntry && gem.trackS <= oldExit;
                    track.Evaluate(gem.trackS, out var point, out var frame);
                    newDiamonds.Add((gem, Quaternion.Inverse(frame) * (gem.transform.position - point), moves));
                    gem.trackS = Remap(gem.trackS);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(gem);
                }
                foreach (var boss in UnityEngine.Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    boss.stationStart = Remap(boss.stationStart);
                    boss.stationEnd = Remap(boss.stationEnd);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
                }
                for (int i = 0; i < track.sections.Count; i++)
                {
                    var section = track.sections[i];
                    section.start = Remap(section.start);
                    section.end = Remap(section.end);
                    track.sections[i] = section;
                }
                track.stationStart = Remap(track.stationStart);
                track.stationEnd = Remap(track.stationEnd);
                track.liftStart = Remap(track.liftStart);
                track.liftEnd = Remap(track.liftEnd);
                track.brakeStart = Remap(track.brakeStart);
                track.brakeEnd = Remap(track.brakeEnd);
                foreach (var bridge in UnityEngine.Object.FindObjectsByType<DigiPhantTrackBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    bridge.finishFront = Remap(bridge.finishFront);
                    if (bridge.railView && bridge.railView != track)
                    {
                        var view = bridge.railView;
                        for (int i = 0; i < view.sections.Count; i++)
                        {
                            var section = view.sections[i];
                            section.start = Remap(section.start);
                            section.end = Remap(section.end);
                            view.sections[i] = section;
                        }
                        view.points = coaster.P.ToList();
                        view.ups = coaster.N.ToList();
                        view.speeds = coaster.v.ToList();
                        view.length = coaster.length;
                        view.spacing = coaster.sp;
                    }
                }
                track.points = coaster.P.ToList();
                track.ups = coaster.N.ToList();
                track.speeds = coaster.v.ToList();
                track.length = coaster.length;
                track.spacing = coaster.sp;
                foreach (var (gem, offset, moves) in newDiamonds)
                {
                    if (!moves) continue;
                    track.Evaluate(gem.trackS, out var point, out var frame);
                    gem.transform.position = point + frame * offset;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(gem.transform);
                }

                BuildLakeArch(track);
                BuildLakePiers(track);
                ShapeLakeHills(track, newEntry, newExit);
                EditorPrefs.SetFloat("WFT.LakeRide.Entry", newEntry);
                EditorPrefs.SetFloat("WFT.LakeRide.Exit", newExit);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Could not save the extended track.");
                AssetDatabase.SaveAssets();
                Debug.Log($"Lake route baked: +{added:F2} m; forest section {newExit-newEntry:F2} m; {diamonds.Length} diamond positions updated.\n{log}");
            }
            finally
            {
                SnowRidge = previousRidge;
                Look = previousLook;
            }
        }

        public static void CompleteForestLakeScenery()
        {
            var scene = EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene);
            var track = UnityEngine.Object.FindAnyObjectByType<CoasterTrack>();
            if (!track || !track.transform.Find(LakeRidePrefix + "_Track_00") || track.transform.Find(LakeRidePrefix + "_WaterPiers"))
                throw new InvalidOperationException("Expected a lake route awaiting pier placement.");

            var previousLook = Look;
            bool previousRidge = SnowRidge;
            try
            {
                Look = LookStyle.Pastel;
                SnowRidge = true;
                log = new StringBuilder();
                ResetSnowRidge();
                ResetLevels();
                terrainCorridor = CoasterNodeRouteXZ(JsonUtility.FromJson<CoasterTrackFile>(
                    System.IO.File.ReadAllText(Root + "/TrackData/CoasterTrack.json")));
                corridor = CoasterNodeRouteXZ(LoadCoasterFile());
                var archMaterials = track.transform.Find("ForestLakeRide_StoneArch").GetComponent<MeshRenderer>().sharedMaterials;
                foreach (var material in archMaterials) mats[material.name] = material;
                BuildLakePiers(track);
                ShapeLakeHills(track,
                    track.NearestS(new Vector3(119.07f, 3.05f, -13.94f)),
                    track.NearestS(new Vector3(119.5f, 6.1f, 64.5f)));
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the lake scenery.");
                AssetDatabase.SaveAssets();
            }
            finally
            {
                SnowRidge = previousRidge;
                Look = previousLook;
            }
        }

        static void BuildLakePiers(CoasterTrack track)
        {
            float from = track.NearestS(new Vector3(45f, 5f, -14f));
            float to = track.NearestS(new Vector3(45f, 9f, 47f));
            var piers = new MeshBuilder(2);
            int built = 0;
            for (float s = from; s <= to; s += 7.5f)
            {
                track.Evaluate(s, out var p, out var frame);
                if (!OverWater(p.x, p.z, 2f)) continue;
                Vector3 forward = frame * Vector3.forward;
                forward.y = 0f;
                piers.Push(p, Quaternion.LookRotation(forward), Vector3.one);
                float height = p.y + 2f;
                foreach (int side in new[] { -1, 1 })
                {
                    piers.Box(0,new Vector3(side*1.6f,-height*.5f,0f),new Vector3(.53f,height,1.0f));
                    piers.Box(0,new Vector3(side*1.6f,-p.y+.08f,0f),new Vector3(1.15f,.75f,1.55f));
                }
                piers.Box(0,new Vector3(0f,-.55f,0f),new Vector3(4.05f,.8f,1.3f));
                piers.Box(1,new Vector3(0f,-1.02f,0f),new Vector3(3.95f,.13f,1.2f));
                piers.Pop();
                built++;
            }
            if (built == 0) throw new InvalidOperationException("No lake bridge piers were placed.");
            SceneMesh("ForestLakeRide_WaterPiers",track.transform,piers,"M_Support","M_Gold");
            Debug.Log($"Lake bridge: {built} pier pairs.");
        }

        static void BuildLakeArch(CoasterTrack track)
        {
            float s = track.NearestS(new Vector3(5f, 5f, 20f));
            track.Evaluate(s, out var p, out var rotation);
            Vector3 forward = rotation * Vector3.forward;
            forward.y = 0f;
            var bridge = new MeshBuilder(2);
            bridge.Push(p, Quaternion.LookRotation(forward), Vector3.one);
            const float radius = 8.5f, outer = 10f, halfDepth = 3.2f;
            const int blocks = 28;
            for (int i = 0; i < blocks; ++i)
            {
                float a = Mathf.PI * i / blocks, b = Mathf.PI * (i + 1) / blocks;
                Vector3 At(float theta, float r, float z) => new Vector3(r*Mathf.Cos(theta), r*Mathf.Sin(theta), z);
                var innerA = At(a, radius, -halfDepth); var innerB = At(b, radius, -halfDepth);
                var outerA = At(a, outer, -halfDepth); var outerB = At(b, outer, -halfDepth);
                var depth = Vector3.forward * halfDepth * 2f;
                int sub = i % 4 == 0 ? 1 : 0;
                bridge.QuadFacing(sub, innerA, innerB, outerB, outerA, Vector3.back);
                bridge.QuadFacing(sub, innerA+depth, innerB+depth, outerB+depth, outerA+depth, Vector3.forward);
                var normal = (innerA + innerB) * .5f + Vector3.forward * halfDepth;
                bridge.QuadFacing(0, innerA, innerB, innerB+depth, innerA+depth, -normal);
                bridge.QuadFacing(0, outerA, outerB, outerB+depth, outerA+depth, normal);
            }
            foreach (int side in new[] { -1, 1 })
            {
                bridge.Box(0, new Vector3(side*10f,-3.6f,0f),new Vector3(3f,7.2f,7.1f));
                bridge.Box(1, new Vector3(side*10f,-.32f,0f),new Vector3(3.25f,.64f,7.35f));
            }
            bridge.Box(0,new Vector3(0f,10.45f,0f),new Vector3(23f,.9f,7.15f));
            foreach (int side in new[] { -1, 1 })
                bridge.Box(1,new Vector3(0f,11.25f,side*3.2f),new Vector3(23f,.7f,.6f));
            bridge.Pop();
            SceneMesh("ForestLakeRide_StoneArch", track.transform, bridge, "M_Support", "M_Gold");
            Debug.Log($"Forest lake bridge at {p}, rail s {s:F1}, arch radius {radius:F1} m.");
        }

        static void ShapeLakeHills(CoasterTrack track, float start, float end)
        {
            var hills = new MeshBuilder(1);
            foreach (var centre in new[] { new Vector2(96, 8), new Vector2(67, 40) })
            {
                float ground = CoasterGround(centre.x, centre.y);
                track.Evaluate(track.NearestS(new Vector3(centre.x, ground + 8f, centre.y)), out var rail, out _);
                float rise = Mathf.Min(5f, (rail.y-ground-4f)*.7f);
                if (rise > .4f) hills.Sphere(0,new Vector3(centre.x,ground-.4f,centre.y),new Vector3(14f,rise,10f),3);
            }
            var snow = GameObject.Find("Ground_SnowTerrain")?.GetComponent<MeshRenderer>()?.sharedMaterial;
            if (snow && hills.verts.Count > 0)
            {
                mats[snow.name] = snow;
                SceneMesh("ForestLakeRide_SnowHills",track.transform,hills,snow.name);
            }
            int removed = 0;
            foreach (var containerName in new[] { "SnowRidge_Trees", "SnowForestRide_Canopy", "L2_MazeTrees" })
            {
                var container = GameObject.Find(containerName);
                if (!container) continue;
                foreach (Transform child in container.transform)
                {
                    var pos = child.position;
                    float s = track.NearestS(pos);
                    if (s < start + 7f || s > end - 7f) continue;
                    track.Evaluate(s, out var rail, out _);
                    var renderer = child.GetComponentInChildren<Renderer>();
                    if (!renderer) continue;
                    var bounds = renderer.bounds;
                    bounds.Expand(new Vector3(7f,4f,7f));
                    if (bounds.Contains(rail + Vector3.up * 2f)) { child.gameObject.SetActive(false); ++removed; }
                }
            }
            Debug.Log($"Forest lake track clearance: disabled {removed} conflicting trees.");
        }
    }
}
