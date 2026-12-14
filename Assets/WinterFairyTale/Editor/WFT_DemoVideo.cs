// Winter Fairy Tale - demo video of the Snow Ridge five-level story (request file "demo-video").
// Steps the same runtime code as the ride-test (Manual drive, bosses, stage FX, party hall mood, claw) frame by frame in
// the editor, films it with a clone of a preview camera (URP post-processing on) and encodes an H.264 mp4 with
// UnityEditor.Media.MediaEncoder. English captions are drawn on the CPU over the bottom of each frame.
// Output: Recordings/WFT_SnowRidge_FiveLevels_Demo.mp4 (project root, outside Assets), stills in Temp/WFT_Demo/,
// log in WFT_DEMO_LOG.txt. The scene is reloaded afterwards: nothing is saved.
// Shader time (_Time: flames, ghost fire, sky) follows the real clock in edit mode; frames are paced to at least
// 1/30 s of real time, so those effects run faster only when a frame takes longer than that to render.
using System;
using System.Collections.Generic;
using System.IO;
using DigiPhant;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        public static void RunDemoVideo()
        {
            if (!PlayTestOpenMainScene()) { File.WriteAllText(Path.Combine(ProjectRoot, "WFT_DEMO_LOG.txt"), "the main scene has unsaved changes\nRESULT: FAIL\n"); return; }
            try { WFT_PlayTest.Demo(); }
            finally { EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); }
        }
    }

    static partial class WFT_PlayTest
    {
        const string DemoLog = "WFT_DEMO_LOG.txt";
        const string DemoFile = "Recordings/WFT_SnowRidge_FiveLevels_Demo.mp4";
        const string StillDir = "Temp/WFT_Demo";
        const int VW = 1280, VH = 720, FPS = 30, CapH = 132;
        const float DT = 1f / FPS;

        static MediaEncoder enc;
        static RenderTexture vHdr, vLdr, capRt;
        static Texture2D vTex, capTex;
        static Camera vCam, capCam;
        static GameObject vCamGo, capRoot;
        static Font capFont;
        static TextMesh capTitleTm, capSubTm;
        static int vFrames;
        static double vReal0, vRenderSum;
        static string capKey = "", stillName;
        static float capT, fade = 1f;
        static byte[] capMask;
        static readonly Dictionary<string, byte[]> capCache = new Dictionary<string, byte[]>();
        static readonly List<StageFX> demoFx = new List<StageFX>();
        static readonly List<ParticleSystem> demoPs = new List<ParticleSystem>();
        static PartyHallMood demoMood;
        static ClawRig demoClaw;
        static KitchenFight demoKitchen;
        static string title = "", sub = "";
        static Vector3 smLook;
        static bool smInit;

        static void DLine(string s) { try { File.AppendAllText(DemoLog, s + "\n"); } catch (Exception) { } }

        public static void Demo()
        {
            File.WriteAllText(DemoLog, "demo video " + DateTime.Now.ToString("HH:mm:ss") + " (builder " + WFT_Builder.Version + ")\n");
            File.WriteAllText(LogFile, "(demo video run - see " + DemoLog + ")\n");
            problems = 0; errors.Clear(); errorCounts.Clear(); simulated = true; simNow = 0f; phase = "demo";
            Application.logMessageReceived += OnLog;
            try
            {
                bridge = UnityEngine.Object.FindAnyObjectByType<DigiPhantTrackBridge>();
                if (bridge == null || bridge.director == null || bridge.track == null) { DLine("[FAIL] no DigiPhant train / director / track in the scene"); problems++; return; }
                director = bridge.director;
                foreach (var b in director.bosses)
                {
                    if (b == null) continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(b.gameObject))
                        PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(b.gameObject), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    b.Init();
                }
                director.Init();
                DiamondCollection.Rescan();
                var loco = bridge.locomotion; var ctrl = bridge.controller;
                costume = bridge.GetComponentInChildren<DigiPhantCostumeRig>();
                bridgeLate = bridge.GetComponent<DigiPhantTrackBridgeLate>();
                if (!PrepareRhythmInEditMode(loco)) { DLine("[FAIL] rhythm ride setup"); problems++; return; }
                bridge.Init();
                ctrl.performerCount = 1; ctrl.upperBodyOnly = true; ctrl.inputMode = InputMode.Camera;
                ctrl.ApplyControls(0f, DT);
                // the demo decides when a boss is beaten and when the walk is over
                bridge.driveFightSeconds = 1e6f; bridge.autoSkipWalk = false; bridge.revealAtFinish = false; bridge.showHud = false;
                loco.ResetPosition(); bridge.StartManualDrive();
                ctrl.ApplyControls(simNow, DT);
                bridge.Tick(0f);
                PrepareStage();
                OpenVideo();
                vReal0 = EditorApplication.timeSinceStartup;
                Sequence();
                DLine("frames " + vFrames + " (" + (vFrames / (float)FPS).ToString("F1") + " s), average render + encode " + (vRenderSum / Math.Max(1, vFrames) * 1000.0).ToString("F0") +
                      " ms per frame, real time " + (EditorApplication.timeSinceStartup - vReal0).ToString("F0") + " s");
            }
            catch (Exception e) { DLine("EXCEPTION " + e); problems++; }
            finally
            {
                CloseVideo();
                if (bridge != null && bridge.locomotion != null) bridge.locomotion.StopAnimation();
                Application.logMessageReceived -= OnLog;
                foreach (var e in errors) DLine("  console: " + e);
                if (File.Exists(DemoFile)) DLine("video " + DemoFile + " " + (new FileInfo(DemoFile).Length / 1048576f).ToString("F1") + " MB");
                DLine("RESULT: " + (problems == 0 && errors.Count == 0 ? "PASS" : "FAIL (" + problems + " problems, " + errors.Count + " console errors)"));
                simulated = false;
            }
        }

        // ------------------------------------------------------------------ the shot list
        static void Sequence()
        {
            var track = bridge.track;
            var coal = BossById("coal"); var giant = BossById("giant"); var ghost = BossById("ghost"); var candle = BossById("candle");
            fade = 0f;

            // 0 - title over the valley
            var c27 = TemplateCamera("Cam27"); var c01 = TemplateCamera("Cam01");
            var tc = c27 != null ? c27 : c01;
            Caption("Winter Fairy Tale  -  Snow Ridge", "Five-level story  |  scene demo, captured in Unity");
            Shot(4.5f, true, t => { fade = Mathf.Clamp01(t * 2f); Dolly(tc, t, 3.5f); });

            // 1 - kitchen: spray the stove fire, then beat the coal imp
            var c30 = TemplateCamera("Cam30");
            Caption("Level 1  |  Kitchen", "Spray water: the stove fire and its smoke die down");
            if (demoKitchen != null) demoKitchen.SetProgress(0f, 0f);
            stillName = "L1_kitchen_fire";
            Shot(1.2f, true, t => Dolly(c30, t * 0.15f, 1.6f));
            Shot(5.5f, true, t => { if (demoKitchen != null) demoKitchen.SetProgress(Mathf.Lerp(0f, 0.8f, t), 0.15f); Dolly(c30, 0.15f + t * 0.6f, 1.6f); });
            Caption("Level 1  |  Kitchen", "The coal imp is beaten - the fire is out and a new friend joins");
            bridge.DefeatBossAhead("demo");
            holdTrain = true;                                   // the riders still have to walk out to the train
            stillName = "L1_kitchen_victory";
            Shot(3.2f, true, t => Dolly(c30, 0.75f + t * 0.25f, 1.6f));

            // 2 - first-person walk out of the open front door to the train (the train waits)
            Caption("Level 1  |  Kitchen", "Walk out of the open front door to the train");
            stillName = "L1_victory_walk";
            WalkPath("L1_Path_VictoryWalk", 1.55f, 5f, 8f, true);

            // 3 - all aboard, ride to the forest
            var c26 = TemplateCamera("Cam26");
            Caption("All aboard", "The DigiPhant circus train, with the coal friend on board");
            stillName = "ride_board";
            Shot(2.5f, true, t => Dolly(c26, t, 0.8f));
            holdTrain = false;
            Caption("On to the forest", "Manual drive along the Snow Ridge track");
            stillName = "ride_to_forest";
            ShotUntil(() => bridge.WaitingForBoss && bridge.FrontS > 40f && Mathf.Abs(bridge.locomotion.CurrentSpeed) < 0.01f, 40f, t => FollowCam());
            Shot(0.6f, true, t => FollowCam());

            // 4 - forest: track closed, walk the bonfire maze, the campfire friend leads everyone out
            var c32 = TemplateCamera("Cam32"); var c34 = TemplateCamera("Cam34");
            Caption("Level 2  |  Forest", "Track closed ahead - everyone gets off and walks");
            stillName = "L2_dropoff_sign";
            Shot(3.5f, true, t => Dolly(c32, t, 1.5f));
            Caption("Level 2  |  Forest", "Into the bonfire maze");
            stillName = "L2_walk_in";
            WalkPath("L2_Path_WalkIn", 1.6f, 6f, 9f, true);
            Caption("Level 2  |  Forest", "Find the campfire friend somewhere in the maze");
            stillName = "L2_maze_overview";
            Shot(3.5f, true, t => Dolly(c34, t, 4f));
            Caption("Level 2  |  Forest", "The campfire friend lights the way out to the pickup station");
            stillName = "L2_lead_out";
            LeadOut(giant, "L2_Path_LeadOut", 6f, 9f);
            bridge.DefeatBossAhead("demo");
            DemoFrame(true, false);
            DemoFrame(true, false);
            bool skipped = bridge.SkipWalk();
            DLine("walk: SkipWalk " + skipped + ", train front now " + bridge.FrontS.ToString("F1") + " m");
            if (!skipped) problems++;

            // 5 - ride to the snow mine, into the tunnel
            Caption("Picked up", "On to the snow mine");
            stillName = "ride_pickup";
            ShotUntil(() => bridge.FrontS > 240f, 30f, t => FollowCam());
            Caption("Level 3  |  Mine", "Into the dark mine tunnel");
            stillName = "L3_tunnel";
            smInit = false;
            ShotUntil(() => bridge.WaitingForBoss && bridge.FrontS > 280f && Mathf.Abs(bridge.locomotion.CurrentSpeed) < 0.01f, 30f, t => NoseCam(track));
            var c36 = TemplateCamera("Cam36"); var c37 = TemplateCamera("Cam37");
            Caption("Level 3  |  Mine", "Mining hall: swing the claw to grab the glowing ore");
            stillName = "L3_claw";
            Shot(4.5f, true, t => Dolly(c36, t, 1.2f));
            Caption("Level 3  |  Mine", "The ghost lady waits in her alcove (purple ghost fire)");
            stillName = "L3_ghost";
            Shot(3.2f, true, t => Dolly(c37, t * 0.5f, 1.0f));
            bridge.DefeatBossAhead("demo");
            Caption("Level 3  |  Mine", "Ghost fire beaten - another friend climbs aboard");
            stillName = "L3_ghost_beaten";
            Shot(2.6f, true, t => Dolly(c37, 0.5f + t * 0.5f, 1.0f));

            // 6 - ride to the castle
            Caption("Up to the castle", "Out of the mountain and up the castle steps");
            stillName = "ride_castle";
            ShotUntil(() => bridge.FrontS > 445f, 40f, t => FollowCam());
            smInit = false;
            ShotUntil(() => bridge.WaitingForBoss && bridge.FrontS > 490f && Mathf.Abs(bridge.locomotion.CurrentSpeed) < 0.01f, 30f, t => ChaseCam());
            Shot(0.5f, true, t => ChaseCam());

            // 7 - the dark hall: the candle slides down the cake, the photo puzzle, lights on
            var c38 = HallCam(TemplateCamera("Cam38")); var c39 = c38;
            if (demoMood != null) demoMood.SetMood(0f, 0f);
            Caption("Level 4  |  Dark castle", "The party hall is dark...");
            stillName = "L4_dark_hall";
            Shot(3f, true, t => Dolly(c38, t * 0.4f, 0.8f));
            Caption("Level 4  |  Dark castle", "The candle friend slides down the cake to light the way");
            stillName = "L4_candle_slide";
            CandleSlide(candle, c38, "L4_Path_CandleSlide", 4.5f, 6.5f);
            Caption("Level 4  |  Dark castle", "Put the birthday photo back together");
            stillName = "L4_puzzle";
            PuzzleShot(c38, 3.2f);
            Caption("Level 4  |  Dark castle", "Lights on - surprise birthday party!");
            if (demoMood != null) demoMood.SetMood(1f, 3f);
            stillName = "L4_reveal";
            Shot(4.5f, true, t => Dolly(c39, t, 0.6f));
            bridge.DefeatBossAhead("demo");
            if (c38 != null) UnityEngine.Object.DestroyImmediate(c38.gameObject);

            // 8 - party: gift vending machine, a lap round the cake, end card
            var c40 = TemplateCamera("Cam40"); var c41 = TemplateCamera("Cam41");
            Caption("Level 5  |  Party", "Trade diamonds for gifts at the vending machine");
            stillName = "L5_vending";
            Shot(3.5f, true, t => Dolly(c40, t, 0.9f));
            Caption("Level 5  |  Party", "Everyone walks a lap round the birthday cake");
            stillName = "L5_cake_loop";
            CakeLoop("L5_Path_CakeLoop", 8f);
            Caption("Winter Fairy Tale  -  Snow Ridge", "Scene and stage hooks ready  |  gameplay plugs in from the team");
            stillName = "end_card";
            Shot(4f, true, t => { Dolly(c41, t, 1.2f); fade = Mathf.Clamp01((1f - t) * 3f); });
            DLine("bosses beaten: coal " + (coal != null && coal.IsDefeated) + ", giant " + (giant != null && giant.IsDefeated) + ", ghost " + (ghost != null && ghost.IsDefeated) +
                  ", candle " + (candle != null && candle.IsDefeated) + "; ride finished " + bridge.Finished + " at " + bridge.FrontS.ToString("F1") + " m");
        }

        // ------------------------------------------------------------------ shot helpers
        static BossActor BossById(string id) { foreach (var b in director.bosses) if (b != null && b.bossId == id) return b; return null; }

        static void Shot(float seconds, bool train, Action<float> cam)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * FPS));
            for (int i = 0; i < n; i++) { DemoFrame(train, false); cam(n == 1 ? 1f : i / (float)(n - 1)); if (i == n / 2) TakeStill(); Emit(); }
        }

        static void ShotUntil(Func<bool> done, float maxSeconds, Action<float> cam)
        {
            int n = Mathf.RoundToInt(maxSeconds * FPS), i = 0, mid = -1;
            for (; i < n && !done(); i++) { DemoFrame(true, false); cam(i * DT); if (i == 2 * FPS) TakeStill(); Emit(); mid = i; }
            if (i >= n) DLine("  (shot ended by its time limit at front " + bridge.FrontS.ToString("F1") + " m)");
        }

        static void SetCam(Vector3 pos, Vector3 target, float fov, float near = 0.1f)
        {
            vCam.transform.position = pos;
            Vector3 d = target - pos; if (d.sqrMagnitude < 1e-6f) d = Vector3.forward;
            vCam.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            vCam.fieldOfView = fov; vCam.nearClipPlane = near;
        }

        // a template preview camera, pushed in along its view by 'push' metres over the shot (ease in / out)
        static void Dolly(Camera tpl, float t, float push)
        {
            if (tpl == null) return;
            float e = t * t * (3f - 2f * t);
            var tr = tpl.transform;
            vCam.transform.SetPositionAndRotation(tr.position + tr.forward * (push * e), tr.rotation);
            vCam.fieldOfView = tpl.fieldOfView; vCam.nearClipPlane = tpl.nearClipPlane;
        }

        static void FollowCam()
        {
            var loco = bridge.locomotion;
            if (loco.followCamera == null) { ChaseCam(); return; }
            loco.UpdateRailCamera();
            var tr = loco.followCamera.transform;
            vCam.transform.SetPositionAndRotation(tr.position, tr.rotation);
            vCam.fieldOfView = Mathf.Max(55f, loco.followCamera.fieldOfView); vCam.nearClipPlane = 0.1f;
        }

        // behind, beside and above the train in a level frame, smoothed
        static void ChaseCam()
        {
            var t = bridge.locomotion.travelRoot;
            Vector3 fwd = t.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            Vector3 target = t.position - fwd * 1.5f + Vector3.up * 1.2f;
            Vector3 want = target - fwd * 7.5f + side * 3.2f + Vector3.up * 2.6f;
            if (!smInit) { smLook = want; smInit = true; }
            smLook = Vector3.Lerp(smLook, want, 0.12f);
            SetCam(smLook, target, 58f);
        }

        // just ahead of the train's nose, looking down the track (the train itself stays out of the picture)
        static void NoseCam(CoasterTrack track)
        {
            float s = bridge.FrontS;
            Vector3 p, q; Quaternion r, r2;
            track.Evaluate(s + 0.5f, out p, out r);
            track.Evaluate(s + 11f, out q, out r2);
            Vector3 up = r * Vector3.up;
            Vector3 eye = p + up * 1.45f;
            Vector3 look = q + (r2 * Vector3.up) * 1.0f;
            if (!smInit) { smLook = look; smInit = true; }
            smLook = Vector3.Lerp(smLook, look, 0.2f);
            vCam.transform.position = eye;
            vCam.transform.rotation = Quaternion.LookRotation(smLook - eye, up);
            vCam.fieldOfView = 66f; vCam.nearClipPlane = 0.1f;
        }

        // the rider's-eye castle camera, moved forward past the train's nose (and a little up) into the doorway
        static Camera HallCam(Camera tpl)
        {
            if (tpl == null) return null;
            var go = UnityEngine.Object.Instantiate(tpl.gameObject);
            go.name = "_DemoHallCam";
            var cam = go.GetComponent<Camera>(); cam.enabled = false;
            Vector3 f = tpl.transform.forward; f.y = 0f; f.Normalize();
            Vector3 front; Quaternion r;
            bridge.track.Evaluate(bridge.FrontS + 0.6f, out front, out r);
            float ahead = Mathf.Max(0f, Vector3.Dot(front - tpl.transform.position, f));
            go.transform.position = tpl.transform.position + f * ahead + Vector3.up * 0.35f;
            DLine("  hall camera moved " + ahead.ToString("F2") + " m forward past the train's nose");
            return cam;
        }

        static StagePath FindPath(string name)
        {
            var go = GameObject.Find(name);
            var p = go != null ? go.GetComponent<StagePath>() : null;
            if (p == null) DLine("  (path " + name + " not found)");
            return p;
        }

        // first-person walk along a stage path (eye height above the path), speed picked so the shot lasts minS..maxS
        static void WalkPath(string name, float eye, float minS, float maxS, bool train)
        {
            var path = FindPath(name);
            if (path == null) return;
            float len = path.Length, dur = Mathf.Clamp(len / 2.0f, minS, maxS);
            DLine("  walk " + name + ": " + len.ToString("F1") + " m in " + dur.ToString("F1") + " s");
            smInit = false;
            Shot(dur, train, t =>
            {
                float e = t * t * (3f - 2f * t) * 0.15f + t * 0.85f;
                float d = e * len;
                Vector3 p = path.Evaluate(d);
                Vector3 ahead = path.Evaluate(Mathf.Min(len, d + 3f));
                if ((ahead - p).sqrMagnitude < 0.25f) { Vector3 f; path.Evaluate(len, out f); ahead = p + f * 3f; }
                Vector3 look = ahead + Vector3.up * (eye - 0.25f);
                if (!smInit) { smLook = look; smInit = true; }
                smLook = Vector3.Lerp(smLook, look, 0.15f);
                SetCam(p + Vector3.up * eye, smLook, 68f);
            });
        }

        // the campfire friend (the giant's friendly form) walks ahead along the lead-out path; the camera follows it
        static void LeadOut(BossActor giant, string name, float minS, float maxS)
        {
            var path = FindPath(name);
            if (path == null) return;
            Transform cute = giant != null ? giant.cuteForm : null;
            if (cute != null) cute.gameObject.SetActive(true);
            float len = path.Length, dur = Mathf.Clamp(len / 2.4f, minS, maxS);
            DLine("  lead-out " + name + ": " + len.ToString("F1") + " m in " + dur.ToString("F1") + " s, campfire friend " + (cute != null));
            smInit = false;
            Shot(dur, true, t =>
            {
                float d = (t * t * (3f - 2f * t) * 0.2f + t * 0.8f) * len;
                Vector3 f; Vector3 p = path.Evaluate(Mathf.Min(len, d + 3.2f), out f);
                f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
                if (cute != null)
                {
                    float hop = Mathf.Abs(Mathf.Sin(simNow * 7f)) * 0.08f;
                    cute.SetPositionAndRotation(p + Vector3.up * (0.32f + hop), Quaternion.LookRotation(f, Vector3.up));
                }
                Vector3 me = path.Evaluate(Mathf.Max(0f, d)) + Vector3.up * 1.75f;
                Vector3 look = p + Vector3.up * 0.7f;
                if (!smInit) { smLook = look; smInit = true; }
                smLook = Vector3.Lerp(smLook, look, 0.25f);
                SetCam(me, smLook, 64f);
            });
        }

        // the candle friend (friendly from the start) slides down the cake along its path; the dark-hall camera watches
        static void CandleSlide(BossActor candle, Camera tpl, string name, float minS, float maxS)
        {
            var path = FindPath(name);
            if (path == null || tpl == null) return;
            Transform cute = candle != null ? candle.cuteForm : null;
            if (cute != null) cute.gameObject.SetActive(true);
            float len = path.Length, dur = Mathf.Clamp(len / 2.2f, minS, maxS);
            DLine("  candle slide " + name + ": " + len.ToString("F1") + " m in " + dur.ToString("F1") + " s, candle friend " + (cute != null));
            Vector3 eye = tpl.transform.position;
            smInit = false;
            Shot(dur, true, t =>
            {
                float d = t * t * (3f - 2f * t) * len;
                Vector3 f; Vector3 p = path.Evaluate(d, out f);
                Vector3 fh = f; fh.y = 0f; if (fh.sqrMagnitude < 1e-4f) fh = Vector3.forward; fh.Normalize();
                if (cute != null) cute.SetPositionAndRotation(p + Vector3.up * 0.05f, Quaternion.LookRotation(fh, Vector3.up));
                Vector3 look = p + Vector3.up * 0.8f;
                if (!smInit) { smLook = tpl.transform.position + tpl.transform.forward * 8f; smInit = true; }
                smLook = Vector3.Lerp(smLook, look, 0.12f);
                SetCam(eye, smLook, tpl.fieldOfView);
            });
        }

        static void PuzzleShot(Camera fallback, float seconds)
        {
            var panel = GameObject.Find("Preview_L4_PuzzlePanel");
            if (panel == null) foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (tr.name == "Preview_L4_PuzzlePanel") { panel = tr.gameObject; break; }
            if (panel == null) { DLine("  (puzzle panel preview not found)"); Shot(seconds, true, t => Dolly(fallback, 0.4f, 0.8f)); return; }
            var r = panel.GetComponent<Renderer>();
            Vector3 c = r != null ? r.bounds.center : panel.transform.position;
            float size = r != null ? Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z) : 1f;
            // zoom in on the panel from the hall camera (in front of the train, so no rider blocks the view)
            Vector3 eye = fallback != null ? fallback.transform.position : c + panel.transform.forward * 3f;
            float dist = Vector3.Distance(eye, c);
            float fit = 2f * Mathf.Atan(size * 0.75f / Mathf.Max(0.5f, dist)) * Mathf.Rad2Deg;
            Shot(seconds, true, t =>
            {
                float e = t * t * (3f - 2f * t);
                SetCam(eye, c, Mathf.Lerp(fit * 1.5f, fit, e));
            });
        }

        static void CakeLoop(string name, float seconds)
        {
            var path = FindPath(name);
            if (path == null) return;
            float len = path.Length;
            Vector3 centre = Vector3.zero; int k = 0;
            foreach (var p in path.points) { centre += p; k++; }
            centre /= Mathf.Max(1, k);
            DLine("  cake loop: " + len.ToString("F1") + " m round");
            Shot(seconds, true, t =>
            {
                float d = (t * 0.85f) * len;
                Vector3 p = path.Evaluate(d);
                Vector3 out_ = p - centre; out_.y = 0f; out_.Normalize();
                SetCam(p + out_ * 0.9f + Vector3.up * 2.9f, centre + Vector3.up * 1.2f, 70f);
            });
        }

        // ------------------------------------------------------------------ stepping
        static void PrepareStage()
        {
            demoFx.Clear(); demoPs.Clear();
            demoFx.AddRange(UnityEngine.Object.FindObjectsByType<StageFX>());
            foreach (var fx in demoFx) fx.Init();
            demoKitchen = UnityEngine.Object.FindAnyObjectByType<KitchenFight>();
            demoMood = bridge.partyMood != null ? bridge.partyMood : UnityEngine.Object.FindAnyObjectByType<PartyHallMood>();
            if (demoMood != null) { demoMood.Init(); demoMood.SetMood(0f, 0f); }
            demoClaw = UnityEngine.Object.FindAnyObjectByType<ClawRig>();
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>())
            {
                var parent = ps.transform.parent;
                if (parent != null && parent.GetComponentInParent<ParticleSystem>() != null) continue;    // children follow their root
                demoPs.Add(ps);
                ps.Simulate(6f, true, true, false);                                                         // pre-warm
            }
            // the editor-only character stand-ins would read as finished characters: hide them (the puzzle panel stays)
            GameObject sp = null;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (root.name == "_StagePreview") sp = root;
            int hidden = 0;
            if (sp != null)
            {
                foreach (Transform t in sp.transform) { bool keep = t.name.Contains("Puzzle"); t.gameObject.SetActive(keep); if (!keep) hidden++; }
                sp.SetActive(true);
            }
            DLine("stage: " + demoFx.Count + " StageFX, " + demoPs.Count + " particle roots, kitchen " + (demoKitchen != null) + ", mood " + (demoMood != null) + ", claw " + (demoClaw != null) + ", stand-ins hidden " + hidden);
        }

        static bool holdTrain, holding;
        static float heldCruise, heldLift;

        static void DemoFrame(bool train, bool unused)
        {
            var loco = bridge.locomotion;
            if (holdTrain && !holding && !bridge.Parked) { holding = true; heldCruise = loco.railCruiseSpeed; heldLift = loco.railLiftSpeed; }
            if (holding) { loco.railCruiseSpeed = 0f; loco.railLiftSpeed = 0f; }
            if (!holdTrain && holding) { holding = false; loco.railCruiseSpeed = heldCruise; loco.railLiftSpeed = heldLift; }
            if (train) DigiFrame(DT);
            else { foreach (var b in director.bosses) if (b != null) b.Tick(DT); if (costume != null) costume.FollowSource(); simNow += DT; }
            foreach (var fx in demoFx) if (fx != null) fx.Tick(DT);
            if (demoMood != null) demoMood.Tick(DT);
            if (demoClaw != null) demoClaw.Tick(DT);
            foreach (var ps in demoPs) if (ps != null) ps.Simulate(DT, true, false, false);
        }

        // ------------------------------------------------------------------ video + captions
        static void OpenVideo()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DemoFile));
            Directory.CreateDirectory(StillDir);
            foreach (var f in Directory.GetFiles(StillDir, "*.png")) File.Delete(f);
            if (File.Exists(DemoFile)) File.Delete(DemoFile);
            var tpl = TemplateCamera("Cam01") ?? TemplateCamera("Cam30");
            vCamGo = UnityEngine.Object.Instantiate(tpl.gameObject);
            vCamGo.name = "_DemoVideoCamera";
            vCam = vCamGo.GetComponent<Camera>();
            vCam.enabled = false; vCam.allowHDR = true;
            var cd = vCam.GetUniversalAdditionalCameraData(); cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            vHdr = new RenderTexture(VW, VH, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            vLdr = new RenderTexture(VW, VH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            vTex = new Texture2D(VW, VH, TextureFormat.RGBA32, false);
            vCam.targetTexture = vHdr;
            vCam.Render();                                                   // warm-up (first render after a scene load)
            var attrs = new VideoTrackAttributes
            {
                frameRate = new MediaRational(FPS), width = VW, height = VH, includeAlpha = false, bitRateMode = VideoBitrateMode.High
            };
            enc = new MediaEncoder(DemoFile, attrs);
            vFrames = 0; vRenderSum = 0;
            // caption renderer: white text on black, read back as a coverage mask
            capFont = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next", "Helvetica Neue", "Arial" }, 64);
            capRoot = new GameObject("_DemoCaption");
            capRoot.transform.position = new Vector3(0f, -950f, 0f);
            const int layer = 31;
            capCam = new GameObject("Cam").AddComponent<Camera>();
            capCam.transform.SetParent(capRoot.transform, false);
            capCam.transform.localPosition = new Vector3(0f, 0f, -5f);
            capCam.orthographic = true; capCam.orthographicSize = 0.5f * CapH / VW * 10f; capCam.aspect = (float)VW / CapH;
            capCam.clearFlags = CameraClearFlags.SolidColor; capCam.backgroundColor = Color.black;
            capCam.cullingMask = 1 << layer; capCam.nearClipPlane = 0.1f; capCam.farClipPlane = 20f; capCam.enabled = false;
            var ccd = capCam.GetUniversalAdditionalCameraData(); ccd.renderPostProcessing = false; ccd.antialiasing = AntialiasingMode.None;
            capTitleTm = CapLine("Title", 0.17f, 64, 0.052f, layer);
            capSubTm = CapLine("Sub", -0.2f, 48, 0.034f, layer);
            capRt = new RenderTexture(VW, CapH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            capTex = new Texture2D(VW, CapH, TextureFormat.RGBA32, false);
            capCam.targetTexture = capRt;
        }

        static TextMesh CapLine(string name, float y, int size, float charSize, int layer)
        {
            var go = new GameObject(name); go.layer = layer;
            go.transform.SetParent(capRoot.transform, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.font = capFont; tm.fontSize = size; tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = Color.white;
            go.GetComponent<MeshRenderer>().sharedMaterial = capFont.material;
            return tm;
        }

        static void Caption(string t, string s) { title = t; sub = s; }

        static byte[] CaptionMask(string t, string s)
        {
            string key = t + "\n" + s;
            byte[] m;
            if (capCache.TryGetValue(key, out m)) return m;
            capTitleTm.text = t; capSubTm.text = s;
            capFont.RequestCharactersInTexture(t, capTitleTm.fontSize);
            capFont.RequestCharactersInTexture(s, capSubTm.fontSize);
            capCam.Render(); capCam.Render();
            var prev = RenderTexture.active; RenderTexture.active = capRt;
            capTex.ReadPixels(new Rect(0, 0, VW, CapH), 0, 0); capTex.Apply(false);
            RenderTexture.active = prev == capRt ? null : prev;
            var px = capTex.GetPixels32();
            m = new byte[px.Length];
            for (int i = 0; i < px.Length; i++) m[i] = px[i].r;
            capCache[key] = m;
            return m;
        }

        static void Emit()
        {
            double t0r = EditorApplication.timeSinceStartup;
            vCam.targetTexture = vHdr;
            vCam.Render();
            var prev = RenderTexture.active;
            Graphics.Blit(vHdr, vLdr);
            RenderTexture.active = vLdr;
            vTex.ReadPixels(new Rect(0, 0, VW, VH), 0, 0);
            RenderTexture.active = prev == vHdr || prev == vLdr ? null : prev;
            var px = vTex.GetPixels32();
            // caption: fades in over 0.35 s whenever it changes
            string key = title + "\n" + sub;
            if (key != capKey) { capKey = key; capT = 0f; capMask = string.IsNullOrEmpty(title) ? null : CaptionMask(title, sub); }
            capT += DT;
            float ca = Mathf.Clamp01(capT / 0.35f);
            if (capMask != null)
            {
                for (int y = 0; y < CapH; y++)
                {
                    float band = 0.5f * Mathf.Clamp01(1.15f - y / (float)CapH) * ca;      // soft dark band behind the text
                    int row = y * VW;
                    for (int x = 0; x < VW; x++)
                    {
                        int i = row + x;
                        var c = px[i];
                        float k = 1f - band;
                        float a = capMask[i] / 255f * ca;
                        c.r = (byte)Mathf.Lerp(c.r * k, 255f, a);
                        c.g = (byte)Mathf.Lerp(c.g * k, 247f, a);
                        c.b = (byte)Mathf.Lerp(c.b * k, 240f, a);
                        px[i] = c;
                    }
                }
            }
            if (fade < 0.999f)
                for (int i = 0; i < px.Length; i++) { var c = px[i]; c.r = (byte)(c.r * fade); c.g = (byte)(c.g * fade); c.b = (byte)(c.b * fade); px[i] = c; }
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            vTex.SetPixels32(px);
            vTex.Apply(false);
            enc.AddFrame(vTex);
            if (pendingStill != null) { File.WriteAllBytes(StillDir + "/" + vFrames.ToString("D4") + "_" + pendingStill + ".png", vTex.EncodeToPNG()); pendingStill = null; }
            vFrames++;
            vRenderSum += EditorApplication.timeSinceStartup - t0r;
            // pace to real time so shader animation (_Time follows the real clock in edit mode) keeps its speed
            double due = vReal0 + vFrames / (double)FPS;
            while (EditorApplication.timeSinceStartup < due) System.Threading.Thread.Sleep(2);
        }

        static void TakeStill()
        {
            if (string.IsNullOrEmpty(stillName)) return;
            string name = stillName; stillName = null;
            pendingStill = name;
        }

        static string pendingStill;

        static void CloseVideo()
        {
            if (enc != null) { enc.Dispose(); enc = null; }
            if (vCamGo != null) UnityEngine.Object.DestroyImmediate(vCamGo);
            if (capRoot != null) UnityEngine.Object.DestroyImmediate(capRoot);
            if (vHdr != null) { vHdr.Release(); UnityEngine.Object.DestroyImmediate(vHdr); vHdr = null; }
            if (vLdr != null) { vLdr.Release(); UnityEngine.Object.DestroyImmediate(vLdr); vLdr = null; }
            if (capRt != null) { capRt.Release(); UnityEngine.Object.DestroyImmediate(capRt); capRt = null; }
            if (vTex != null) UnityEngine.Object.DestroyImmediate(vTex);
            if (capTex != null) UnityEngine.Object.DestroyImmediate(capTex);
            capCache.Clear(); capKey = ""; capMask = null;
        }
    }
}
