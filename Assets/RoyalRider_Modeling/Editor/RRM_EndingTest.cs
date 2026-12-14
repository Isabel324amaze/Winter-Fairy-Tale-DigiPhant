// Ending cutscene: scene setup + play-mode test.
//   ending-setup : RRM_Ending object in the Modeling scene (EndingSequence + CutsceneCameraHandoff), references wired, scene saved
//   ending-test  : the train is put at the castle station (railStartDistance, restored afterwards), every boss made a friend,
//                  the ending is played once; every frame each character / the camera is tested against the hall, the
//                  train and each other, frames are captured to Previews/RRM_Ending_*.png, result in RRM_ENDING_TEST.txt
using System.Collections.Generic;
using System.IO;
using System.Text;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        static void EndingSetup()
        {
            var go = GameObject.Find("RRM_Ending");
            if (go == null) go = new GameObject("RRM_Ending");
            var seq = go.GetComponent<EndingSequence>(); if (seq == null) seq = go.AddComponent<EndingSequence>();
            var hand = go.GetComponent<CutsceneCameraHandoff>(); if (hand == null) hand = go.AddComponent<CutsceneCameraHandoff>();
            hand.returnCameraOnEnd = false;
            seq.standingElephantPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StandingElephantFbx);
            seq.bakedAnimation = AssetDatabase.LoadAssetAtPath<TextAsset>(EndingAnimJson);
            var flame = GameObject.Find("Castle_PartyCandleFlame");
            seq.flameMesh = flame != null && flame.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
            var grid = StaticTris(new Vector3(0f, 30f, 174f), 8f);
            float ringY = SurfaceY(grid, seq.ringCentre.x, seq.ringCentre.z, 31f, false, out _);
            seq.ringCentre.y = ringY; seq.elephantLanding.y = SurfaceY(grid, seq.elephantLanding.x, seq.elephantLanding.z, 31f, false, out _);
            EditorSceneManager.MarkSceneDirty(go.scene);
            EditorSceneManager.SaveScene(go.scene);
            Log($"ending setup: baked animation {(seq.bakedAnimation ? EndingAnimJson : "MISSING (procedural fallback)")}");
            Log($"ending setup: RRM_Ending ready (elephant prefab {(seq.standingElephantPrefab ? "ok" : "MISSING")}, flame mesh {(seq.flameMesh ? seq.flameMesh.name + (seq.flameMesh.isReadable ? " readable" : " NOT readable") : "MISSING")}), ring floor y {ringY:F2}, landing y {seq.elephantLanding.y:F2}; scene saved");
        }

        // ---------------------------------------------------------------------------------------- play-mode test
        static int etPhase = -1;
        static double etT;
        static float etSavedStart; static bool etSavedAuto, etSavedForce;
        static readonly StringBuilder etLog = new StringBuilder();
        static TriGrid etStatic; static List<Tri> etTrain;
        const string EndingAnimJson = "Assets/RoyalRider_Modeling/Animation/EndingAnim.json";
        static readonly float[] etCapturesProcedural = { 1.8f, 4.3f, 8.3f, 10.7f, 11.75f, 14.2f, 18.3f, 21.2f, 23.0f, 25.6f };
        static readonly float[] etCapturesBaked = { 1.6f, 4.0f, 6.5f, 8.4f, 11.0f, 12.9f, 13.6f, 14.1f, 14.5f, 15.3f, 16.3f, 18.6f, 21.0f, 23.0f, 24.6f, 27.6f, 30.6f, 33.4f };   // stand up, bar folds, bridge, walk out, ring, dance, title
        static float[] etCaptures = etCapturesBaked;
        static bool etBaked;
        static int etNextCapture;
        static readonly Dictionary<string, float> etMinStatic = new Dictionary<string, float>(), etMinTrain = new Dictionary<string, float>();
        static readonly Dictionary<string, string> etWhere = new Dictionary<string, string>();
        static float etMinPair = float.MaxValue, etMinCam = float.MaxValue; static string etPairWhere = "", etCamWhere = "";
        static Vector3[] etHalf;

        static string EtPath => System.IO.Path.Combine(ProjectDir, "RRM_ENDING_TEST.txt");

        static void StartEndingTest()
        {
            var loco = Object.FindAnyObjectByType<DigiPhantLocomotion>();
            var seq = Object.FindAnyObjectByType<EndingSequence>();
            if (loco == null || seq == null) { Log("FAIL ending-test: need DigiPhantLocomotion and RRM_Ending (run ending-setup)"); return; }
            etSavedStart = loco.railStartDistance; etSavedAuto = seq.autoStart; etSavedForce = seq.forceCompanions;
            loco.railStartDistance = loco.railTrack.length - 0.2f;   // start parked at the castle station
            seq.autoStart = false; seq.forceCompanions = true;
            etLog.Clear(); etMinStatic.Clear(); etMinTrain.Clear(); etWhere.Clear();
            etMinPair = etMinCam = float.MaxValue; etNextCapture = 0; etStatic = null; etTrain = null; etExtraFails = 0; etBaked = false; etBridgeChecked = false;
            etLog.AppendLine("ending test " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            etPhase = 0; etT = EditorApplication.timeSinceStartup;
            EditorApplication.update -= EndingTestTick; EditorApplication.update += EndingTestTick;
            SuspendCameraBridge();
            EditorApplication.isPlaying = true;
            Log("ending-test: entering Play mode (result in RRM_ENDING_TEST.txt, frames in " + PreviewDir + ")");
        }

        static void EndingTestTick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (etPhase < 0) return;
            if (etPhase == 9)
            {
                if (EditorApplication.isPlaying) return;
                var loco = Object.FindAnyObjectByType<DigiPhantLocomotion>();
                var seq = Object.FindAnyObjectByType<EndingSequence>();
                if (loco != null) loco.railStartDistance = etSavedStart;
                if (seq != null) { seq.autoStart = etSavedAuto; seq.forceCompanions = etSavedForce; }
                etPhase = -1; EditorApplication.update -= EndingTestTick;
                return;
            }
            if (!EditorApplication.isPlaying) { if (now - etT > 90) EtFinish("timed out waiting for Play mode"); return; }
            var s = Object.FindAnyObjectByType<EndingSequence>();
            if (s == null) { EtFinish("EndingSequence missing in Play mode"); return; }
            if (etPhase == 0)
            {
                if (now - etT < 3.0) return;
                etStatic = StaticTris(new Vector3(0f, 30.5f, 175f), 16f);
                etTrain = TrainTris();
                s.Play();
                etBaked = s.IsBaked;
                etCaptures = etBaked ? etCapturesBaked : etCapturesProcedural;
                if (etBaked)
                {
                    etLog.AppendLine($"  baked Blender animation: {s.BakedFriendCount} friends, {s.BakedBoneCount} elephant bones, duration {EndingSequence.Duration:F2} s");
                    HtCheck2(s.BakedFriendCount == 4, $"all four friends driven by the Blender keys ({s.BakedFriendCount})");
                    HtCheck2(s.BakedBoneCount == 42, $"all 42 elephant bones found in the StandingElephant prefab ({s.BakedBoneCount})");
                    HtCheck2(s.AlignResidual >= 0f && s.AlignResidual < 0.01f, $"StandingElephant torso placed on the Blender rig (RMS {s.AlignResidual * 100f:F2} cm)");
                    etLog.AppendLine("       " + s.AlignDetail);
                    HtCheck2(s.SeatMismatch < 0.02f, $"Unity seats = the seats the animation was made for (max {s.SeatMismatch * 100f:F2} cm)");
                    HtCheck2(s.BakedBarParts == 2, $"elephant seat lap bar found on the coach and driven by the Blender hinge ({s.BakedBarParts} of 2 parts)");
                    HtCheck2(s.BakedBridge == null, "elephant exit has no stairs or bridge");
                }
                etHalf = new Vector3[s.ActorCount];
                for (int i = 0; i < s.ActorCount; i++)
                {
                    s.GetActor(i, out var name, out var t, out float foot, out bool ele);
                    etHalf[i] = ele ? new Vector3(0.70f, 0.82f, 0.54f) : CuteHalf(t, foot);
                    etLog.AppendLine($"  actor {name}: half extents {V(etHalf[i])}, foot offset {foot:F3}");
                }
                etLog.AppendLine($"  obstacles: {etStatic.tris.Count} hall triangles, {etTrain.Count} train triangles; captures at {string.Join(", ", etCaptures)} s");
                etPhase = 1; return;
            }
            float clock = s.Clock;
            // characters vs hall / train (box test, procedural version only: the baked animation is checked mesh by mesh
            // in Blender - EndingRef/clearance.txt - and its playback is compared with Blender at the end)
            var boxes = new Obb[s.ActorCount]; var active = new bool[s.ActorCount];
            for (int i = 0; i < s.ActorCount; i++)
            {
                s.GetActor(i, out var name, out var t, out float foot, out bool ele);
                if (etBaked) break;
                if (!t.gameObject.activeInHierarchy || (ele && !s.IsStanding)) continue;
                if (s.IsSeatedPhase(i, clock)) continue;                       // sitting in the coach is by design
                float feet = t.position.y - foot;
                var h = etHalf[i];
                boxes[i] = new Obb { c = new Vector3(t.position.x, feet + 0.02f + h.y, t.position.z), ax = t.right, ay = Vector3.up, az = t.forward, h = h };
                active[i] = true;
                string phase = EndingSequence.PhaseAt(clock);
                float ds = StaticClearance(boxes[i], etStatic, feet + 0.20f, false, out string who);   // rims under 0.20 m are stepped over
                string key = name;
                if (!etMinStatic.ContainsKey(key) || ds < etMinStatic[key]) { etMinStatic[key] = ds; etWhere[key + "/s"] = $"{who} at {clock:F2} s ({phase}) feet y {feet:F2}"; }
                float dt = float.MaxValue; string tw = "";
                foreach (var tr in etTrain)
                {
                    if (tr.bb.max.y <= feet + 0.01f) continue;
                    if (!tr.bb.Intersects(new Bounds(boxes[i].c, Vector3.one * 4f))) continue;
                    float d = ObbTri(boxes[i], tr.a, tr.b, tr.c);
                    if (d < dt) { dt = d; tw = tr.who; }
                }
                if (!etMinTrain.ContainsKey(key) || dt < etMinTrain[key]) { etMinTrain[key] = dt; etWhere[key + "/t"] = $"{tw} at {clock:F2} s ({phase})"; }
            }
            for (int i = 0; i < boxes.Length; i++)
                for (int j = i + 1; j < boxes.Length; j++)
                {
                    if (!active[i] || !active[j]) continue;
                    float d = ObbObb(boxes[i], boxes[j]);
                    if (d < etMinPair) { s.GetActor(i, out var a, out _, out _, out _); s.GetActor(j, out var b, out _, out _, out _); etMinPair = d; etPairWhere = $"{a}/{b} at {clock:F2} s ({EndingSequence.PhaseAt(clock)})"; }
                }
            // camera inside geometry?
            var cam = Camera.main;
            if (cam != null)
            {
                var co = new Obb { c = cam.transform.position, ax = Vector3.right, ay = Vector3.up, az = Vector3.forward, h = Vector3.one * 0.12f };
                float dc = StaticClearance(co, etStatic, float.NegativeInfinity, false, out string cw);
                if (dc < etMinCam) { etMinCam = dc; etCamWhere = $"{cw} at {clock:F2} s, camera {V(cam.transform.position)}"; }
            }
            if (etBaked && clock > 11.8f && clock < 14f && !etBridgeChecked)
            {
                etBridgeChecked = true;
                int walkers = 0;
                foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (root.activeInHierarchy && root.name.EndsWith(" walking path")) walkers++;
                HtCheck2(walkers >= 4, $"four boss gait models active after exiting ({walkers})");
            }
            // captures
            if (etNextCapture < etCaptures.Length && clock >= etCaptures[etNextCapture])
            {
                Capture($"Ending_{etNextCapture:00}_{EndingSequence.PhaseAt(clock).Replace(' ', '_')}", cam);
                etNextCapture++;
            }
            if (clock >= EndingSequence.Duration)
            {
                if (etBaked)
                {
                    float err = s.BakedBoundsError(out string detail);
                    HtCheck2(err < 0.02f, $"post-landing elephant mesh in Unity matches Blender (worst bounds error {err * 100f:F1} cm:{detail})");

                }
                EtFinish(null);
            }
        }

        static int etExtraFails;
        static bool etBridgeChecked;
        static void HtCheck2(bool ok, string what)
        {
            etLog.AppendLine((ok ? "  OK   " : "  FAIL ") + what);
            if (!ok) etExtraFails++;
        }

        static Vector3 CuteHalf(Transform t, float foot)
        {
            var b = new Bounds(t.position, Vector3.zero); bool first = true;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            return new Vector3(Mathf.Max(0.15f, b.extents.x), Mathf.Max(0.3f, b.extents.y), Mathf.Max(0.15f, b.extents.z));
        }

        // triangles of the train (coaches, giraffes) where it stands now; the riding elephant and the friends are left out
        static List<Tri> TrainTris()
        {
            var list = new List<Tri>();
            var train = GameObject.Find("Elephant Travel");
            if (train == null) return list;
            var tmp = new Mesh();
            foreach (var r in train.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                string p = PathOf(r.transform);
                if (p.Contains("Circus Elephant") || p.Contains("collective puppet") || p.Contains("Seated Elephant Preview") || p.Contains("CuteForm")) continue;
                Mesh m = null; Matrix4x4 M = r.transform.localToWorldMatrix;
                if (r is SkinnedMeshRenderer smr) { smr.BakeMesh(tmp, false); m = tmp; M = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one); }
                else if (r.TryGetComponent<MeshFilter>(out var mf)) m = mf.sharedMesh;
                if (!ReadMesh(m, out var vs, out var tris)) { var cs = Corners(AabbAsObb(r.bounds)); int[] q = { 0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3 }; for (int i = 0; i < q.Length; i += 3) list.Add(MakeTri(cs[q[i]], cs[q[i + 1]], cs[q[i + 2]], r.name + "(bounds)")); continue; }
                for (int i = 0; i < tris.Length; i += 3)
                    list.Add(MakeTri(M.MultiplyPoint3x4(vs[tris[i]]), M.MultiplyPoint3x4(vs[tris[i + 1]]), M.MultiplyPoint3x4(vs[tris[i + 2]]), r.name));
            }
            Object.DestroyImmediate(tmp);
            return list;
        }

        static void Capture(string name, Camera cam)
        {
            if (cam == null) return;
            const int W = 1600, H = 900;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var ldr = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prevTarget = cam.targetTexture; var prevRect = cam.rect;
            cam.targetTexture = rt; cam.rect = new Rect(0, 0, 1, 1);
            cam.Render();
            cam.targetTexture = prevTarget; cam.rect = prevRect;
            Graphics.Blit(rt, ldr);
            var prev = RenderTexture.active; RenderTexture.active = ldr;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(PreviewDir);
            File.WriteAllBytes(System.IO.Path.Combine(PreviewDir, "RRM_" + name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); ldr.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(ldr);
        }

        static void EtFinish(string error)
        {
            int fails = etExtraFails;
            if (error != null) { etLog.AppendLine("  FAIL " + error); fails++; }
            foreach (var kv in etMinStatic)
            {
                bool ok = kv.Value >= 0.02f;
                etLog.AppendLine($"  {(ok ? "OK  " : "FAIL")} {kv.Key} vs hall: min clearance {(kv.Value == float.MaxValue ? "nothing near" : kv.Value.ToString("F3") + " m")} ({etWhere[kv.Key + "/s"]})");
                if (!ok) fails++;
            }
            foreach (var kv in etMinTrain)
            {
                bool ok = kv.Value >= 0.02f;
                etLog.AppendLine($"  {(ok ? "OK  " : "FAIL")} {kv.Key} vs train: min clearance {(kv.Value == float.MaxValue ? "nothing near" : kv.Value.ToString("F3") + " m")} ({etWhere[kv.Key + "/t"]})");
                if (!ok) fails++;
            }
            bool pairOk = etBaked || etMinPair >= 0.02f;
            if (!etBaked) etLog.AppendLine($"  {(pairOk ? "OK  " : "FAIL")} characters vs each other: min {(etMinPair == float.MaxValue ? "-" : etMinPair.ToString("F3") + " m")} ({etPairWhere})");
            if (!pairOk) fails++;
            bool camOk = etMinCam >= 0.05f;
            etLog.AppendLine($"  {(camOk ? "OK  " : "FAIL")} camera vs hall: min {(etMinCam == float.MaxValue ? "-" : etMinCam.ToString("F3") + " m")} ({etCamWhere})");
            if (!camOk) fails++;
            etLog.AppendLine($"  frames captured: {etNextCapture}");
            etLog.AppendLine(fails == 0 ? "PASS" : $"FAILED ({fails})");
            File.WriteAllText(EtPath, etLog.ToString());
            etPhase = 9;
            EditorApplication.isPlaying = false;
        }
        // ---------------------------------------------------------------------------------------- watch (request "ending-watch")
        // Play mode with the train parked at the castle station, every boss a friend, the ending played once; stays in
        // Play mode so it can be watched (stop Play to end). Settings are restored when Play mode ends.
        static int ewPhase = -1;
        static double ewT;
        static float ewSavedStart; static bool ewSavedAuto, ewSavedForce;
        static readonly float[] ewShotTimes = { 11.0f, 13.0f, 24.6f, 32.4f, 33.6f };   // birthday words, "!!", Happy Birthday, score rolling, Play Again
        static int ewShot;

        static void StartEndingWatch()
        {
            var loco = Object.FindAnyObjectByType<DigiPhantLocomotion>();
            var seq = Object.FindAnyObjectByType<EndingSequence>();
            if (loco == null || seq == null) { Log("FAIL ending-watch: need DigiPhantLocomotion and RRM_Ending (run ending-setup)"); return; }
            ewSavedStart = loco.railStartDistance; ewSavedAuto = seq.autoStart; ewSavedForce = seq.forceCompanions;
            loco.railStartDistance = loco.railTrack.length - 0.2f;
            seq.autoStart = false; seq.forceCompanions = true;
            ewPhase = 0; ewT = EditorApplication.timeSinceStartup; ewShot = 0;
            EditorApplication.update -= EndingWatchTick; EditorApplication.update += EndingWatchTick;
            SuspendCameraBridge();
            EditorApplication.isPlaying = true;
            Log("ending-watch: entering Play mode; the ending starts 3 s after the scene is up");
        }

        static void EndingWatchTick()
        {
            if (ewPhase < 0) return;
            double now = EditorApplication.timeSinceStartup;
            if (ewPhase == 0)
            {
                if (!EditorApplication.isPlaying) { if (now - ewT > 90) ewPhase = 2; return; }
                ewPhase = 1; ewT = now; return;
            }
            if (ewPhase == 1)
            {
                if (!EditorApplication.isPlaying) { ewPhase = 2; return; }
                if (now - ewT < 3.0) return;
                var s = Object.FindAnyObjectByType<EndingSequence>();
                if (s != null) s.Play();
                File.WriteAllText(System.IO.Path.Combine(ProjectDir, "RRM_ENDING_WATCH.txt"), "started " + System.DateTime.Now.ToString("HH:mm:ss") + $" duration {EndingSequence.Duration:F1} s, baked {(s != null && s.IsBaked)}\n");
                ewPhase = 3; return;
            }
            if (ewPhase == 3)
            {
                if (!EditorApplication.isPlaying) { ewPhase = 2; }
                else
                {
                    // Game view captures (with the English overlays) at the text moments, timed by the cutscene clock
                    var s = Object.FindAnyObjectByType<EndingSequence>();
                    if (s != null && ewShot < ewShotTimes.Length && s.Clock >= ewShotTimes[ewShot])
                    {
                        Directory.CreateDirectory(PreviewDir);
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(PreviewDir, $"RRM_Watch_{ewShot:00}_{ewShotTimes[ewShot]:F1}s.png"));
                        ewShot++;
                    }
                    return;
                }
            }
            if (ewPhase == 2)
            {
                var loco = Object.FindAnyObjectByType<DigiPhantLocomotion>();
                var seq = Object.FindAnyObjectByType<EndingSequence>();
                if (loco != null) loco.railStartDistance = ewSavedStart;
                if (seq != null) { seq.autoStart = ewSavedAuto; seq.forceCompanions = ewSavedForce; }
                ewPhase = -1; EditorApplication.update -= EndingWatchTick;
            }
        }
    }
}
