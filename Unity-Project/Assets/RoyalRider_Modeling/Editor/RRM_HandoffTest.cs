// Play-mode test of CutsceneCameraHandoff against the real DigiPhant ride (request "handoff-test").
// 1 baseline: without the handoff the ride pulls a displaced camera back (it really drives the camera every frame)
// 2 Begin(): the camera stays where the cutscene puts it, Cinemachine brain on, setup panel hidden (full screen)
// 3 End():   the follow camera is back at once, panel restored, the brain we added is gone
// Result: RRM_HANDOFF_TEST.txt in the project root; leaves Play mode when done.
using System.IO;
using System.Text;
using DigiPhant;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        static int htPhase = -1;
        static double htT;
        static Vector3 htFollowPos, htCutPos;
        static Quaternion htFollowRot;
        static CutsceneCameraHandoff htHandoff;
        static readonly StringBuilder htLog = new StringBuilder();
        static int htFails;
        static string HtPath => System.IO.Path.Combine(ProjectDir, "RRM_HANDOFF_TEST.txt");

        static void StartHandoffTest()
        {
            htLog.Clear(); htFails = 0; htPhase = 0; htT = EditorApplication.timeSinceStartup;
            htLog.AppendLine("handoff test " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            EditorApplication.update -= HandoffTestTick;
            EditorApplication.update += HandoffTestTick;
            SuspendCameraBridge();
            EditorApplication.isPlaying = true;
            Log("handoff-test: entering Play mode (result in RRM_HANDOFF_TEST.txt)");
        }

        static void HtCheck(bool ok, string what)
        {
            htLog.AppendLine((ok ? "  OK   " : "  FAIL ") + what);
            if (!ok) htFails++;
        }

        static void HandoffTestTick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (htPhase < 0) return;
            if (!EditorApplication.isPlaying) { if (now - htT > 60) HtFinish("timed out waiting for Play mode"); return; }
            var ride = Object.FindAnyObjectByType<DigiPhantLocomotion>();
            Camera cam = ride != null ? ride.followCamera : null;
            switch (htPhase)
            {
                case 0: // let the scene settle
                    if (now - htT < 4) return;
                    if (ride == null || cam == null) { HtFinish("no DigiPhantLocomotion with a followCamera in the scene"); return; }
                    htFollowPos = cam.transform.position; htFollowRot = cam.transform.rotation;
                    htLog.AppendLine($"  ride camera '{cam.name}' at {V(htFollowPos)}, followElephant={ride.followElephant}");
                    cam.transform.position = htFollowPos + Vector3.up * 25f;             // displace without the handoff
                    htPhase = 1; htT = now; return;
                case 1:
                    if (now - htT < 0.6) return;
                    HtCheck(Vector3.Distance(cam.transform.position, htFollowPos) < 0.05f,
                        $"baseline: the ride pulls a displaced camera back to its follow pose (now {Vector3.Distance(cam.transform.position, htFollowPos):F3} m away)");
                    htHandoff = new GameObject("RRM_HandoffTest").AddComponent<CutsceneCameraHandoff>();
                    htHandoff.Begin();
                    htCutPos = htFollowPos + new Vector3(6f, 9f, -6f);
                    cam.transform.SetPositionAndRotation(htCutPos, Quaternion.LookRotation(htFollowPos - htCutPos));
                    htPhase = 2; htT = now; return;
                case 2:
                    if (now - htT < 1.5) return;
                    HtCheck(Vector3.Distance(cam.transform.position, htCutPos) < 0.001f,
                        $"during Begin(): the camera stays on the cutscene shot for 1.5 s (moved {Vector3.Distance(cam.transform.position, htCutPos):F4} m)");
                    var brain = cam.GetComponent<CinemachineBrain>();
                    HtCheck(brain != null && brain.enabled, "during Begin(): CinemachineBrain is on the game camera");
                    HtCheck(!ride.followElephant, "during Begin(): DigiPhantLocomotion.followElephant is off");
                    bool panelHidden = true;
                    foreach (var c in Object.FindObjectsByType<DigiPhantController>()) panelHidden &= !c.showControls;
                    HtCheck(panelHidden && cam.rect.x < 0.001f, $"during Begin(): setup panel hidden, camera full screen (rect x={cam.rect.x:F3})");
                    HtCheck(htHandoff.CameraPreviewHidden, "during Begin(): webcam preview box hidden");
                    htHandoff.End();
                    htPhase = 3; htT = now; return;
                case 3:
                    if (now - htT < 0.3) return;
                    HtCheck(Vector3.Distance(cam.transform.position, htFollowPos) < 0.05f && Quaternion.Angle(cam.transform.rotation, htFollowRot) < 1f,
                        $"after End(): back on the follow camera ({Vector3.Distance(cam.transform.position, htFollowPos):F3} m, {Quaternion.Angle(cam.transform.rotation, htFollowRot):F2} deg from the start pose)");
                    HtCheck(ride.followElephant, "after End(): followElephant restored");
                    HtCheck(cam.GetComponent<CinemachineBrain>() == null, "after End(): the CinemachineBrain we added is removed");
                    bool panelBack = true;
                    foreach (var c in Object.FindObjectsByType<DigiPhantController>()) panelBack &= c.showControls;
                    HtCheck(panelBack, "after End(): setup panel shown again");
                    bool previewBack = false;
                    foreach (var pv in Object.FindObjectsByType<DigiPhantCameraPreview>()) previewBack |= pv.showPreview;
                    HtCheck(previewBack || Object.FindObjectsByType<DigiPhantCameraPreview>().Length == 0, "after End(): webcam preview shown again");
                    Object.Destroy(htHandoff.gameObject);
                    HtFinish(null); return;
            }
        }

        static void HtFinish(string error)
        {
            if (error != null) { htLog.AppendLine("  FAIL " + error); htFails++; }
            htLog.AppendLine(htFails == 0 ? "PASS" : $"FAILED ({htFails})");
            File.WriteAllText(HtPath, htLog.ToString());
            htPhase = -1;
            EditorApplication.update -= HandoffTestTick;
            EditorApplication.isPlaying = false;
        }
    }
}
