// RoyalRider_Modeling editor tools (our own files; nothing under Assets/DigiPhant or the WFT generator is changed).
// Trigger: write RRM_REQUEST.txt in the project root (next to Assets/). The editor polls it once a second,
// leaves Play mode if needed, runs the commands it contains, writes RRM_LOG.txt and deletes the request.
//   inspect  - print the Boss 2/3/4 stops, track height, ground, nearby objects and diamonds
//   import   - Blender -> Unity: FBX + material table -> prefabs, then place one beside each Boss 2/3/4 stop
//   place    - re-place the current prefabs (clearance checks) without rebuilding them
//   vending-legacy - the first C# generator (overwrites the Blender-made prefabs; kept for reference)
//   shots    - render preview images to Assets/RoyalRider_Modeling/Previews
//   export   - write the three machines into one .glb for Blender (RoyalRider_Modeling_Blender/)
//   fonts-setup - import settings + Chinese fallback for the game fonts (Silkscreen titles, Cormorant Garamond text)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WinterFairyTale;

namespace RoyalRiderModeling.EditorTools
{
    [InitializeOnLoad]
    public static partial class RRM_Tools
    {
        public const string ScenePath = "Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity";
        public const string Root = "Assets/RoyalRider_Modeling";
        static string ProjectDir => System.IO.Path.GetDirectoryName(Application.dataPath);
        static string RequestPath => System.IO.Path.Combine(ProjectDir, "RRM_REQUEST.txt");
        static string LogPath => System.IO.Path.Combine(ProjectDir, "RRM_LOG.txt");
        static double nextPoll;
        static readonly StringBuilder log = new StringBuilder();

        static RRM_Tools()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += st => { if (st == PlayModeStateChange.EnteredEditMode) RestoreCameraBridge(); };
        }

        // Automated Play-mode runs never start the camera (the gesture bridge would switch a camera on, possibly the
        // phone): autoStartBridge is turned off before Play and restored when the editor is back in Edit mode.
        const string BridgeKey = "RRM_SuspendedCameraBridge";
        public static void SuspendCameraBridge()
        {
            SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", true);
            foreach (var p in UnityEngine.Object.FindObjectsByType<DigiPhant.DigiPhantCameraPreview>(FindObjectsInactive.Include))
            {
                if (!p.autoStartBridge) continue;
                p.autoStartBridge = false;
                SessionState.SetString(BridgeKey, SessionState.GetString(BridgeKey, "") + PathOf(p.transform) + ";");
            }
        }

