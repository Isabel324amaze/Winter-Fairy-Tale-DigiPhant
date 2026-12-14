// Winter Fairy Tale - automatic tests of the ride (boss stations, friendly forms on the seats, diamonds, finish).
//   request file "ride-test"  (Tools/wft_playtest.sh): steps the runtime scripts by hand in the editor, frame by frame,
//                             for the whole ride - no play mode needed, works while the editor is in the background.
//                             With the DigiPhant train in the scene (Train_DigiPhant) it drives the teammates' scripts:
//                               pass 1  Christmas Rap with simulated camera gestures (fake bridge packets through the public
//                                       DigiPhantController.AcceptPacket: the hand shows the cue on screen, a wrong gesture
//                                       first must not move the train), 40 cues for the whole ride;
//                               pass 2  Manual drive (bosses give up after the train waited DigiPhantTrackBridge.driveFightSeconds).
//                             Without it, the old placeholder train (CoasterPreviewRide) is tested.
//   request file "play-test"  (Tools/wft_playtest.sh play): real play mode (Manual drive for the DigiPhant train). The
//                             editor window has to be in front: Unity does not run the game loop of a background window.
// Both write WFT_PLAYTEST_LOG.txt and save pictures to Previews/Play_*.png.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        public static void RunPlayTest()
        {
            if (!PlayTestOpenMainScene()) return;
            WFT_PlayTest.Arm();
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Simulated ride: the same runtime code as in play mode, stepped with a fixed time step.
        /// The scene is reloaded afterwards, nothing is saved.</summary>
        public static void RunRideTest()
        {
            if (!PlayTestOpenMainScene()) return;
            try { WFT_PlayTest.Simulate(); }
            finally { EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); }   // throw the moved train / defeated bosses away
        }

        // Keep the user's work safe: other scenes with unsaved changes are saved (like a rebuild does); if the main scene
        // itself has unsaved changes the test refuses to run, because it reloads that scene afterwards.
        static bool PlayTestOpenMainScene()
        {
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var s = EditorSceneManager.GetSceneAt(i);
                if (!s.isDirty) continue;
                if (s.path == ScenePath)
                {
                    File.WriteAllText(Path.Combine(ProjectRoot, "WFT_PLAYTEST_LOG.txt"),
                        "[FAIL] the main scene has unsaved changes - save it (or rebuild) first; the test reloads the scene and would discard them\nRESULT: FAIL (1 problems)\n");
                    return false;
                }
                if (!string.IsNullOrEmpty(s.path)) EditorSceneManager.SaveScene(s);
            }
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return true;
        }

        internal static void PlayTestRender(Camera cam, string name) { RenderCameraToPng(cam, PreviewDir + "/" + name, 1280, 720); }
    }

    [InitializeOnLoad]
    static partial class WFT_PlayTest
    {
        const string Key = "WFT_PlayTest_Active", KeyTime = "WFT_PlayTest_Time";
        const string LogFile = "WFT_PLAYTEST_LOG.txt";
        const float TimeScale = 6f, TimeoutSeconds = 300f;

        static CoasterPreviewRide ride;          // placeholder train (fallback)
        static DigiPhantTrackBridge bridge;      // DigiPhant train
        static BossDirector director;
        static bool started;
        static double t0, tickT0, lastBeat;
        static float gameT0, simNow;
        static bool simulated;
        static int frames, problems, waitFrames;
        static readonly List<string> errors = new List<string>();
        static readonly Dictionary<string, int> errorCounts = new Dictionary<string, int>();
        static string phase = "ride", passName = "";
        static readonly List<int> defeatOrder = new List<int>();
        static BossActor.State[] last;
        static float[] tauntS, arriveT, waited, settledT;
        static bool[] shotTaunt, shotFriend;
        static int[] movedParts;
        static Vector3[][] pos0;
        static Quaternion[][] rot0;
        static Vector3[][] scale0;
        static bool[][] moved;
        static bool takePictures = true;
        static float expectedWait, shotDelay = 2.5f, startFront;
        static int stopViolations;
        static string firstViolation = "";

        static WFT_PlayTest()
        {
            EditorApplication.playModeStateChanged -= OnState;
            EditorApplication.playModeStateChanged += OnState;
            if (Armed && EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        }

        static bool Armed
        {
            get
            {
                if (!SessionState.GetBool(Key, false)) return false;
                long ticks;
                if (!long.TryParse(SessionState.GetString(KeyTime, "0"), out ticks)) return false;
                return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalSeconds < 600.0;   // a stale flag never hijacks a manual Play
            }
        }

        static float StopOf(BossActor b) { return bridge != null ? bridge.StopOf(b) : b.StopS; }
        static float CurS() { return bridge != null ? bridge.FrontS : ride != null ? ride.S : 0f; }
        static bool RideFinished() { return bridge != null ? bridge.Finished : ride != null && ride.Finished; }
        static CoasterTrack Track() { return bridge != null ? bridge.track : ride != null ? ride.track : null; }
        static float EndS() { return bridge != null ? bridge.finishFront : (ride.track.points.Count - 1) * ride.track.spacing - 0.5f; }

        /// <summary>The whole ride in the editor, without play mode (see RunRideTest).</summary>
        public static void Simulate()
        {
            started = false; frames = 0; problems = 0; errors.Clear(); errorCounts.Clear(); defeatOrder.Clear(); phase = "ride"; simulated = true; simNow = 0f;
            File.WriteAllText(LogFile, "ride test (simulated, no play mode) " + DateTime.Now.ToString("HH:mm:ss") + " (builder " + WFT_Builder.Version + ")\n");
            Application.logMessageReceived += OnLog;
            try
            {
                bridge = UnityEngine.Object.FindAnyObjectByType<DigiPhantTrackBridge>();
                ride = bridge == null ? UnityEngine.Object.FindAnyObjectByType<CoasterPreviewRide>() : null;
                director = bridge != null ? bridge.director : ride != null ? ride.director : null;
                if (director == null || Track() == null) { Line("[FAIL] no DigiPhantTrackBridge / CoasterPreviewRide with a track and a BossDirector in the scene"); problems++; return; }
                foreach (var b in director.bosses)
                {
                    if (b == null) continue;
                    // in the editor a prefab instance cannot be re-parented (play mode has no such limit)
                    if (PrefabUtility.IsPartOfPrefabInstance(b.gameObject))
                        PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(b.gameObject), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    b.Init();
                }
                director.Init();
                DiamondCollection.Rescan();
                t0 = EditorApplication.timeSinceStartup;
                if (bridge != null) SimulateDigiPhant();
                else SimulatePlaceholder();
            }
            catch (Exception e) { Line("EXCEPTION in the test itself: " + e); problems++; }
            finally
            {
                if (bridge != null && bridge.locomotion != null) bridge.locomotion.StopAnimation();   // no PlayableGraph left behind
                Application.logMessageReceived -= OnLog;
                Line("RESULT: " + (problems == 0 ? "PASS" : "FAIL (" + problems + " problems)"));
                simulated = false;
            }
        }

        static void SimulatePlaceholder()
        {
            const float dt = 1f / 30f;
            passName = "placeholder train";
            ride.useRideCamera = false;
            expectedWait = ride.demoFightSeconds; shotDelay = 2.5f;
            Begin();
            while (!ride.Finished && simNow < 900f)
            {
                ride.Tick(dt);
                foreach (var b in director.bosses) if (b != null) b.Tick(dt);
                simNow += dt;
                frames++;
                Observe(simNow);
            }
            if (!ride.Finished) { Line("[FAIL] the ride did not finish in 900 s of ride time (S=" + ride.S.ToString("F0") + " m)"); problems++; }
            Summary();
        }

        // ------------------------------------------------------------------ DigiPhant train, edit mode
        [Serializable] class CueChart { public float bpm; public CueItem[] cues; }
        [Serializable] class CueItem { public float time; public int action; }

        static Component rhythm;
        static FieldInfo cueField, railMovingField;
        static DigiPhantTrackBridgeLate bridgeLate;
        static CueChart chart;
        static DigiPhantCostumeRig costume;

        // play mode adds DigiPhantRhythmRide in DigiPhantLocomotion.OnEnable and runs its Awake; edit mode does neither
        static bool PrepareRhythmInEditMode(DigiPhantLocomotion loco)
        {
            var asm = typeof(DigiPhantLocomotion).Assembly;
            var type = asm.GetType("DigiPhant.DigiPhantRhythmRide");
            if (type == null) { Line("[FAIL] DigiPhant.DigiPhantRhythmRide not found"); problems++; return false; }
            rhythm = loco.GetComponent(type);
            if (rhythm == null)
            {
                rhythm = loco.gameObject.AddComponent(type);
                type.GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(rhythm, null);
            }
            var prop = typeof(DigiPhantLocomotion).GetProperty("Rhythm", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            prop?.SetValue(loco, rhythm);
            var music = type.GetField("music", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(rhythm) as AudioSource;
            if (music != null) music.mute = true;                                               // no Christmas Rap from an editor test
            cueField = type.GetField("cueIndex", BindingFlags.Instance | BindingFlags.NonPublic);
            railMovingField = type.GetField("railMoving", BindingFlags.Instance | BindingFlags.NonPublic);   // true = Christmas Rap playing (un-paused)
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/DigiPhant/Resources/DigiPhantRhythm/Christmas Rap Cues.json");
            chart = json != null ? JsonUtility.FromJson<CueChart>(json.text) : null;
            bool ok = prop != null && cueField != null && chart != null && chart.cues != null && chart.cues.Length > 0 && bridge.RhythmAvailable;
            if (!ok) { Line("[FAIL] could not set up the DigiPhant rhythm ride in edit mode (property " + (prop != null) + ", cueIndex " + (cueField != null) + ", chart " + (chart != null) + ", music " + (music != null && music.clip != null) + ")"); problems++; }
            else Line("rhythm ride ready: " + chart.cues.Length + " cues, music clip " + (music != null && music.clip != null ? music.clip.name + " (muted for the test)" : "MISSING"));
            if (music == null || music.clip == null) { Line("  [FAIL] Christmas Rap music clip not loaded from Resources"); problems++; }
            return ok;
        }

        static int CueIndex() { return rhythm != null && cueField != null ? (int)cueField.GetValue(rhythm) : -1; }
        static bool MusicOn() { return rhythm != null && railMovingField != null && (bool)railMovingField.GetValue(rhythm); }

        /// <summary>One frame in play-mode order: bridge (LateUpdate -50), DigiPhantController (0, moves the train), the bridge's
        /// second half (+50), the riders' costume, the bosses.</summary>
        static void DigiFrame(float dt)
        {
            bridge.Tick(dt);
            bridge.controller.ApplyControls(simNow, dt);
            if (bridgeLate != null) bridgeLate.Tick(dt);
            if (costume != null) costume.FollowSource();
            foreach (var b in director.bosses) if (b != null) b.Tick(dt);
            simNow += dt;
        }

        /// <summary>Hidden track spans in the track file (each one a walk the train is moved across).</summary>
        static int WalkSpanCount()
        {
            if (bridge == null || bridge.track == null) return 0;
            int n = 0; bool inHidden = false;
            foreach (var sct in bridge.track.sections)
            {
                bool h = sct.kind == "hidden";
                if (h && !inHidden) n++;
                inHidden = h;
            }
            return n;
        }

        static string Packet(int mask)
        {
            return "{\"version\":1,\"performerCount\":1,\"upperBodyOnly\":true,\"rhythmMask\":" + mask + ",\"rhythmHandVisible\":true,\"people\":[]}";
        }

        static void SimulateDigiPhant()
        {
            var loco = bridge.locomotion;
            var ctrl = bridge.controller;
            costume = bridge.GetComponentInChildren<DigiPhantCostumeRig>();
            bridgeLate = bridge.GetComponent<DigiPhantTrackBridgeLate>();
            if (bridgeLate == null) { Line("[FAIL] Train_DigiPhant has no DigiPhantTrackBridgeLate (the attack would be one frame late: music blips)"); problems++; }
            Line("DigiPhant train: track " + (loco.railTrack != null ? loco.railTrack.name : "NONE") + " (" + (loco.railTrack != null ? loco.railTrack.sections.Count : 0) + " rhythm stops), start " +
                loco.railStartDistance.ToString("F1") + " m, front offset " + bridge.frontOffset.ToString("F2") + " m, train " + bridge.trainLength.ToString("F2") + " m, seats " + director.seats.Count +
                ", follow camera " + (loco.followCamera != null ? loco.followCamera.name : "none"));
            if (!PrepareRhythmInEditMode(loco)) return;
            bridge.Init();
            ctrl.performerCount = 1; ctrl.upperBodyOnly = true;
            ctrl.inputMode = InputMode.Camera;                     // what "Solo -> Camera gestures -> Start Christmas Rap" sets (no UDP socket in the test)
            ctrl.ApplyControls(0f, 1f / 30f);                      // first Evaluate: the locomotion initialises and parks the train

            Line("== pass 1: Christmas Rap with simulated camera gestures (10 cues per driven segment)");
            takePictures = true;
            RunDigiPass(true);
            Line("== pass 2: Manual drive");
            takePictures = false;
            RunDigiPass(false);
            Line("== keyboard test, reset, 3 players / camera without a camera");
            DigiExtraChecks();
        }

        static void RunDigiPass(bool rhythmPass)
        {
            const float dt = 1f / 30f;
            var loco = bridge.locomotion;
            var ctrl = bridge.controller;
            passName = rhythmPass ? "Christmas Rap" : "Manual drive";
            frames = 0; defeatOrder.Clear(); stopViolations = 0; firstViolation = "";
            float tStart = simNow;
            if (rhythmPass) bridge.StartRhythmRound(false);
            else { loco.ResetPosition(); bridge.StartManualDrive(); }
            expectedWait = rhythmPass ? bridge.minTauntSeconds : bridge.driveFightSeconds;
            shotDelay = rhythmPass ? 0.8f : 2.5f;
            ctrl.ApplyControls(simNow, dt);
            bridge.Tick(0f);                                       // the bridge sees the reset: bosses and diamonds start over
            startFront = bridge.FrontS;
            Begin();
            if (takePictures) ShootFollow("Play_RideCam_Start.png");

            int completed = 0, lastCue = CueIndex(), wrongFrames = 0;
            int musicStarts = 0, musicAtBoss = 0, musicWhileStopped = 0, musicOffWhileMoving = 0;
            bool musicWasOn = MusicOn();
            float still = 0f, sBeforeWrong = bridge.FrontS;
            int cueBeforeWrong = lastCue;
            bool wrongDone = !rhythmPass, shotLoop = !takePictures, shotBoss2 = !takePictures;
            float maxSpeedSeen = 0f, maxOvershoot = -1f;
            while (!bridge.Finished && simNow - tStart < 900f)
            {
                if (rhythmPass)
                {
                    int cue = CueIndex();
                    bool moving = bridge.StepActive;
                    still = moving ? 0f : still + dt;
                    int action = cue >= 0 && cue < chart.cues.Length ? chart.cues[cue].action : 0;
                    int mask = 0;
                    if (!wrongDone)
                    {
                        // a wrong gesture for 1.5 s: the train must stay put and the cue must not advance
                        int wrong = action % 6 + 1;
                        mask = 1 << (wrong - 1);
                        if (++wrongFrames >= 45)
                        {
                            wrongDone = true;
                            bool stayed = Mathf.Abs(bridge.FrontS - sBeforeWrong) < 0.01f && CueIndex() == cueBeforeWrong;
                            Check(stayed, "a wrong gesture (" + wrong + " instead of " + action + ") does not move the train or advance the cue");
                            still = 0f;
                        }
                    }
                    else if (!moving && action > 0)
                    {
                        // the player needs a moment to read the next cue; at a boss station they watch the boss a bit longer
                        float reaction = bridge.WaitingForBoss ? 1.6f : 0.4f;
                        if (still >= reaction) mask = 1 << (action - 1);
                    }
                    ctrl.AcceptPacket(Packet(mask), simNow);
                    if (cue != lastCue && lastCue >= 0 && cue >= 0) completed++;
                    lastCue = cue;
                }
                bool parkedBefore = bridge.WaitingForBoss && !bridge.StepActive && Mathf.Abs(loco.CurrentSpeed) < 0.01f;
                DigiFrame(dt);
                frames++;
                if (rhythmPass)
                {
                    bool on = MusicOn();
                    if (on && !musicWasOn) musicStarts++;
                    if (on && parkedBefore) musicAtBoss++;
                    if (on && !bridge.StepActive) musicWhileStopped++;
                    if (!on && bridge.StepActive && Mathf.Abs(loco.CurrentSpeed) > 0.01f) musicOffWhileMoving++;
                    musicWasOn = on;
                }
                maxSpeedSeen = Mathf.Max(maxSpeedSeen, Mathf.Abs(loco.CurrentSpeed) * loco.railPlaybackSpeed);
                float s = bridge.FrontS;
                foreach (var b in director.bosses)
                    if (b != null && !b.IsSettled && s > StopOf(b) - 0.6f) maxOvershoot = Mathf.Max(maxOvershoot, s - StopOf(b));
                foreach (var b in director.bosses)
                    if (b != null && !b.IsSettled && s > StopOf(b) + 0.05f)
                    {
                        if (stopViolations++ == 0) firstViolation = "boss " + b.order + " (stop " + StopOf(b).ToString("F1") + " m) passed at S=" + s.ToString("F2") + " m";
                    }
                if (!shotLoop && loco.travelRoot.up.y < -0.6f) { shotLoop = true; ShootTrainSide("Play_Train_Loop.png"); }
                if (!shotBoss2 && director.bosses.Count > 1 && arriveT != null && arriveT[1] >= 0f && simNow - arriveT[1] > 0.3f) { shotBoss2 = true; ShootFollow("Play_RideCam_Boss2.png"); }
                Observe(simNow - tStart);
            }
            if (rhythmPass)
            {
                int cue = CueIndex();
                if (cue != lastCue && lastCue >= 0 && cue >= 0) completed++;
            }
            if (!bridge.Finished)
            {
                Line("[FAIL] " + passName + ": the ride did not finish in 900 s of ride time (S=" + bridge.FrontS.ToString("F0") + " m)"); problems++;
                Line("    state: hold " + bridge.HoldS.ToString("F2") + " m, step active " + bridge.StepActive + ", walk pending " + bridge.WalkPending + ", walks done " + bridge.WalksDone
                    + ", boss ahead " + (bridge.BossAhead != null ? bridge.BossAhead.bossId : "-") + ", waiting for boss " + bridge.WaitingForBoss + ", speed " + loco.CurrentSpeed.ToString("F3") + ", cue " + CueIndex());
            }
            if (takePictures) ShootFollow("Play_RideCam_Finish.png");
            Line("  " + passName + ": top speed " + maxSpeedSeen.ToString("F1") + " m/s, " + (simNow - tStart).ToString("F0") + " s of ride time");
            if (rhythmPass)
            {
                // 10 cues per driven segment (the rail view's stops); a walk span (forest maze) is crossed by moving the train
                int segments = loco.railTrack != null ? loco.railTrack.sections.Count : 4;
                int expected = 10 * (segments - bridge.WalksDone);
                Check(completed == expected, "Christmas Rap: the ride took exactly " + expected + " matched cues = 10 x " + (segments - bridge.WalksDone) + " driven segments (" + completed + ")");
                Check(!bridge.RhythmPlaying, "Christmas Rap round ended at the castle");
                Check(musicStarts >= 30 && musicAtBoss == 0 && musicWhileStopped == 0 && musicOffWhileMoving <= 4 * 40,
                    "Christmas Rap music plays only while a step moves the train: started / resumed " + musicStarts + " times, frames with music on after a cue at a parked boss stop " + musicAtBoss +
                    ", while stopped " + musicWhileStopped + ", music paused while moving " + musicOffWhileMoving + " frames (a step's first and last frame)");
                Check(!MusicOn(), "the Christmas Rap of the round is stopped at the end (the castle finale plays its own copy in play mode)");
            }
            Check(bridge.WalksDone == WalkSpanCount(), passName + ": the train was moved across every walk span (forest drop-off -> pickup): " + bridge.WalksDone + " / " + WalkSpanCount());
            Check(stopViolations == 0, passName + ": the train never passed a boss that was not a friend yet (largest overshoot past a stop point " + (maxOvershoot * 100f).ToString("F1") + " cm)" + (stopViolations > 0 ? " (" + stopViolations + " frames, first: " + firstViolation + ")" : ""));
            Summary(rhythmPass);
        }

        // keyboard test (mapping + the fallback while Unity still runs with the new Input System only), "Reset coaster
        // position" in the middle of a ride, and the 3-player / camera modes without a camera or Python
        static void DigiExtraChecks()
        {
            const float dt = 1f / 30f;
            var loco = bridge.locomotion;
            var ctrl = bridge.controller;
            int errors0 = errors.Count;
            phase = "extra checks";
            var rtype = rhythm.GetType();
            const BindingFlags S = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

            // ---- keyboard test: the keys the HUD asks for, for each of the 40 cues
            var keys = rtype.GetField("Keys", S)?.GetValue(null) as KeyCode[];
            var names = rtype.GetField("Names", S)?.GetValue(null) as string[];
            bool mapOk = keys != null && names != null && keys.Length == 7 && names.Length == 7 &&
                keys[1] == KeyCode.UpArrow && keys[2] == KeyCode.DownArrow && keys[3] == KeyCode.LeftArrow && keys[4] == KeyCode.RightArrow &&
                keys[5] == KeyCode.Alpha1 && keys[6] == KeyCode.Alpha2 && names[5].Contains("FIST") && names[6].Contains("LOVE");
            var counts = new int[7];
            bool cuesOk = chart != null && chart.cues != null;
            if (cuesOk) foreach (var c in chart.cues) { if (c.action < 1 || c.action > 6) cuesOk = false; else counts[c.action]++; }
            string script = "";
            if (cuesOk && keys != null) for (int i = 0; i < chart.cues.Length; i++) script += (i == 0 ? "" : " ") + KeyName(keys[chart.cues[i].action]);
            Check(mapOk && cuesOk, "keyboard test mapping: arrows = palm up / down / left / right, 1 = fist, 2 = I love you; the 40 cues need " +
                "up " + counts[1] + ", down " + counts[2] + ", left " + counts[3] + ", right " + counts[4] + ", 1 (fist) " + counts[5] + ", 2 (I love you) " + counts[6]);
            Line("    keys for the 40 cues: " + script);
            Line("    (the keyboard test reads UnityEngine.Input.GetKey, which no editor script can press; pass 1 played these 40 cues through the camera path, the same TryMatch / step code)");
            bool legacy = true;
            try { Input.GetKey(KeyCode.None); } catch (InvalidOperationException) { legacy = false; }
            Line("    UnityEngine.Input in this editor session: " + (legacy ? "available (Active Input Handling = Both is active)" : "OFF (Both is set in the project settings but needs one Unity restart)"));
            // the bridge's fallback: with UnityEngine.Input off, "Keyboard test" falls back to camera gestures with a message (no exception per frame)
            var legacyProp = typeof(DigiPhantTrackBridge).GetProperty("LegacyInputAvailable");
            bool savedLegacy = bridge.LegacyInputAvailable;
            legacyProp.SetValue(bridge, false);
            bridge.StartRhythmRound(true);
            float s0 = bridge.FrontS;
            int errBefore = errors.Count;
            for (int f = 0; f < 30; f++) DigiFrame(dt);
            var warnF = typeof(DigiPhantTrackBridge).GetField("inputWarning", BindingFlags.Instance | BindingFlags.NonPublic);
            string warn = warnF != null ? (string)warnF.GetValue(bridge) : "";
            Check(!bridge.RhythmKeyboard && !string.IsNullOrEmpty(warn) && errors.Count == errBefore && Mathf.Abs(bridge.FrontS - s0) < 0.01f,
                "Keyboard test before the Unity restart: falls back to camera gestures, HUD says \"" + warn + "\", no exceptions, the train stays");
            legacyProp.SetValue(bridge, savedLegacy);
            if (warnF != null) warnF.SetValue(bridge, "");
            if (legacy)
            {
                // with UnityEngine.Input on (after the restart) the real keyboard path runs: no keys held -> no step, no error
                bridge.StartRhythmRound(true);
                s0 = bridge.FrontS; int cue0 = CueIndex(); errBefore = errors.Count;
                for (int f = 0; f < 30; f++) DigiFrame(dt);
                Check(bridge.RhythmKeyboard && CueIndex() == cue0 && Mathf.Abs(bridge.FrontS - s0) < 0.01f && errors.Count == errBefore,
                    "Keyboard test with UnityEngine.Input on: runs the real Input.GetKey path, no key held = the train waits, no errors");
            }
            rtype.GetMethod("StopRound").Invoke(rhythm, null);

            // ---- "Reset coaster position" in the middle of a ride (Manual drive until boss 2 is a friend and 30 m beyond)
            loco.ResetPosition();
            bridge.StartManualDrive();
            float limit = simNow + 300f;
            var b2 = director.bosses.Count > 1 ? director.bosses[1] : null;
            while (simNow < limit && !(b2 != null && b2.IsSettled && bridge.FrontS > StopOf(b2) + 30f) && !bridge.Finished) DigiFrame(dt);
            int friends = 0; foreach (var b in director.bosses) if (b != null && b.IsDefeated) friends++;
            int gems = DiamondCollection.Collected;
            float sMid = bridge.FrontS;
            loco.ResetPosition();                                                  // the DigiPhant panel's "Reset coaster position"
            for (int f = 0; f < 5; f++) DigiFrame(dt);
            bool bossesBack = true; string notBack = "";
            for (int i = 0; i < director.bosses.Count; i++)
            {
                var b = director.bosses[i];
                if (b == null) continue;
                // (a friend from the start - campfire, candle - shows only its friendly form at its spot: no boss form to come back)
                if (b.IsDefeated || b.bossForm == null || (!b.friendlyFromStart && !b.bossForm.gameObject.activeSelf)) { bossesBack = false; notBack += " " + b.bossId + (b.IsDefeated ? " defeated" : " boss form hidden"); }
                if (b.cuteForm != null && b.cuteForm.gameObject.activeInHierarchy && i < director.seats.Count && b.cuteForm.parent == director.seats[i]) { bossesBack = false; notBack += " " + b.bossId + " still seated"; }
            }
            Check(Mathf.Abs(bridge.FrontS - startFront) < 0.05f && bossesBack && DiamondCollection.Collected == 0 && !bridge.Finished && !bridge.ManualDrive && !bridge.RhythmPlaying,
                "Reset coaster position at S=" + sMid.ToString("F0") + " m (" + friends + " friends, " + gems + " diamonds): train back at " + bridge.FrontS.ToString("F1") + " m, bosses back at their stations, seats empty, diamonds " + DiamondCollection.Collected + ", ride not finished"
                + (bossesBack && !bridge.Finished && !bridge.ManualDrive && !bridge.RhythmPlaying ? "" :  " [bosses back " + bossesBack + notBack + ", finished " + bridge.Finished + ", manual drive " + bridge.ManualDrive + ", rhythm " + bridge.RhythmPlaying + "]"));
            // the ride works again after the reset: boss 1 fights in the kitchen again
            bridge.StartManualDrive();
            limit = simNow + 30f;
            var b1 = director.bosses.Count > 0 ? director.bosses[0] : null;
            while (simNow < limit && b1 != null && !b1.IsSettled) DigiFrame(dt);
            for (int f = 0; f < 60; f++) DigiFrame(dt);
            Check(b1 != null && b1.IsSettled && bridge.FrontS > startFront + 1f, "after the reset the ride starts over: boss 1 beaten again, the train drives on (S=" + bridge.FrontS.ToString("F1") + " m)");
            loco.StopMotion();

            // ---- 3 players and camera gestures with no camera / no Python bridge
            string venv = Path.GetFullPath(Path.Combine(Application.dataPath, "../DigiPhantStarter/Tracking/.venv"));
            loco.ResetPosition();
            for (int f = 0; f < 3; f++) DigiFrame(dt);
            errBefore = errors.Count;
            ctrl.SetPerformerCount(3);                                             // "3 players"
            ctrl.SetUpperBodyOnly(true);
            ctrl.SetInputMode(InputMode.Camera);                                   // what "Start Christmas Rap" does for camera gestures
            string ctrlStatus = ctrl.Status;
            bridge.StartRhythmRound(false);
            s0 = bridge.FrontS;
            for (int f = 0; f < 90; f++) DigiFrame(dt);                           // 3 s without any bridge packet
            Check(ctrl.performerCount == 3 && bridge.RhythmPlaying && !bridge.RhythmKeyboard && Mathf.Abs(bridge.FrontS - s0) < 0.01f && errors.Count == errBefore && !(bool)typeof(DigiPhantController).GetMethod("HasFreshRhythmInput", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(ctrl, new object[] { simNow }),
                "3 players + camera gestures without a camera: controller says \"" + ctrlStatus + "\", no packets = the train waits, no errors");
            var preview = ctrl.GetComponent<DigiPhantCameraPreview>();
            bool addedPreview = false;
            if (preview == null) { preview = ctrl.gameObject.AddComponent<DigiPhantCameraPreview>(); addedPreview = true; }   // play mode adds it in DigiPhantController.OnEnable
            preview.BeginPreview();
            string pStatus = preview.Status;
            if (!Directory.Exists(venv))
            {
                // its Update would call LaunchBridge one second later; without .venv that only sets a message (no Python is started)
                typeof(DigiPhantCameraPreview).GetMethod("LaunchBridge", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(preview, null);
                pStatus = preview.Status;
                Check(pStatus.Contains("README") && File.Exists(Path.Combine(Application.dataPath, "../DigiPhantStarter/README.md")) && errors.Count == errBefore,
                    "camera preview without .venv: \"" + pStatus + "\" (DigiPhantStarter/README.md exists), nothing logged");
            }
            else Line("    (DigiPhantStarter/Tracking/.venv exists: the camera preview launch is not exercised by the test - no Python is run)");
            preview.StopPreview();
            if (addedPreview) UnityEngine.Object.DestroyImmediate(preview);
            rtype.GetMethod("StopRound").Invoke(rhythm, null);
            ctrl.SetInputMode(InputMode.TestSliders);
            ctrl.SetPerformerCount(1);
            loco.ResetPosition();
            for (int f = 0; f < 3; f++) DigiFrame(dt);
            Check(errors.Count == errors0, "no errors or exceptions in these checks (" + (errors.Count - errors0) + ")");
            for (int i = errors0; i < errors.Count; i++) Line("      " + errorCounts[errors[i]] + " x " + errors[i]);
            phase = "ride";
        }

        static string KeyName(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.UpArrow: return "Up";
                case KeyCode.DownArrow: return "Down";
                case KeyCode.LeftArrow: return "Left";
                case KeyCode.RightArrow: return "Right";
                case KeyCode.Alpha1: return "1";
                case KeyCode.Alpha2: return "2";
                default: return k.ToString();
            }
        }

        static void ShootFollow(string file)
        {
            var cam = bridge.locomotion.followCamera;
            if (cam == null) return;
            bridge.locomotion.UpdateRailCamera();
            phase = "picture " + file;
            try { WFT_Builder.PlayTestRender(cam, file); } catch (Exception e) { Line("  (picture " + file + " failed: " + e.Message + ")"); }
            phase = "ride";
        }

        static void ShootTrainSide(string file)
        {
            var template = TemplateCamera("Cam18_Boss");
            if (template == null) return;
            var go = UnityEngine.Object.Instantiate(template.gameObject);
            try
            {
                var cam = go.GetComponent<Camera>();
                var t = bridge.locomotion.travelRoot;
                Vector3 side = Vector3.Cross(Vector3.up, t.forward); if (side.sqrMagnitude < 0.01f) side = t.right; side.Normalize();
                Vector3 target = t.position - t.forward * 1.5f;
                cam.transform.position = target + side * 7.5f + Vector3.up * 0.5f;
                cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
                cam.fieldOfView = 45f; cam.nearClipPlane = 0.1f;
                phase = "picture " + file;
                WFT_Builder.PlayTestRender(cam, file);
                phase = "ride";
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ play mode
        public static void Arm()
        {
            simulated = false;
            started = false; ride = null; bridge = null; director = null; frames = 0; problems = 0; waitFrames = 0; tickT0 = 0.0; lastBeat = 0.0;
            errors.Clear(); errorCounts.Clear(); defeatOrder.Clear(); phase = "ride";
            File.WriteAllText(LogFile, "play test " + DateTime.Now.ToString("HH:mm:ss") + " (builder " + WFT_Builder.Version + ")\n");
            SessionState.SetBool(Key, true);
            SessionState.SetString(KeyTime, DateTime.UtcNow.Ticks.ToString());
        }

        static void Disarm()
        {
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
        }

        static void OnState(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode && Armed) { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
            if (change == PlayModeStateChange.EnteredEditMode) Disarm();
        }

        static void Line(string s) { try { File.AppendAllText(LogFile, s + "\n"); } catch (Exception) { } }

        static void Check(bool ok, string what)
        {
            if (!ok) problems++;
            Line((ok ? "  [PASS] " : "  [FAIL] ") + what);
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            string key = type + " (" + phase + "): " + condition;
            int c;
            errorCounts.TryGetValue(key, out c);
            errorCounts[key] = c + 1;
            if (c == 0 && errors.Count < 20) errors.Add(key);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try { Step(); }
            catch (Exception e) { Line("EXCEPTION in the test itself: " + e); problems++; Finish(); }
        }

        static void Step()
        {
            double real = EditorApplication.timeSinceStartup;
            if (tickT0 <= 0.0) { tickT0 = real; lastBeat = real; }
            if (EditorApplication.isPaused) EditorApplication.isPaused = false;
            if (real - lastBeat > 10.0)                                   // heartbeat, so a stuck test can be diagnosed from the log
            {
                lastBeat = real;
                Line("  ... " + (real - tickT0).ToString("F0") + " s: frame " + Time.frameCount + ", game time " + Time.time.ToString("F1") +
                    (started ? ", S=" + CurS().ToString("F0") + " m" : ", waiting for the game loop"));
            }
            if (!started)
            {
                if (Time.frameCount < 5)
                {
                    if (real - tickT0 > 60.0) { Line("[FAIL] play mode did not start running within 60 s (frame " + Time.frameCount + ")"); problems++; Finish(); }
                    return;
                }
                bridge = UnityEngine.Object.FindAnyObjectByType<DigiPhantTrackBridge>();
                ride = bridge == null ? UnityEngine.Object.FindAnyObjectByType<CoasterPreviewRide>() : null;
                if (bridge != null && !bridge.Ready)
                {
                    if (++waitFrames > 300) { Line("[FAIL] the DigiPhant train did not get ready (locomotion not initialised)"); problems++; Finish(); }
                    return;
                }
                if (bridge == null && (ride == null || ride.track == null))
                {
                    if (++waitFrames > 300) { Line("[FAIL] no DigiPhantTrackBridge / CoasterPreviewRide in the scene"); problems++; Finish(); }
                    return;
                }
                director = bridge != null ? bridge.director : ride.director;
                if (director == null) { Line("[FAIL] the ride has no BossDirector"); problems++; Finish(); return; }
                if (ride != null && !ride.enabled) { Line("[FAIL] the preview ride disabled itself"); problems++; Finish(); return; }
                var preview = UnityEngine.Object.FindAnyObjectByType<CoasterPreviewRide>();
                if (bridge != null && preview != null && preview.enabled) { Line("[FAIL] the old CoasterPreviewRide is still active next to the DigiPhant train"); problems++; }
                Application.logMessageReceived += OnLog;
                Time.timeScale = TimeScale;
                t0 = EditorApplication.timeSinceStartup;
                gameT0 = Time.time;
                if (bridge != null)
                {
                    passName = "Manual drive (play mode)";
                    expectedWait = bridge.driveFightSeconds; shotDelay = 2.5f;
                    bridge.locomotion.ResetPosition();
                    bridge.StartManualDrive();
                    startFront = bridge.FrontS;
                }
                else { passName = "placeholder train (play mode)"; expectedWait = ride.demoFightSeconds; shotDelay = 2.5f; }
                Begin();
                return;
            }

            frames++;
            Observe(Time.time - gameT0);
            if (RideFinished()) { Summary(); Finish(); }
            else if (EditorApplication.timeSinceStartup - t0 > TimeoutSeconds)
            {
                Line("[FAIL] timeout: the ride did not finish in " + TimeoutSeconds + " s (S=" + CurS().ToString("F0") + " m)");
                problems++;
                Summary(); Finish();
            }
        }

        // ------------------------------------------------------------------ bookkeeping shared by all modes
        static void Begin()
        {
            int n = director.bosses.Count;
            last = new BossActor.State[n];
            tauntS = new float[n]; arriveT = new float[n]; waited = new float[n]; settledT = new float[n];
            shotTaunt = new bool[n]; shotFriend = new bool[n]; movedParts = new int[n];
            pos0 = new Vector3[n][]; rot0 = new Quaternion[n][]; scale0 = new Vector3[n][]; moved = new bool[n][];
            for (int i = 0; i < n; i++) { tauntS[i] = -1f; arriveT[i] = -1f; waited[i] = -1f; settledT[i] = -1f; last[i] = director.bosses[i] != null ? director.bosses[i].state : BossActor.State.Idle; }
            if (ride != null) ride.Begin();
            for (int i = 0; i < n; i++) if (director.bosses[i] != null && director.bosses[i].state == BossActor.State.Taunt) tauntS[i] = CurS();   // the boss at the start taunts from the first frame
            started = true;
            Line("ride started (" + passName + ") at S=" + CurS().ToString("F1") + " m, end at " + EndS().ToString("F0") + " m, " + n + " bosses, " +
                director.seats.Count + " seats, " + DiamondCollection.Total + " diamonds, " + (simulated ? "simulated at 30 steps per second" : "time scale " + TimeScale));
            for (int i = 0; i < n; i++)
                Line("  station " + director.bosses[i].order + " '" + director.bosses[i].bossId + "' " + director.bosses[i].stationLabel +
                    ": S " + director.bosses[i].stationStart.ToString("F0") + " .. " + director.bosses[i].stationEnd.ToString("F0") +
                    " m, train stops at " + StopOf(director.bosses[i]).ToString("F1") + " m, " + director.bosses[i].motions.Count + " animated parts");
        }

        // one frame of bookkeeping: state changes, arrival times, animation probe, pictures (all modes)
        static void Observe(float now)
        {
            float s = CurS();
            for (int i = 0; i < director.bosses.Count; i++)
            {
                var b = director.bosses[i];
                if (b == null) continue;
                if (b.state != last[i])
                {
                    Line("t=" + now.ToString("F1") + "s S=" + s.ToString("F0") + "m  boss " + b.order + " '" + b.bossId + "': " + last[i] + " -> " + b.state);
                    if (b.state == BossActor.State.Taunt && tauntS[i] < 0f) tauntS[i] = s;
                    if (b.state == BossActor.State.Defeated) { defeatOrder.Add(i); waited[i] = arriveT[i] >= 0f ? now - arriveT[i] : -1f; }
                    last[i] = b.state;
                }
                if (arriveT[i] < 0f && !b.IsDefeated && s >= StopOf(b) - DigiPhantTrackBridge.ArriveTolerance) arriveT[i] = now;
                if (b.state == BossActor.State.Taunt) ProbeMotion(i, b);
                if (takePictures && !shotTaunt[i] && arriveT[i] >= 0f && b.state == BossActor.State.Taunt && now - arriveT[i] >= shotDelay)
                {
                    shotTaunt[i] = true;
                    ShootBoss(b);
                }
                if (takePictures && !shotFriend[i] && b.IsSettled)
                {
                    if (settledT[i] < 0f) settledT[i] = now;
                    else if (now - settledT[i] >= 0.8f) { shotFriend[i] = true; ShootFriend(i, b, "Play_Boss" + b.order + "_" + b.bossId + "_friend.png"); }
                }
            }
        }

        // which animated parts really move while the boss taunts
        static void ProbeMotion(int i, BossActor b)
        {
            int m = b.motions.Count;
            if (pos0[i] == null)
            {
                pos0[i] = new Vector3[m]; rot0[i] = new Quaternion[m]; scale0[i] = new Vector3[m]; moved[i] = new bool[m];
                for (int k = 0; k < m; k++)
                    if (b.motions[k].part != null) { pos0[i][k] = b.motions[k].part.localPosition; rot0[i][k] = b.motions[k].part.localRotation; scale0[i][k] = b.motions[k].part.localScale; }
                return;
            }
            for (int k = 0; k < m && k < moved[i].Length; k++)
            {
                var p = b.motions[k].part;
                if (p == null || moved[i][k] || !p.IsChildOf(b.bossForm)) continue;
                if ((p.localPosition - pos0[i][k]).magnitude > 0.003f || Quaternion.Angle(p.localRotation, rot0[i][k]) > 0.3f || (p.localScale - scale0[i][k]).magnitude > 0.003f)
                { moved[i][k] = true; movedParts[i]++; }
            }
        }

        static Camera TemplateCamera(string prefix)
        {
            var root = GameObject.Find("_PreviewCameras");
            if (root == null) return null;
            foreach (Transform t in root.transform) if (t.name.StartsWith(prefix)) return t.GetComponent<Camera>();
            return null;
        }

        // a transform squashed to zero size makes Unity's culling assert: name the culprits
        static void ReportFlatTransforms(string when)
        {
            int n = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                Vector3 ls = r.transform.lossyScale;
                if (Mathf.Abs(ls.x * ls.y * ls.z) > 1e-9f) continue;
                if (n++ < 6)
                {
                    string path = r.name; var t = r.transform.parent;
                    for (int k = 0; k < 4 && t != null; k++, t = t.parent) path = t.name + "/" + path;
                    Line("    zero-size transform at " + when + ": " + path + " lossyScale " + ls.ToString("F4") + " local " + r.transform.localScale.ToString("F4"));
                }
            }
            if (n > 0) { problems++; Line("  [FAIL] " + n + " renderer(s) with a zero-size transform at " + when); }
        }

        static void ShootBoss(BossActor b)
        {
            ReportFlatTransforms("boss " + b.order + " taunt picture");
            var cam = TemplateCamera("Cam" + (17 + b.order) + "_Boss");
            if (cam == null) { Line("  (no preview camera for boss " + b.order + ")"); return; }
            phase = "picture of boss " + b.order + " taunting, camera " + cam.name + " at " + cam.transform.position.ToString("F1") + " fov " + cam.fieldOfView.ToString("F0");
            WFT_Builder.PlayTestRender(cam, "Play_Boss" + b.order + "_" + b.bossId + "_taunt.png");
            phase = "ride";
        }

        // the friendly form on its seat, seen from the front corner of its car
        static void ShootFriend(int i, BossActor b, string file)
        {
            var template = TemplateCamera("Cam18_Boss");
            if (template == null || i >= director.seats.Count || director.seats[i] == null) return;
            var seat = director.seats[i];
            var go = UnityEngine.Object.Instantiate(template.gameObject);
            try
            {
                var cam = go.GetComponent<Camera>();
                var car = bridge != null ? bridge.locomotion.travelRoot : seat;
                float side = Vector3.Dot(seat.position - car.position, car.right) < 0f ? -1f : 1f;
                Vector3 target = seat.position + seat.up * 0.45f;
                cam.transform.position = target + seat.rotation * new Vector3(side * 1.5f, 0.75f, 2.3f);
                cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, seat.up);
                cam.fieldOfView = 50f; cam.nearClipPlane = 0.1f;
                phase = "picture " + file;
                WFT_Builder.PlayTestRender(cam, file);
                phase = "ride";
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static void ShootParty(string file)
        {
            var template = TemplateCamera("Cam18_Boss");
            if (template == null) return;
            var go = UnityEngine.Object.Instantiate(template.gameObject);
            try
            {
                var cam = go.GetComponent<Camera>();
                Vector3 target = WFT_Builder.PartyFinalCamTarget, pos = WFT_Builder.PartyFinalCamPos;
                // behind and above the friends in the last car, looking over their heads through the keep's door at the cake
                Transform rear = null;
                foreach (var st in director.seats) if (st != null && (rear == null || Vector3.Distance(st.position, target) > Vector3.Distance(rear.position, target))) rear = st;
                if (rear != null)
                {
                    Vector3 fwd = target - rear.position; fwd.y = 0f; fwd.Normalize();
                    pos = rear.position - fwd * 2.0f + Vector3.up * 1.75f + Vector3.Cross(Vector3.up, fwd) * 0.45f;
                }
                cam.transform.position = pos;
                cam.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);
                cam.fieldOfView = 50f; cam.nearClipPlane = 0.1f;
                phase = "picture " + file;
                WFT_Builder.PlayTestRender(cam, file);
                phase = "ride";
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static void Summary(bool pictures = true)
        {
            float end = EndS();
            int n = director.bosses.Count;
            Line("---- summary " + passName + " (" + (simulated ? "" : (Time.time - gameT0).ToString("F0") + " s of game time, ") + (EditorApplication.timeSinceStartup - t0).ToString("F0") + " s real so far, " + frames + " frames)");
            Check(n == 4, "four bosses on the track (" + n + ")");
            bool inOrder = defeatOrder.Count == n;
            for (int k = 0; k < defeatOrder.Count; k++) if (defeatOrder[k] != k) inOrder = false;
            Check(inOrder, "all bosses defeated, in ride order (" + defeatOrder.Count + " of " + n + ")");
            for (int i = 0; i < n; i++)
            {
                var b = director.bosses[i];
                string tag = "boss " + b.order + " '" + b.bossId + "': ";
                Check(tauntS[i] >= 0f && tauntS[i] <= StopOf(b) + 0.05f - (i == 0 ? 0f : 5f), tag + "started taunting before the train arrived (at S=" + tauntS[i].ToString("F0") + " m, station stop " + StopOf(b).ToString("F0") + " m)");
                Check(waited[i] >= expectedWait - 0.6f, tag + "the train waited for the fight (" + waited[i].ToString("F1") + " s)");
                Check(b.motions.Count >= 8 && movedParts[i] >= Mathf.Max(1, CountBossMotions(b) * 2 / 3), tag + "animation is running (" + movedParts[i] + " of " + CountBossMotions(b) + " boss-form parts moved, " + b.motions.Count + " motions in total)");
                Check(b.bossForm != null && !b.bossForm.gameObject.activeSelf, tag + "boss form is gone after the fight");
                bool seated = b.cuteForm != null && b.cuteForm.gameObject.activeInHierarchy && i < director.seats.Count && b.cuteForm.parent == director.seats[i];
                if (b.staysOnFoot)   // L4: the riders have got off at the castle; the candle's friend stays on its feet
                    Check(b.cuteForm != null && b.cuteForm.gameObject.activeInHierarchy && !seated, tag + "friendly form stays on foot where the boss stood (no seat: everyone has got off)");
                else
                Check(seated, tag + "friendly form sits on " + (i < director.seats.Count && director.seats[i] != null ? director.seats[i].name + " (" + PathOf(director.seats[i], 3) + ")" : "(no seat)"));
            }
            Check(RideFinished() && CurS() >= end - 1f, "the train reached the end of the track (front S=" + CurS().ToString("F1") + " of " + end.ToString("F1") + " m)");
            Check(DiamondCollection.Total > 0 && DiamondCollection.Collected >= DiamondCollection.Total * 0.95f,
                "diamonds collected: " + DiamondCollection.Collected + " of " + DiamondCollection.Total + ", score " + DiamondCollection.Score + " of " + DiamondCollection.MaxScore);
            Check(errors.Count == 0, "no errors or exceptions in the console (" + errors.Count + ")");
            foreach (var e in errors) Line("      " + errorCounts[e] + " x " + e);
            if (!pictures || !takePictures) return;
            // group picture: the train at the castle with its four new friends
            if (n > 0 && director.seats.Count > 1)
                try { ShootFriend(1, director.bosses[0], "Play_Final_friends.png"); } catch (Exception e) { Line("  (final picture failed: " + e.Message + ")"); }
            // the end of the journey: the train with its friends in front of the castle's birthday hall
            if (WFT_Builder.PartyHallOn)
                try { ShootParty("Play_Final_party.png"); } catch (Exception e) { Line("  (party picture failed: " + e.Message + ")"); }
        }

        static string PathOf(Transform t, int depth)
        {
            string p = t.name; var a = t.parent;
            for (int k = 0; k < depth && a != null; k++, a = a.parent) p = a.name + "/" + p;
            return p;
        }

        static int CountBossMotions(BossActor b)
        {
            int c = 0;
            foreach (var m in b.motions) if (m.part != null && b.bossForm != null && m.part.IsChildOf(b.bossForm)) c++;
            return c;
        }

        static void Finish()
        {
            Line("RESULT: " + (problems == 0 ? "PASS" : "FAIL (" + problems + " problems)"));
            Time.timeScale = 1f;
            Application.logMessageReceived -= OnLog;
            Disarm();
            EditorApplication.ExitPlaymode();
        }
    }
}
