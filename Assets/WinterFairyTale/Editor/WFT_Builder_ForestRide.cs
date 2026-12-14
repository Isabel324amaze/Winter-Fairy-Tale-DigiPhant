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
        const string ForestRidePrefix = "SnowForestRide";

        // Bake the updated route into the team scene without rebuilding its sets, cutscenes or characters.
        public static void BakeForestRide()
        {
            var scene = EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene);
            var track = UnityEngine.Object.FindAnyObjectByType<CoasterTrack>();
            if (!track || track.transform.Find(ForestRidePrefix + "_Track_00"))
                throw new InvalidOperationException("Use the team scene before the forest route was baked.");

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
                if (added < 8f || added > 35f)
                    throw new InvalidOperationException($"Unexpected change in track length: {added:F2} m");

                const float oldEntry = 66f, oldExit = 129f;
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
                var oldRails = root.Cast<Transform>().Where(t => t.name.StartsWith("Coaster_Track_", StringComparison.Ordinal)).ToArray();
                var oldSupports = root.Find("Supports");
                if (oldRails.Length == 0 || !oldSupports) throw new InvalidOperationException("Missing original track meshes.");
                mats.Clear();
                foreach (var meshRenderer in oldRails[0].GetComponentsInChildren<MeshRenderer>().Concat(oldSupports.GetComponentsInChildren<MeshRenderer>()))
                    foreach (var material in meshRenderer.sharedMaterials)
                        mats[material.name] = material;

                BuildCoasterTrackMeshes(coaster, root, ForestRidePrefix);
                oldSupports.name = "OldSupports";
                BuildCoasterSupports(coaster, root, ForestRidePrefix);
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

                PlantForestRideTrees(track, newEntry, newExit);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Could not save the extended track.");
                AssetDatabase.SaveAssets();
                Debug.Log($"Forest route baked: +{added:F2} m; forest section {newExit-newEntry:F2} m; {diamonds.Length} diamond positions updated.\n{log}");
            }
            finally
            {
                SnowRidge = previousRidge;
                Look = previousLook;
            }
        }

        static void PlantForestRideTrees(CoasterTrack track, float entry, float exit)
        {
            var maze = GameObject.Find("L2_MazeTrees").transform;
            var templates = maze.Cast<Transform>().Where(t => t.name.StartsWith("L2_TallSpruce_", StringComparison.Ordinal)).Take(5).ToArray();
            if (templates.Length < 5) throw new InvalidOperationException("Missing tall snowy spruce models.");
            var trees = GameObject.Find("SnowRidge_Trees").transform;
            var snowForest = GameObject.Find("Zone2_SnowForest").transform;
            var forest = new GameObject("SnowForestRide_Canopy").transform;
            forest.SetParent(maze.parent, false);
            var placed = new List<Vector2>();
            Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);
            var route = track.points.Select(XZ).ToList();
            float Gap(Vector2 p) => DistPath(route, p, false);
            int relocated = 0;
            foreach (var parent in new[] { trees, snowForest.Find("Trees"), snowForest.Find("Undergrowth") })
            {
                if (!parent) continue;
                foreach (Transform tree in parent)
                {
                    var p = XZ(tree.position);
                    float s = track.NearestS(tree.position);
                    if (s < entry - 5f || s > exit + 3f) continue;
                    var r = tree.GetComponentInChildren<Renderer>();
                    if (!r) continue;
                    float radius = Mathf.Max(r.bounds.extents.x, r.bounds.extents.z);
                    if (Gap(p) >= Mathf.Clamp(radius, 1.4f, 4.6f) + 2f) { placed.Add(p); continue; }
                    track.Evaluate(s, out var point, out var frame);
                    Vector2 right = XZ(frame * Vector3.right).normalized;
                    float side = Vector2.Dot(p-XZ(point), right) < 0f ? -1f : 1f;
                    var moved = p;
                    for (int i=0; i<12 && (Gap(moved) < radius + 2f || i==0); i++)
                        moved = p + right * side * (4f + i);
                    if (Gap(moved) < radius + 2f) tree.gameObject.SetActive(false);
                    else
                    {
                        tree.position = new Vector3(moved.x, H(moved.x, moved.y) - .08f, moved.y);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(tree);
                        placed.Add(moved);
                    }
                    relocated++;
                }
            }

            int count = 0;
            for (float s = entry + 6f; s < exit + 4f; s += 5.3f)
            {
                track.Evaluate(s, out var rail, out var frame);
                Vector2 right = XZ(frame * Vector3.right).normalized;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector2 p = XZ(rail) + right * side * (5.2f + .75f * Mathf.Sin(s * 1.1f + side));
                    if (Gap(p) < 4.3f || placed.Any(t => Vector2.Distance(t, p) < 3.2f)) continue;
                    var spruce = UnityEngine.Object.Instantiate(templates[count % templates.Length].gameObject, forest).transform;
                    spruce.name = "SnowForestRide_Spruce_" + count;
                    float height = Mathf.Lerp(.64f, 1.22f, Mathf.InverseLerp(entry, exit, s));
                    spruce.SetPositionAndRotation(new Vector3(p.x, H(p.x,p.y) - 0.12f, p.y),
                        Quaternion.Euler(0f, count * 137.5f, 0f));
                    spruce.localScale = new Vector3(.94f, height, .94f);
                    placed.Add(p);
                    count++;
                }
            }
            Log($"Forest approach: {count} tall snow spruces added, {relocated} existing plants moved out of the train envelope.");
        }
    }
}