        static void RestoreCameraBridge()
        {
            SessionState.EraseBool("DigiPhant.SkipOpeningForSceneTest");
            string ids = SessionState.GetString(BridgeKey, "");
            if (ids.Length == 0) return;
            foreach (var p in UnityEngine.Object.FindObjectsByType<DigiPhant.DigiPhantCameraPreview>(FindObjectsInactive.Include))
                if (ids.Contains(PathOf(p.transform) + ";")) p.autoStartBridge = true;
            SessionState.EraseString(BridgeKey);
        }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(RequestPath)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
                return;
            }
            string req;
            try
            {
                req = File.ReadAllText(RequestPath);
                // first pass: import changed scripts (Unity only auto-refreshes when its window gets focus);
                // a recompile reloads this class, and the next poll runs the request with the new code
                if (!req.Contains("refreshed"))
                {
                    File.WriteAllText(RequestPath, req.TrimEnd() + "\nrefreshed");
                    AssetDatabase.Refresh();
                    return;
                }
                File.Delete(RequestPath);
            }
            catch (Exception e) { Debug.LogWarning("RRM request: " + e.Message); return; }
            if (EditorUtility.scriptCompilationFailed)
            {
                File.WriteAllText(LogPath, "COMPILE FAILED - nothing was run (old code is still loaded); see the Unity console\n");
                return;
            }
            Run(req);
        }

        [MenuItem("Tools/RoyalRider Modeling/Import vending machines from Blender")]
        static void MenuImport() => Run("import shots");
        [MenuItem("Tools/RoyalRider Modeling/Export vending machines for Blender (.glb)")]
        static void MenuExport() => Run("export");
        [MenuItem("Tools/RoyalRider Modeling/Inspect boss stops")]
        static void MenuInspect() => Run("inspect");

        static void Run(string req)
        {
            log.Clear();
            Log("RRM run " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " request: " + req.Trim());
            try
            {
                if (EditorSceneManager.GetActiveScene().path != ScenePath)
                {
                    EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
                var cmds = new HashSet<string>(req.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries));
                if (cmds.Contains("live-first-shop"))
                    EditorApplication.ExecuteMenuItem("Tools/RoyalRider Modeling/Test first water shop with webcam");
                if (cmds.Contains("inspect")) Inspect();
                if (cmds.Contains("vending-legacy")) BuildVending();   // old C# generator: overwrites the Blender prefabs
                if (cmds.Contains("import")) { ImportFromBlender(); PlaceVending(); }
                if (cmds.Contains("place")) PlaceVending();
                if (cmds.Contains("shots")) Shots();
                if (cmds.Contains("export")) ExportGlb();
                if (cmds.Contains("packages")) InstallCutscenePackages();
                if (cmds.Contains("handoff-test")) StartHandoffTest();
                if (cmds.Contains("inspect-ending")) InspectEnding();
                if (cmds.Contains("import-elephant")) ImportStandingElephant();
                if (cmds.Contains("ending-layout")) EndingLayoutShots();
                if (cmds.Contains("ring-profile")) RingProfile();
                if (cmds.Contains("ring-map")) RingMap();
                if (cmds.Contains("ring-probe")) RingProbe();
                if (cmds.Contains("plaza-search")) PlazaSearch();
                if (cmds.Contains("entrance-profile")) EntranceProfile();
                if (cmds.Contains("hall-map")) HallClearance(out _, out _, out _, out _, true);
                if (cmds.Contains("fonts-setup")) FontsSetup();
                if (cmds.Contains("ending-setup")) EndingSetup();
                if (cmds.Contains("ending-test")) StartEndingTest();
                if (cmds.Contains("ending-watch")) StartEndingWatch();
                if (cmds.Contains("ending-plan")) StartEndingPlan();
                if (cmds.Contains("export-ending-ref")) StartEndingRefExport();
                Log("DONE");
            }
            catch (Exception e) { Log("FAIL " + e); }
            File.WriteAllText(LogPath, log.ToString());
            AssetDatabase.Refresh();
        }

        public static void Log(string s) { log.AppendLine(s); }
        static string V(Vector3 v) => $"({v.x:F2},{v.y:F2},{v.z:F2})";

        // ---------- scene queries ----------

        public static CoasterTrack Track()
        {
            CoasterTrack best = null;
            foreach (var t in UnityEngine.Object.FindObjectsByType<CoasterTrack>(FindObjectsInactive.Include))
                if (best == null || t.points.Count > best.points.Count) best = t;
            return best;
        }

        public struct Frame { public Vector3 p, fwd, up, right; }
        public static Frame At(CoasterTrack t, float s)
        {
            t.Evaluate(s, out var p, out var q);
            var f = new Frame { p = p, fwd = q * Vector3.forward, up = q * Vector3.up };
            f.right = Vector3.Cross(f.up, f.fwd).normalized;
            return f;
        }

        // Renderers that belong to the static world (not the train, riders, bosses or our own machines).
        public static bool IsMoving(Transform tr)
        {
            for (var x = tr; x != null; x = x.parent)
            {
                string n = x.name;
                if (n.StartsWith("Train") || n.Contains("DigiPhant") || n.Contains("Coach") || n.StartsWith("Boss_")
                    || n.StartsWith("RRM_") || n.Contains("Diamond") || n.Contains("Camera") || n.StartsWith("Cam"))
                    return true;
            }
            return false;
        }

        // Highest static surface under (x,z), below maxY. Brute force over mesh triangles (no colliders in the scene).
        public static float GroundY(float x, float z, float maxY, out string what)
        {
            what = "none";
            float best = float.NegativeInfinity;
            var o = new Vector3(x, maxY, z);
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled || mf.sharedMesh == null || IsMoving(mf.transform)) continue;
                var b = r.bounds;
                if (x < b.min.x || x > b.max.x || z < b.min.z || z > b.max.z || b.min.y > maxY) continue;
                if (r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 2450) continue; // skip glass/glow/particles
                var m = mf.sharedMesh;
                if (!m.isReadable) continue;
                var vs = m.vertices; var tris = m.triangles;
                var M = mf.transform.localToWorldMatrix;
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 a = M.MultiplyPoint3x4(vs[tris[i]]), bb = M.MultiplyPoint3x4(vs[tris[i + 1]]), c = M.MultiplyPoint3x4(vs[tris[i + 2]]);
                    if (RayDown(o, a, bb, c, out float y) && y > best && y <= maxY) { best = y; what = mf.name; }
                }
            }
            return best;
        }

        static bool RayDown(Vector3 o, Vector3 a, Vector3 b, Vector3 c, out float y)
        {
            y = 0;
            // barycentric test in XZ
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-9f) return false;
            float l1 = ((b.z - c.z) * (o.x - c.x) + (c.x - b.x) * (o.z - c.z)) / d;
            float l2 = ((c.z - a.z) * (o.x - c.x) + (a.x - c.x) * (o.z - c.z)) / d;
            float l3 = 1 - l1 - l2;
            if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) return false;
            y = l1 * a.y + l2 * b.y + l3 * c.y;
            return true;
        }

        // ---------- inspect ----------

        static void Inspect()
        {
            var t = Track();
            if (t == null) { Log("FAIL no CoasterTrack"); return; }
            Log($"track {t.name} length={t.length:F1} points={t.points.Count} spacing={t.spacing} closed={t.closedLoop}");
            foreach (var sec in t.sections)
                Log($"  section {sec.kind,-8} {sec.label,-28} boss={sec.boss,-7} s={sec.start:F1}..{sec.end:F1} stage={V(sec.stagePosition)}");
            var diamonds = new List<Transform>();
            foreach (var d in UnityEngine.Object.FindObjectsByType<CollectibleDiamond>(FindObjectsInactive.Include)) diamonds.Add(d.transform);
            Log($"diamonds: {diamonds.Count}");
            foreach (var a in UnityEngine.Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include))
            {
                var bnds = new Bounds(a.transform.position, Vector3.zero);
                foreach (var r in a.GetComponentsInChildren<Renderer>(true)) bnds.Encapsulate(r.bounds);
                Log($"boss {a.bossId} order={a.order} pos={V(a.transform.position)} fwd={V(a.transform.forward)} station={a.stationStart:F1}..{a.stationEnd:F1} bounds c={V(bnds.center)} size={V(bnds.size)}");
            }
            foreach (var sec in t.sections)
            {
                if (sec.kind != "stop" || string.IsNullOrEmpty(sec.boss) || sec.boss == "coal") continue;
                var f = At(t, sec.end);
                Log($"\n== stop {sec.boss} end s={sec.end:F1} p={V(f.p)} fwd={V(f.fwd)} up={V(f.up)} right={V(f.right)}");
                Vector3 st = sec.stagePosition;
                Log($"   stage {V(st)} lateral={Vector3.Dot(st - f.p, f.right):F2} along={Vector3.Dot(st - f.p, f.fwd):F2} dy={st.y - f.p.y:F2}");
                foreach (float lat in new[] { -6f, -4f, -3f, 0f, 3f, 4f, 6f })
                    foreach (float al in new[] { -8f, -4f, 0f, 4f })
                    {
                        var q = f.p + f.right * lat + f.fwd * al;
                        float g = GroundY(q.x, q.z, f.p.y + 3f, out string w);
                        Log($"   ground lat={lat,4} along={al,3}: y={g:F2} (track y {f.p.y:F2}) on {w}");
                    }
                var near = new List<string>();
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>())
                {
                    if (!r.enabled || IsMoving(r.transform)) continue;
                    var b = r.bounds;
                    if (b.SqrDistance(f.p) > 9f * 9f) continue;
                    if (b.size.magnitude > 60f) continue;
                    near.Add($"{Vector3.Distance(b.ClosestPoint(f.p), f.p):F1}m {PathOf(r.transform)} c={V(b.center)} size={V(b.size)}");
                }
                near.Sort();
                Log("   near (<9 m):");
                foreach (var n in near) Log("     " + n);
                foreach (var d in diamonds)
                    if (Vector3.Distance(d.position, f.p) < 14f)
                        Log($"   diamond lat={Vector3.Dot(d.position - f.p, f.right):F2} along={Vector3.Dot(d.position - f.p, f.fwd):F2} dy={Vector3.Dot(d.position - f.p, f.up):F2}");
            }
        }

        public static string PathOf(Transform t)
        {
            string s = t.name;
            for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }
    }
}
