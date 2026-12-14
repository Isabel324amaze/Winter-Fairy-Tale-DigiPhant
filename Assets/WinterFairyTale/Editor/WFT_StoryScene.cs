// Winter Fairy Tale - story v2: put the freshly generated Snow Ridge environment into the team's game scene
// (WinterFairyTale_RoyalRider_Modeling.unity) and keep every team object (DigiPhant Controls, Elephant Travel, the
// RoyalRider vending machines and ending, ...). The generated scene is the base (its lighting, sky and fog come with it);
// the team's roots are moved in, then the references between the two sides are tied again by hierarchy path:
//   team -> environment   e.g. DigiPhantLocomotion.railTrack / bossStations (Zone7_RollerCoaster), camera targets
//   environment -> team   e.g. BossDirector.seats (the team train's seats), set on the old generated objects
// Our own DigiPhant train from the generated scene (Train_DigiPhant, with DigiPhantTrackBridge) is left out: the team's
// locomotion drives the ride. Request file "story-scene" (WFT_AutoRunner) or batch:
//   Unity -batchmode -projectPath . -executeMethod WinterFairyTale.EditorTools.WFT_StoryScene.BatchMerge -quit
// Writes WFT_STORY_SCENE_LOG.txt. The team scene file keeps its path (and GUID); a backup copy goes to Temp/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WinterFairyTale.EditorTools
{
    public static class WFT_StoryScene
    {
        public const string TeamScene = "Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity";
        const string GeneratedScene = "Assets/WinterFairyTale/Scenes/WinterFairyTale_SnowRidge.unity";
        // roots the generator makes (everything else in the team scene is the team's)
        static readonly string[] OurRoots = { "WinterFairyTale_Environment", "_Atmosphere_FX", "_Dream_Y2K_FX", "_PreviewCameras", "ReflectionProbe_Lake", "_Lighting", "_StagePreview" };
        static readonly string[] DropFromGenerated = { "Train_DigiPhant", "DigiPhant_RailView" };

        class Ref { public string ownerPath, ownerType, prop; public int ownerIndex; public UnityEngine.Object target; public string targetPath, targetType; }

        static StringBuilder log;
        static void Log(string s) { log.AppendLine(s); Debug.Log("[WFT story scene] " + s); }

        [MenuItem("Tools/Winter Fairy Tale/Story: put the Snow Ridge build into the team scene", false, 70)]
        public static void Merge() { Run(); }

        public static void BatchMerge() { Run(); }

        static bool IsOurs(GameObject root) { return OurRoots.Contains(root.name) || root.name.StartsWith("_ReservedSpaces"); }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var p = t; p != null; p = p.parent) parts.Add(p.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static GameObject Root(UnityEngine.Object o)
        {
            var go = o as GameObject ?? (o as Component)?.gameObject;
            return go != null && go.scene.IsValid() ? go.transform.root.gameObject : null;
        }

        static Transform Find(Scene scene, string path)
        {
            var parts = path.Split('/');
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name != parts[0]) continue;
                Transform t = r.transform;
                for (int i = 1; i < parts.Length && t != null; i++)
                {
                    Transform next = null;
                    foreach (Transform c in t) if (c.name == parts[i]) { next = c; break; }
                    t = next;
                }
                if (t != null) return t;
            }
            return null;
        }

        static UnityEngine.Object Resolve(Scene scene, string path, string type)
        {
            var t = Find(scene, path);
            if (t == null)
            {
                // the same name anywhere under the same root (names of generated objects are stable, their parents may move)
                string root = path.Split('/')[0], leaf = path.Split('/').Last();
                foreach (var r in scene.GetRootGameObjects())
                    if (r.name == root) { t = r.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == leaf); if (t != null) break; }
            }
            if (t == null) return null;
            if (type == "GameObject") return t.gameObject;
            if (type == "Transform") return t;
            return t.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().FullName == type);
        }

        static void Run()
        {
            log = new StringBuilder();
            Log("story scene merge " + DateTime.Now + " (builder " + WFT_Builder.Version + ")");
            try
            {
                if (!File.Exists(TeamScene) || !File.Exists(GeneratedScene)) throw new Exception("missing " + (!File.Exists(TeamScene) ? TeamScene : GeneratedScene));
                Directory.CreateDirectory("Temp/WFT_StoryScene");
                File.Copy(TeamScene, "Temp/WFT_StoryScene/RoyalRider_Modeling_before.unity", true);

                // ---- 1 the team scene: what the team owns and how it points into the environment (and back)
                var team = EditorSceneManager.OpenScene(TeamScene, OpenSceneMode.Single);
                var teamRoots = team.GetRootGameObjects().Where(r => !IsOurs(r)).ToList();
                var oldOurs = team.GetRootGameObjects().Where(IsOurs).ToList();
                Log("team roots: " + string.Join(", ", teamRoots.Select(r => r.name)));
                Log("old generated roots: " + string.Join(", ", oldOurs.Select(r => r.name)));
                var toEnv = new List<Ref>(); var toTeam = new List<Ref>(); var foreign = new List<string>();
                foreach (var r in teamRoots) Collect(r, false, toEnv);
                foreach (var r in oldOurs) Collect(r, true, toTeam);
                // team scripts the team put on generated objects (kept: re-added on the new object of the same path)
                var teamOnOurs = new List<(string path, Component c)>();
                foreach (var r in oldOurs)
                    foreach (var c in r.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (c == null) continue;
                        string ns = c.GetType().Namespace ?? "";
                        if (ns.StartsWith("WinterFairyTale")) continue;
                        if (c.GetType().Assembly.GetName().Name.StartsWith("Unity")) continue;
                        // WFT: the generator's own ShowcaseStageLayouts (L3's in-scene claw game, L4's _LevelsDynamic/L4_PuzzleLayout), fresh every build
                        if (c is DigiPhant.ShowcaseStageLayout && (PathOf(c.transform).Contains("L3_OreHall_Showcase") || PathOf(c.transform).Contains("_LevelsDynamic"))) continue;
                        if (PathOf(c.transform).Contains("(TDF)")) { foreign.Add(PathOf(c.transform) + " : " + c.GetType().Name + " (remade by Tools > TDF > Add Boss Fire Rigs)"); continue; }
                        teamOnOurs.Add((PathOf(c.transform), c));
                        foreign.Add(PathOf(c.transform) + " : " + c.GetType().Name);
                    }
                Log("references team -> environment: " + toEnv.Count + ", environment -> team: " + toTeam.Count + ", team scripts on generated objects: " + teamOnOurs.Count + (foreign.Count > 0 ? " (" + string.Join("; ", foreign.Take(12)) + ")" : ""));
                // copy those scripts' values before their objects go
                var copies = new List<(string path, Type type, string json)>();
                foreach (var t in teamOnOurs) copies.Add((t.path, t.c.GetType(), EditorJsonUtility.ToJson(t.c)));

                // ---- 2 the new environment: the generated scene, without our own DigiPhant train
                var gen = EditorSceneManager.OpenScene(GeneratedScene, OpenSceneMode.Additive);
                int dropped = 0;
                foreach (var r in gen.GetRootGameObjects())
                    foreach (var t in r.GetComponentsInChildren<Transform>(true).Where(x => DropFromGenerated.Contains(x.name)).ToList())
                        if (t != null) { UnityEngine.Object.DestroyImmediate(t.gameObject); dropped++; }
                Log("generated scene: " + gen.GetRootGameObjects().Length + " roots, " + dropped + " of our DigiPhant train objects left out");
                foreach (var r in oldOurs) UnityEngine.Object.DestroyImmediate(r);
                // team roots into the generated scene (the generated scene keeps its lighting / sky / fog settings)
                foreach (var r in teamRoots) SceneManager.MoveGameObjectToScene(r, gen);
                SceneManager.SetActiveScene(gen);
                EditorSceneManager.CloseScene(team, true);           // (a scene cannot be saved over the path of another open scene)
                // the bosses' fire: the team scene uses the team's rig next to BossForm (FireRig (TDF), BossFireRigFollow), so the
                // game code that measures BossForm never sees the floor pool; the builder's copy inside BossForm goes
                int rigs = 0;
                foreach (var b in gen.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BossActor>(true)))
                {
                    var fr = b.bossForm != null ? b.bossForm.Find("FireRig") : null;
                    if (fr != null) { UnityEngine.Object.DestroyImmediate(fr.gameObject); rigs++; }
                    var st = b.transform.Find("DefeatSteam");
                    if (st != null) { if (b.defeatBurst != null && b.defeatBurst.transform == st) b.defeatBurst = null; UnityEngine.Object.DestroyImmediate(st.gameObject); }
                }
                Log("builder fire rigs removed from " + rigs + " bosses (the team's rigs are added after saving)");

                // ---- 3 tie the references again
                int ok = 0, miss = 0;
                var missing = new List<string>();
                foreach (var rf in toEnv)
                {
                    var owner = ResolveOwner(gen, rf);
                    var target = Resolve(gen, rf.targetPath, rf.targetType);
                    if (owner == null || target == null) { miss++; missing.Add(rf.ownerPath + "." + rf.prop + " -> " + rf.targetPath); continue; }
                    if (Set(owner, rf.prop, target)) ok++; else { miss++; missing.Add(rf.ownerPath + "." + rf.prop + " (property)"); }
                }
                int ok2 = 0, miss2 = 0;
                foreach (var rf in toTeam)
                {
                    var owner = ResolveOwner(gen, rf);
                    if (owner == null || rf.target == null) { miss2++; missing.Add("(env) " + rf.ownerPath + "." + rf.prop); continue; }
                    if (Set(owner, rf.prop, rf.target)) ok2++; else { miss2++; missing.Add("(env) " + rf.ownerPath + "." + rf.prop + " (property)"); }
                }
                int readded = 0;
                foreach (var cp in copies)
                {
                    var t = Find(gen, cp.path);
                    if (t == null) { missing.Add("(script) " + cp.path + " : " + cp.type.Name + " (object not in the new build)"); continue; }
                    // a team-type component the generator makes itself (L2's ShowcaseStageLayout) keeps the new build's values: the old
                    // copy's object references point at the objects that were just destroyed
                    if (t.GetComponent(cp.type) != null) { readded++; continue; }
                    var c = t.gameObject.AddComponent(cp.type);
                    EditorJsonUtility.FromJsonOverwrite(cp.json, c);
                    readded++;
                }
                Log("tied team -> environment " + ok + " / " + toEnv.Count + ", environment -> team " + ok2 + " / " + toTeam.Count + ", team scripts on generated objects " + readded + " / " + copies.Count);
                foreach (var m in missing) Log("  not found: " + m);
                CheckWiring(gen);

                // ---- 4 save over the team scene (same path, same GUID)
                EditorSceneManager.MarkSceneDirty(gen);
                if (!EditorSceneManager.SaveScene(gen, TeamScene, false)) throw new Exception("saving " + TeamScene + " failed");
                AssetDatabase.Refresh();
                Log("saved " + TeamScene + " (" + gen.GetRootGameObjects().Length + " roots)");
                // ---- 5 the team's own boss fire rigs (their editor tool opens, changes and saves the team scene itself)
                TDF_Tools.AddBossFireRigs();
                var again = EditorSceneManager.OpenScene(TeamScene, OpenSceneMode.Single);
                int tdf = again.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Count(t => t.name == "FireRig (TDF)");
                Log("team fire rigs: " + tdf + " FireRig (TDF)");
                CheckWiring(again);
                Log("RESULT: OK - " + TeamScene);
            }
            catch (Exception e) { Log("RESULT: FAIL " + e); }
            File.WriteAllText("WFT_STORY_SCENE_LOG.txt", log.ToString());
        }

        static Component ResolveOwner(Scene scene, Ref rf)
        {
            var t = Find(scene, rf.ownerPath);
            if (t == null) return null;
            var cs = t.GetComponents<Component>().Where(c => c != null && c.GetType().FullName == rf.ownerType).ToArray();
            return rf.ownerIndex < cs.Length ? cs[rf.ownerIndex] : null;
        }

        static void Collect(GameObject root, bool fromOurs, List<Ref> into)
        {
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                var so = new SerializedObject(c);
                var it = so.GetIterator();
                int idx = Array.IndexOf(c.GetComponents(c.GetType()), c);
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                    if (it.propertyPath == "m_GameObject" || it.propertyPath.StartsWith("m_PrefabInstance") || it.propertyPath.StartsWith("m_CorrespondingSourceObject") || it.propertyPath == "m_Script") continue;
                    var tr = Root(it.objectReferenceValue);
                    if (tr == null) continue;
                    bool targetOurs = IsOurs(tr);
                    if (fromOurs == targetOurs) continue;           // only references across the two sides
                    var tgo = it.objectReferenceValue as GameObject ?? (it.objectReferenceValue as Component).gameObject;
                    into.Add(new Ref { ownerPath = PathOf(c.transform), ownerType = c.GetType().FullName, ownerIndex = idx, prop = it.propertyPath,
                        target = it.objectReferenceValue, targetPath = PathOf(tgo.transform), targetType = it.objectReferenceValue is GameObject ? "GameObject" : it.objectReferenceValue.GetType().FullName });
                }
            }
        }

        static bool Set(Component owner, string prop, UnityEngine.Object target)
        {
            var so = new SerializedObject(owner);
            // arrays: grow to the index first
            int a = prop.IndexOf(".Array.data[", StringComparison.Ordinal);
            if (a > 0)
            {
                var arr = so.FindProperty(prop.Substring(0, a));
                int i = int.Parse(prop.Substring(a + 12, prop.IndexOf(']', a) - a - 12));
                if (arr != null && arr.isArray && arr.arraySize <= i) arr.arraySize = i + 1;
            }
            var p = so.FindProperty(prop);
            if (p == null || p.propertyType != SerializedPropertyType.ObjectReference) return false;
            p.objectReferenceValue = target;
            so.ApplyModifiedPropertiesWithoutUndo();
            return p.objectReferenceValue == target;
        }

        static void CheckWiring(Scene scene)
        {
            var loco = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DigiPhant.DigiPhantLocomotion>(true)).ToList();
            var dirs = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BossDirector>(true)).ToList();
            var tracks = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CoasterTrack>(true)).ToList();
            Log("check: " + loco.Count + " DigiPhant locomotion(s), " + dirs.Count + " BossDirector(s), " + tracks.Count + " CoasterTrack(s)");
            foreach (var l in loco)
                Log("  locomotion " + PathOf(l.transform) + ": railTrack " + (l.railTrack != null ? PathOf(l.railTrack.transform) + " (" + l.railTrack.length.ToString("F0") + " m, " + l.railTrack.sections.Count + " sections)" : "NONE")
                    + ", bossStations " + (l.bossStations != null ? PathOf(l.bossStations.transform) : "NONE"));
            foreach (var d in dirs)
                Log("  director " + PathOf(d.transform) + ": " + d.bosses.Count + " bosses (" + string.Join(", ", d.bosses.Where(b => b != null).Select(b => b.bossId + "#" + b.order + " @" + b.stationStart.ToString("F0"))) + "), seats " + d.seats.Count(s => s != null) + " / " + d.seats.Count);
            var glue = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<StoryFlowGlue>(true)).FirstOrDefault();
            Log("  story glue " + (glue != null ? PathOf(glue.transform) + " doors " + (glue.doors != null) + " hall " + (glue.partyMood != null) : "MISSING"));
        }
    }
}
