// Winter Fairy Tale - extracts the DigiPhant riders (felt elephant, two circus giraffes, royal cape, circus coach)
// and the DigiPhant controls from the teammates' scene WinterFairyTale_RoyalRider.unity into reusable assets under
// Assets/DigiPhant/WFT_Extracted/ (outside Generated/, so they survive rebuilds). The teammates' scene is opened
// additively and closed again WITHOUT saving. Request file: "digiphant-extract" (optionally "input-both").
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
    public static class WFT_DigiPhantExtract
    {
        public const string SourceScene = "Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider.unity";
        public const string OutDir = "Assets/DigiPhant/WFT_Extracted";
        public const string PrefabPath = OutDir + "/DigiPhant_Coach_Riders.prefab";
        const string NotesPath = OutDir + "/EXTRACT_NOTES.md";
        const string HierarchyPath = OutDir + "/EXTRACT_HIERARCHY_FULL.txt";
        const string PreviewDir = "Assets/WinterFairyTale/Previews";
        const string LogFile = "WFT_BUILD_LOG.txt";
        static readonly StringBuilder log = new StringBuilder();

        static void Log(string s) { log.AppendLine(s); }

        // ------------------------------------------------------------------ input handling
        /// <summary>Sets Player Settings > Active Input Handling to "Both" (activeInputHandler 2), like the DigiPhant
        /// project, so the teammates' UnityEngine.Input keyboard code runs unmodified. Unity applies it after a restart.</summary>
        public static void EnsureBothInputHandlers()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            var ps = assets.FirstOrDefault(a => a != null && a.GetType().Name == "PlayerSettings");
            if (ps == null) { Log("  FAIL input: PlayerSettings object not found"); return; }
            var so = new SerializedObject(ps);
            var p = so.FindProperty("activeInputHandler");
            if (p == null) { Log("  FAIL input: activeInputHandler property not found"); return; }
            if (p.intValue == 2) { Log("  input: activeInputHandler already 2 (Both)"); return; }
            int was = p.intValue;
            p.intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Log("  input: activeInputHandler " + was + " -> 2 (Both); takes effect after the editor restarts");
        }

        public static void RunInputOnly()
        {
            log.Clear();
            Log("WFT input handling  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            try { EnsureBothInputHandlers(); Log("[OK]   InputHandling"); }
            catch (Exception e) { Log("[FAIL] InputHandling: " + e.Message); }
            try { File.WriteAllText(LogFile, log.ToString()); } catch (Exception) { }
        }

        // ------------------------------------------------------------------ extraction
        public static void Run(bool ensureInput)
        {
            log.Clear();
            Log("WFT DigiPhant extract  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            bool failed = false;
            try
            {
                if (ensureInput) EnsureBothInputHandlers();
                Extract();
            }
            catch (Exception e)
            {
                failed = true;
                Log("[FAIL] DigiPhantExtract: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
            }
            if (!failed) Log("[OK]   DigiPhantExtract");
            try { File.WriteAllText(LogFile, log.ToString()); } catch (Exception) { }
        }

        static void Extract()
        {
            if (!File.Exists(SourceScene)) throw new FileNotFoundException(SourceScene);
            EnsureFolder(OutDir);
            var notes = new StringBuilder();
            var full = new StringBuilder();
            var previousActive = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Additive);
            Log("  opened " + SourceScene + " additively (" + scene.rootCount + " roots), it will be closed without saving");
            GameObject rig = null;
            try
            {
                var roots = scene.GetRootGameObjects();
                var controls = roots.FirstOrDefault(r => r.GetComponent<DigiPhant.DigiPhantLocomotion>() != null)
                    ?? roots.SelectMany(r => r.GetComponentsInChildren<DigiPhant.DigiPhantLocomotion>(true)).Select(l => l.gameObject).FirstOrDefault();
                if (controls == null) throw new Exception("no DigiPhantLocomotion in " + SourceScene);
                var loco = controls.GetComponent<DigiPhant.DigiPhantLocomotion>();
                var travel = loco.travelRoot ? loco.travelRoot.gameObject
                    : roots.FirstOrDefault(r => r.GetComponent<DigiPhant.DigiPhantSeatedPreview>() != null);
                if (travel == null) throw new Exception("rider root (DigiPhantLocomotion.travelRoot / 'Elephant Travel') not found");
                if (travel.transform.parent != null) throw new Exception("rider root '" + travel.name + "' is not a scene root");
                if (controls.transform.parent != null) throw new Exception("controls '" + controls.name + "' is not a scene root");
                Log("  controls: '" + controls.name + "', rider root: '" + travel.name + "'");

                var keep = new HashSet<Transform>(travel.GetComponentsInChildren<Transform>(true).Concat(controls.GetComponentsInChildren<Transform>(true)));

                // ---- notes: header, scene facts
                notes.AppendLine("# DigiPhant riders - extraction notes (generated)");
                notes.AppendLine();
                notes.AppendLine("Generated by `Assets/WinterFairyTale/Editor/WFT_DigiPhantExtract.cs` (request file `digiphant-extract`) on " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ".");
                notes.AppendLine("Source: `" + SourceScene + "` (teammates' Royal Rider scene, opened additively, never saved). Re-run the request after a new teammate update to refresh everything here.");
                notes.AppendLine();
                notes.AppendLine("## What was saved");
                notes.AppendLine();
                notes.AppendLine("- `" + PrefabPath + "`: root `DigiPhant_Coach_Riders` (origin, identity) with two children:");
                notes.AppendLine("  - `" + travel.name + "` = the moving rider rig (`DigiPhantLocomotion.travelRoot`): coach, felt elephant, giraffes. Its local pose was zeroed; in the source scene it stood at world " + V(travel.transform.position) + ", rotation " + V(travel.transform.eulerAngles) + ".");
                notes.AppendLine("  - `" + controls.name + "` = `DigiPhantController` + `DigiPhantLocomotion` (gameplay / input / rhythm). References between the two children are preserved; references to other scene objects are lost (listed below) and must be re-wired by our builder.");
                notes.AppendLine("- Forward of the rig is local +Z (`DigiPhantLocomotion.PlaceOnRail` sets `travelRoot` rotation = `CoasterTrack.Evaluate` heading, position = centre + up * `railClearance`). The rear coaches are the transforms `Winter Circus Train/Coach N Track Pivot` (N = 2..4); `PlaceOnRail` moves each one to its own arc length on the track.");
                notes.AppendLine("- Full hierarchy with every transform and component: `" + HierarchyPath + "`.");
                notes.AppendLine("- `" + travel.name + "` local scale " + V(travel.transform.localScale) + " is kept in the prefab, so every local size / offset below is multiplied by it in world space.");
                notes.AppendLine();
                notes.AppendLine("### What renders (per child of `" + travel.name + "`, enabled renderers in active objects / all)");
                notes.AppendLine();
                foreach (Transform child in travel.transform)
                {
                    var all = child.GetComponentsInChildren<Renderer>(true);
                    int on = all.Count(r => r.enabled && r.gameObject.activeInHierarchy);
                    var b = new Bounds(); bool has = false;
                    foreach (var r in all) if (r.enabled && r.gameObject.activeInHierarchy) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
                    notes.AppendLine("- `" + child.name + "`: " + on + " / " + all.Length + (has ? ", world size " + V(b.size) : "") + (child.gameObject.activeSelf ? "" : " (inactive)"));
                }
                notes.AppendLine("- Disabled renderers are switched by scripts: `DigiPhantSeatedPreview` (static seated preview in edit mode vs animated parts in Play; its own enabled flag is shown below), `DigiPhantCostumeRig` copies the hidden puppet skeleton (`Elephant — collective puppet`, animated by DigiPhantLocomotion's PlayableGraph and posed by DigiPhantCoasterRide) onto the visible `Circus Elephant` costume.");
                notes.AppendLine();

                // ---- dump BEFORE the move (scene references still resolvable)
                var before = new Dictionary<string, string>();   // "objPath|Component|prop" -> description, object references only
                full.AppendLine("# Full hierarchy of the extracted objects (source scene state)");
                foreach (var root in new[] { travel, controls }) DumpHierarchy(root.transform, 0, full, keep, null);

                notes.AppendLine("## Key hierarchy");
                notes.AppendLine();
                notes.AppendLine("Only scripted objects, prefab / model roots, skinned meshes, seats, pivots and anchors are listed; `.../` marks skipped levels (bones, primitive parts). Positions are local, scale only when not 1. `Elephant Travel` keeps its local scale in the prefab.");
                notes.AppendLine();
                notes.AppendLine("```");
                foreach (var root in new[] { travel, controls }) DumpKey(root.transform, 0, notes, root.transform);
                notes.AppendLine("```");
                notes.AppendLine();

                notes.AppendLine("## DigiPhant components and their serialized settings");
                notes.AppendLine();
                foreach (var mb in travel.GetComponentsInChildren<MonoBehaviour>(true).Concat(controls.GetComponentsInChildren<MonoBehaviour>(true)))
                {
                    if (mb == null) continue;
                    notes.AppendLine("### " + mb.GetType().FullName + " on `" + PathOf(mb.transform) + "`" + (mb.enabled ? "" : " (disabled)"));
                    notes.AppendLine();
                    notes.AppendLine("```");
                    DumpSerialized(mb, notes, keep, before, PathOf(mb.transform));
                    notes.AppendLine("```");
                    notes.AppendLine();
                }

                // ---- external references (to objects outside the extracted subtrees)
                notes.AppendLine("## References to objects outside the prefab (lost in the prefab, re-wire them in our builder)");
                notes.AppendLine();
                int ext = 0;
                foreach (var kv in before)
                    if (kv.Value.StartsWith("EXTERNAL")) { notes.AppendLine("- `" + kv.Key + "` -> " + kv.Value); ext++; }
                if (ext == 0) notes.AppendLine("- none");
                notes.AppendLine();

                // ---- the rest of the source scene that matters for integration
                notes.AppendLine("## Source scene context");
                notes.AppendLine();
                foreach (var cam in roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)))
                    notes.AppendLine("- Camera `" + PathOf(cam.transform) + "` tag=" + cam.tag + " active=" + cam.gameObject.activeInHierarchy + " enabled=" + cam.enabled + " depth=" + cam.depth + " fov=" + cam.fieldOfView.ToString("0.#"));
                foreach (var tr in roots.SelectMany(r => r.GetComponentsInChildren<CoasterTrack>(true)))
                {
                    notes.AppendLine("- CoasterTrack `" + PathOf(tr.transform) + "`: source " + tr.sourceFile + ", closedLoop " + tr.closedLoop + ", spacing " + tr.spacing + ", points " + tr.points.Count + ", SampledLength " + tr.SampledLength.ToString("0.0") + " m (their older copy of our track; ours is rebuilt by WFT_Builder_Coaster)");
                    foreach (var s in tr.sections) notes.AppendLine("  - section " + s.kind + " '" + s.label + "' " + s.start.ToString("0.0") + "-" + s.end.ToString("0.0") + " m");
                }
                foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "Train_Placeholder"))
                    notes.AppendLine("- Our `Train_Placeholder` exists in their scene at `" + PathOf(t) + "`, activeSelf=" + t.gameObject.activeSelf + " (they hid it and ride the circus coach instead).");
                foreach (var ui in roots.SelectMany(r => r.GetComponentsInChildren<Canvas>(true)))
                    notes.AppendLine("- Canvas `" + PathOf(ui.transform) + "` (the DigiPhant UI itself is IMGUI: DigiPhantController.OnGUI / DigiPhantRhythmRide.DrawOverlay / DigiPhantCameraPreview)");
                notes.AppendLine("- Runtime-only pieces (not in the scene, created in Play): `DigiPhantRhythmRide` (added by DigiPhantLocomotion.OnEnable when enableRhythmRide; loads Resources/DigiPhantRhythm/Christmas Rap + Cues.json, adds an AudioSource), `DigiPhantCameraPreview` + `DigiPhantRecording` (added by DigiPhantController.OnEnable; the preview starts DigiPhantStarter/Tracking/.venv/bin/python bridge.py, UDP port = controller.port), `ElephantSeatedIdle` (plain class inside DigiPhantCostumeRig), `CoasterRiderMotion` (plain class inside GiraffeSeatedIdle / ElephantSeatedIdle), `CoachSeatSurface` (plain class inside RoyalCapeMotion, data Resources/RoyalRiderSeatContact.bytes).");
                notes.AppendLine("- Update order: DigiPhantController.Update -> DigiPhantLocomotion.Evaluate(now, dt) (moves travelRoot on the rail, rhythm steps stop at every `stop` section of the CoasterTrack) -> riders in LateUpdate (DigiPhantCostumeRig order 100, RoyalCapeMotion order 180).");
                notes.AppendLine("- Keyboard: DigiPhantLocomotion (arrow keys / space) and DigiPhantRhythmRide (arrows, 1, 2) read `UnityEngine.Input` -> needs Player Settings > Active Input Handling = Both.");
                notes.AppendLine();

                // ---- scene-embedded assets -> real assets
                int savedMeshes = 0, savedMats = 0;
                var done = new Dictionary<UnityEngine.Object, UnityEngine.Object>();
                foreach (var mf in travel.GetComponentsInChildren<MeshFilter>(true).Concat(controls.GetComponentsInChildren<MeshFilter>(true)))
                    if (mf.sharedMesh && !EditorUtility.IsPersistent(mf.sharedMesh)) { mf.sharedMesh = (Mesh)Persist(mf.sharedMesh, "Meshes", ".asset", done); savedMeshes++; }
                foreach (var sm in travel.GetComponentsInChildren<SkinnedMeshRenderer>(true).Concat(controls.GetComponentsInChildren<SkinnedMeshRenderer>(true)))
                    if (sm.sharedMesh && !EditorUtility.IsPersistent(sm.sharedMesh)) { sm.sharedMesh = (Mesh)Persist(sm.sharedMesh, "Meshes", ".asset", done); savedMeshes++; }
                foreach (var r in travel.GetComponentsInChildren<Renderer>(true).Concat(controls.GetComponentsInChildren<Renderer>(true)))
                {
                    var mats = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] && !EditorUtility.IsPersistent(mats[i])) { mats[i] = (Material)Persist(mats[i], "Materials", ".mat", done); changed = true; savedMats++; }
                    if (changed) r.sharedMaterials = mats;
                }
                Log("  scene-embedded assets saved: meshes " + savedMeshes + ", materials " + savedMats);
                notes.AppendLine("## Scene-embedded assets");
                notes.AppendLine();
                notes.AppendLine(savedMeshes + savedMats == 0
                    ? "- none: every mesh / material is already an asset (felt elephant meshes: `Assets/DigiPhant/FeltElephant/*.asset` and `FeltElephant/SeatedPreview/*.asset`; giraffes / coach / puppet elephant come from their FBX / prefab files; primitives are Unity built-ins)."
                    : "- saved " + savedMeshes + " meshes and " + savedMats + " materials under `" + OutDir + "/Meshes` and `/Materials`.");
                notes.AppendLine();

                // ---- build the rig and save the prefab
                Vector3 travelPos = travel.transform.position; Quaternion travelRot = travel.transform.rotation;
                rig = new GameObject("DigiPhant_Coach_Riders");
                SceneManager.MoveGameObjectToScene(rig, scene);
                travel.transform.SetParent(rig.transform, false);
                travel.transform.localPosition = Vector3.zero; travel.transform.localRotation = Quaternion.identity;
                controls.transform.SetParent(rig.transform, false);
                controls.transform.localPosition = Vector3.zero; controls.transform.localRotation = Quaternion.identity;
                var prefab = PrefabUtility.SaveAsPrefabAsset(rig, PrefabPath, out bool ok);
                if (!ok || prefab == null) throw new Exception("SaveAsPrefabAsset failed: " + PrefabPath);
                Log("  prefab saved: " + PrefabPath);

                // ---- what survived in the prefab
                int lost = 0, kept = 0;
                var lostList = new List<string>();
                foreach (var mb in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) continue;
                    var so = new SerializedObject(mb);
                    var it = so.GetIterator();
                    bool enter = true;
                    string owner = PathOf(mb.transform).Replace("DigiPhant_Coach_Riders/", "");
                    while (it.Next(enter))
                    {
                        enter = true;
                        if (it.propertyType != SerializedPropertyType.ObjectReference || it.name == "m_Script" || it.name == "m_GameObject") continue;
                        string key = owner + "|" + mb.GetType().Name + "|" + it.propertyPath;
                        if (!before.TryGetValue(key, out var was) || was == "None") continue;
                        if (it.objectReferenceValue == null) { lost++; lostList.Add("`" + key + "` (was " + was + ")"); }
                        else kept++;
                    }
                }
                Log("  prefab references: kept " + kept + ", lost " + lost + " (external)");
                notes.AppendLine("## Prefab reference check");
                notes.AppendLine();
                notes.AppendLine("- object references kept inside the prefab: " + kept + ", now empty: " + lost);
                foreach (var l in lostList) notes.AppendLine("  - " + l);
                notes.AppendLine();

                // ---- restore the source scene objects (scene is discarded anyway)
                travel.transform.SetParent(null, true);
                travel.transform.SetPositionAndRotation(travelPos, travelRot);
            }
            finally
            {
                if (rig) UnityEngine.Object.DestroyImmediate(rig);
                if (previousActive.IsValid() && previousActive != scene) SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
                Log("  closed " + SourceScene + " (not saved)");
            }

            File.WriteAllText(NotesPath, notes.ToString());
            File.WriteAllText(HierarchyPath, full.ToString());
            AssetDatabase.Refresh();
            Log("  notes: " + NotesPath + ", hierarchy: " + HierarchyPath);

            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            RenderCheck(p);
        }

        // ------------------------------------------------------------------ picture of the prefab
        static void RenderCheck(GameObject prefab)
        {
            // temporary empty scene next to whatever is open, so no open scene gets dirty
            var studioScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var studio = new GameObject("_DigiPhantStudio");
            SceneManager.MoveGameObjectToScene(studio, studioScene);
            var temp = new List<UnityEngine.Object>();
            try
            {
                studio.transform.position = new Vector3(0f, 420f, -420f);
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                Material M(Color c) { var m = new Material(shader); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.2f); temp.Add(m); return m; }
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                floor.transform.SetParent(studio.transform, false);
                floor.transform.localScale = new Vector3(30f, 0.05f, 30f);
                floor.transform.localPosition = new Vector3(0f, -0.06f, 0f);
                floor.GetComponent<MeshRenderer>().sharedMaterial = M(new Color(0.93f, 0.91f, 0.97f));
                var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
                back.transform.SetParent(studio.transform, false);
                back.transform.localScale = new Vector3(120f, 60f, 0.5f);
                back.transform.localPosition = new Vector3(0f, 10f, -22f);
                back.GetComponent<MeshRenderer>().sharedMaterial = M(new Color(0.72f, 0.66f, 0.84f));
                var back2 = UnityEngine.Object.Instantiate(back, studio.transform);
                back2.transform.localPosition = new Vector3(0f, 10f, 22f);
                var lightGo = new GameObject("Key");
                lightGo.transform.SetParent(studio.transform, false);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = 1.3f; light.color = new Color(1f, 0.97f, 0.93f);
                light.shadows = LightShadows.Soft;
                lightGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, studio.transform);
                go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
                // DigiPhantSeatedPreview ([ExecuteAlways]) shows the static seated felt elephant in edit mode
                foreach (var sp in go.GetComponentsInChildren<DigiPhant.DigiPhantSeatedPreview>(true)) { sp.enabled = false; sp.enabled = true; }
                var rs = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy).ToArray();
                if (rs.Length == 0) { Log("  FAIL picture: the prefab has no visible renderer"); return; }
                Bounds bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                Log("  prefab visible renderers " + rs.Length + ", bounds size " + V(bb.size) + " centre(local) " + V(bb.center - go.transform.position));
                var camGo = new GameObject("CheckCam");
                camGo.transform.SetParent(studio.transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 32f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 500f; cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.8f, 0.76f, 0.9f);
                float radius = bb.extents.magnitude;
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.9f;
                void Shot(Vector3 dir, string file)
                {
                    cam.transform.position = bb.center + dir.normalized * dist;
                    cam.transform.rotation = Quaternion.LookRotation(bb.center - cam.transform.position);
                    Directory.CreateDirectory(PreviewDir);
                    RenderCameraToPng(cam, PreviewDir + "/" + file, 1400, 900);
                    Log("  picture: " + PreviewDir + "/" + file);
                }
                Shot(new Vector3(-0.75f, 0.55f, 1f), "DigiPhant_Prefab_Check.png");          // front three-quarter (riders face +Z)
                Shot(new Vector3(0.9f, 0.6f, -0.8f), "DigiPhant_Prefab_Check_Rear.png");     // rear three-quarter (cape, rear coaches)
                // close-up of rows 1-2
                var giraffes = go.GetComponentsInChildren<DigiPhant.GiraffeSeatedIdle>(true);
                if (giraffes.Length > 0)
                {
                    Bounds near = new Bounds(giraffes[0].transform.position, Vector3.one);
                    foreach (var r in rs)
                        if (r.bounds.center.z - go.transform.position.z > giraffes.Min(g => g.transform.position.z) - go.transform.position.z - 1.5f) near.Encapsulate(r.bounds);
                    float rr = near.extents.magnitude;
                    cam.transform.position = near.center + new Vector3(-0.55f, 0.35f, 1f).normalized * (rr / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.85f);
                    cam.transform.rotation = Quaternion.LookRotation(near.center - cam.transform.position);
                    RenderCameraToPng(cam, PreviewDir + "/DigiPhant_Prefab_Check_Riders.png", 1400, 900);
                    Log("  picture: " + PreviewDir + "/DigiPhant_Prefab_Check_Riders.png");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(studio);
                foreach (var o in temp) if (o) UnityEngine.Object.DestroyImmediate(o);
                EditorSceneManager.CloseScene(studioScene, true);
            }
        }

        static void RenderCameraToPng(Camera cam, string file, int W, int H)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var ldr = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.enabled = true; cam.allowHDR = true; cam.targetTexture = rt;
            try { cam.Render(); cam.Render(); } catch (Exception e) { Log("  render error " + file + ": " + e.Message); }
            var prev = RenderTexture.active;   // before the Blit (it makes ldr active): releasing an active texture logs a warning
            Graphics.Blit(rt, ldr);
            RenderTexture.active = ldr;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev == rt || prev == ldr ? null : prev;
            cam.targetTexture = null; cam.enabled = false;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            ldr.Release(); UnityEngine.Object.DestroyImmediate(ldr);
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }

        // ------------------------------------------------------------------ helpers
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static UnityEngine.Object Persist(UnityEngine.Object o, string sub, string ext, Dictionary<UnityEngine.Object, UnityEngine.Object> done)
        {
            if (done.TryGetValue(o, out var d)) return d;
            EnsureFolder(OutDir + "/" + sub);
            string safe = string.Concat((o.name.Length > 0 ? o.name : "Unnamed").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = AssetDatabase.GenerateUniqueAssetPath(OutDir + "/" + sub + "/" + safe + ext);
            var copy = UnityEngine.Object.Instantiate(o);
            copy.name = o.name;
            AssetDatabase.CreateAsset(copy, path);
            done[o] = copy;
            return copy;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static string V(Vector3 v) => "(" + v.x.ToString("0.###") + ", " + v.y.ToString("0.###") + ", " + v.z.ToString("0.###") + ")";

        static readonly System.Text.RegularExpressions.Regex KeyName = new System.Text.RegularExpressions.Regex(
            @"^(Coach \d.*|Row \d|.*Track Pivot|.*Seat Anchor|.*Footrest|Circus Giraffe \d|Seated Elephant Preview|Winter Circus Train|Circus Elephant|Felt Head|Button Eye|Body|Head|Cape|Elephant_mesh)$");

        static bool IsKey(Transform t, int depth)
        {
            if (depth <= 1 || PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) || KeyName.IsMatch(t.name)) return true;
            foreach (var c in t.GetComponents<Component>())
                if (c is MonoBehaviour || c is Animator ||
                    (c is SkinnedMeshRenderer && !PrefabUtility.IsPartOfPrefabInstance(t.gameObject))) return true;   // model parts are summarised at the model root
            return false;
        }

        /// <summary>Condensed tree: key nodes only, each printed at its depth; skipped levels appear as ".../".</summary>
        static void DumpKey(Transform t, int depth, StringBuilder sb, Transform lastShown, int shownDepth = -1)
        {
            if (IsKey(t, depth))
            {
                int d = t == lastShown ? depth : shownDepth + 1;
                var tmp = new StringBuilder();
                DumpHierarchy(t, d, tmp, null, (x, _) => x == t);
                string line = tmp.ToString().TrimEnd('\n', '\r');
                if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                {
                    var skinned = t.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    var meshes = t.GetComponentsInChildren<MeshRenderer>(true);
                    if (skinned.Length + meshes.Length > 0)
                        line += "  [inside: " + skinned.Length + " skinned (" + skinned.Count(r => r.enabled) + " enabled), " + meshes.Length + " mesh renderers (" + meshes.Count(r => r.enabled) + " enabled)]";
                }
                if (t.parent != null && t.parent != lastShown && t != lastShown)
                {
                    var rel = new List<string>();
                    for (var p = t.parent; p != null && p != lastShown; p = p.parent) rel.Add(p.name);
                    rel.Reverse();
                    line = new string(' ', d * 2) + ".../" + (rel.Count > 3 ? ".../" + string.Join("/", rel.Skip(rel.Count - 2)) : string.Join("/", rel)) + "/" + line.TrimStart();
                }
                sb.AppendLine(line);
                lastShown = t; shownDepth = d;
            }
            for (int i = 0; i < t.childCount; i++) DumpKey(t.GetChild(i), depth + 1, sb, lastShown, shownDepth);
        }

        static void DumpHierarchy(Transform t, int depth, StringBuilder sb, HashSet<Transform> keep, Func<Transform, int, bool> filter)
        {
            if (filter != null && !filter(t, depth)) return;
            var comps = new List<string>();
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null) { comps.Add("<missing script>"); continue; }
                if (c is Transform) continue;
                string s = c.GetType().Name;
                if (c is MeshFilter mf) s += "(" + (mf.sharedMesh ? mf.sharedMesh.name + " @" + AssetPathOrBuiltin(mf.sharedMesh) : "none") + ")";
                else if (c is SkinnedMeshRenderer sm) s += "(" + (sm.sharedMesh ? sm.sharedMesh.name + " @" + AssetPathOrBuiltin(sm.sharedMesh) : "none") + ", bones " + sm.bones.Length + ", root " + (sm.rootBone ? sm.rootBone.name : "-") + ", mats " + string.Join("+", sm.sharedMaterials.Select(m => m ? m.name : "none")) + (sm.enabled ? "" : ", disabled") + ")";
                else if (c is Renderer r) s += "(" + string.Join("+", r.sharedMaterials.Select(m => m ? m.name : "none")) + (r.enabled ? "" : ", disabled") + ")";
                else if (c is Behaviour b && !b.enabled) s += "(disabled)";
                comps.Add(s);
            }
            string prefab = PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) ? "  <prefab " + AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)) + ">" : "";
            sb.AppendLine(new string(' ', depth * 2) + t.name + (t.gameObject.activeSelf ? "" : " [inactive]") + "  pos " + V(t.localPosition) + " rot " + V(t.localEulerAngles)
                + (t.localScale != Vector3.one ? " scale " + V(t.localScale) : "") + (comps.Count > 0 ? "  {" + string.Join(", ", comps) + "}" : "") + prefab);
            for (int i = 0; i < t.childCount; i++) DumpHierarchy(t.GetChild(i), depth + 1, sb, keep, filter);
        }

        static string AssetPathOrBuiltin(UnityEngine.Object o)
        {
            string p = AssetDatabase.GetAssetPath(o);
            return string.IsNullOrEmpty(p) ? "(scene-embedded)" : p;
        }

        static string Describe(UnityEngine.Object o, HashSet<Transform> keep)
        {
            if (o == null) return "None";
            if (EditorUtility.IsPersistent(o))
            {
                string p = AssetDatabase.GetAssetPath(o);
                return "asset " + o.GetType().Name + " '" + o.name + "' @ " + p;
            }
            Transform t = o is Component c ? c.transform : o is GameObject g ? g.transform : null;
            if (t == null) return "scene " + o.GetType().Name + " '" + o.name + "'";
            bool inside = keep.Contains(t);
            return (inside ? "" : "EXTERNAL ") + o.GetType().Name + " '" + PathOf(t) + "'";
        }

        static void DumpSerialized(UnityEngine.Object target, StringBuilder sb, HashSet<Transform> keep, Dictionary<string, string> refs, string ownerPath)
        {
            var so = new SerializedObject(target);
            var it = so.GetIterator();
            bool enter = true;
            int lines = 0;
            while (it.NextVisible(enter))
            {
                enter = true;
                if (it.name == "m_Script") { sb.AppendLine("script: " + AssetDatabase.GetAssetPath(it.objectReferenceValue)); continue; }
                string indent = new string(' ', it.depth * 2);
                string val;
                switch (it.propertyType)
                {
                    case SerializedPropertyType.ObjectReference:
                        val = Describe(it.objectReferenceValue, keep);
                        refs[ownerPath + "|" + target.GetType().Name + "|" + it.propertyPath] = val;
                        break;
                    case SerializedPropertyType.Integer: val = it.intValue.ToString(); break;
                    case SerializedPropertyType.Boolean: val = it.boolValue.ToString(); break;
                    case SerializedPropertyType.Float: val = it.floatValue.ToString("0.####"); break;
                    case SerializedPropertyType.String: val = "\"" + it.stringValue + "\""; break;
                    case SerializedPropertyType.Enum: val = it.enumValueIndex >= 0 && it.enumValueIndex < it.enumDisplayNames.Length ? it.enumDisplayNames[it.enumValueIndex] : it.intValue.ToString(); break;
                    case SerializedPropertyType.Vector2: val = it.vector2Value.ToString("0.###"); break;
                    case SerializedPropertyType.Vector3: val = V(it.vector3Value); break;
                    case SerializedPropertyType.Vector4: val = it.vector4Value.ToString("0.###"); break;
                    case SerializedPropertyType.Quaternion: val = V(it.quaternionValue.eulerAngles) + " (euler)"; break;
                    case SerializedPropertyType.Color: val = it.colorValue.ToString(); break;
                    case SerializedPropertyType.ArraySize: val = it.intValue.ToString(); break;
                    case SerializedPropertyType.Generic: val = it.isArray ? "[" + it.arraySize + "]" : ""; break;
                    default: val = "(" + it.propertyType + ")"; break;
                }
                if (it.propertyType == SerializedPropertyType.ArraySize) continue;
                if (lines++ < 400) sb.AppendLine(indent + it.name + ": " + val);
                else if (lines == 402) sb.AppendLine(indent + "... (truncated)");
            }
        }
    }
}
