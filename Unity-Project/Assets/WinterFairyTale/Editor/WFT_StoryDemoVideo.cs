// Winter Fairy Tale - story v2 full playthrough video: the team's game scene (WinterFairyTale_RoyalRider_Modeling.unity) in
// real play mode from the title screen to the birthday ending, recorded from the game view (with the game's own UI and
// sound) into Recordings/WFT_Story_FullPlaythrough.mp4.
//   title -> story card -> opening film -> coal fight in the kitchen (boarding) -> ride (Manual drive) -> giant's maze at the
//   mist stop -> the walk through the mist (StoryFlowGlue) -> ride on -> ghost's mine game -> ride on -> candle's puzzle in the
//   castle foyer -> door, hall lights, the team's birthday ending.
// Everything is played by the team's own test hooks (TDFTestDriver: simulated gestures, auto hits); the train rides on its
// own in Manual drive and brakes before each boss stop. Game time is stepped at exactly 1/30 s per frame
// (Time.captureFramerate), so the video runs at true speed however slowly the editor renders; the sound is taken with
// AudioRenderer in step with it. Chapter timestamps are logged separately from the picture.
// The left tracking panel (camera set-up, no camera in a recording) is closed; the camera strip shows the team's mock
// three-player picture (as their own capture run does).
// Needs an editor window: menu Tools > Winter Fairy Tale > Story: full playthrough video, or
//   Unity -projectPath . -executeMethod WinterFairyTale.EditorTools.WFT_StoryDemoVideo.RunAndQuit
// Log WFT_STORY_DEMO_LOG.txt, check frames StoryDemoShots/. Nothing is saved; the scene is not changed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DigiPhant;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace WinterFairyTale.EditorTools
{
    public static class WFT_StoryDemoVideo
    {
        const string LogFile = "WFT_STORY_DEMO_LOG.txt", ShotDir = "StoryDemoShots", VideoFile = "Recordings/WFT_Story_FullPlaythrough.mp4";
        const int FPS = 30, VW = 1920, VH = 1080;
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static readonly List<string> lines = new List<string>();
        static int step, errors, problems;
        static float phaseT;
        static bool quit, recording;
        static double realStart;
        static readonly HashSet<string> chaptersShown = new HashSet<string>();
        static float nextCheckShot;
        static bool giantDone, candleDone, battleWas;
        static float battleEndT = -99f;
        static string battleBoss = "";
        static float defaultMaxSpeed = -1f;
        static DigiPhantController demoController;

        static void UseSimulatedInputs()
        {
            if (!demoController)
                demoController = UnityEngine.Object.FindAnyObjectByType<DigiPhantController>();
            if (!demoController) return;
            var preview = demoController.GetComponent<DigiPhantCameraPreview>();
            if (preview && preview.enabled) preview.enabled = false;
            if (demoController.inputMode == InputMode.Camera)
                demoController.SetInputMode(InputMode.TestSliders);
        }

        [MenuItem("Tools/Winter Fairy Tale/Story: full playthrough video (team scene)", false, 72)]
        public static void Run() { Begin(false); }
        public static void RunAndQuit() { Begin(true); }

        static void L(string s) { lines.Add(s); try { File.WriteAllLines(LogFile, lines); } catch { } }
        static float T => Time.time;
        static float Age => T - phaseT;
        static void Next(int s, string why) { step = s; phaseT = T; L(string.Format("t {0,6:F1} s  frame {1,5}  step {2}: {3}", T, frames, s, why)); }

        static void Begin(bool quitWhenDone)
        {
            quit = quitWhenDone;
            lines.Clear(); chaptersShown.Clear();
            step = -1; errors = 0; problems = 0; recording = false; giantDone = candleDone = battleWas = false; battleBoss = ""; defaultMaxSpeed = -1f;
            lastCut = ""; cutscenes = 0;
            L("story full playthrough video " + DateTime.Now + " (builder " + WFT_Builder.Version + "), scene " + WFT_StoryScene.TeamScene);
            Directory.CreateDirectory(ShotDir);
            foreach (var f in Directory.GetFiles(ShotDir, "*.png")) File.Delete(f);
            EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene, OpenSceneMode.Single);
            SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", false);        // the whole game: title, story, film
            var gameView = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameView != null) { var w = EditorWindow.GetWindow(gameView, false, null, !quitWhenDone); w.position = new Rect(40, 40, 1600, 940); }
            SessionState.SetBool("WFT.StoryDemo.RunInBackgroundWas", PlayerSettings.runInBackground);
            PlayerSettings.runInBackground = true;
            Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            realStart = EditorApplication.timeSinceStartup;
            EditorApplication.isPlaying = true;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (stack.Contains("UnityEditor.Search") || stack.Contains("UnityEditor.EditorApplication.Internal_CallDelayFunctions")) return;
            errors++;
            if (errors <= 12) L("  console " + type + ": " + msg.Split('\n')[0] + (stack.Length > 0 ? " @ " + stack.Split('\n')[0] : ""));
        }

        // ---------------------------------------------------------------- scene objects (the team's internals by reflection)
        static DigiPhantLocomotion Loco => UnityEngine.Object.FindAnyObjectByType<DigiPhantLocomotion>();
        static BossDirector Director => UnityEngine.Object.FindAnyObjectByType<BossDirector>();
        static StoryFlowGlue Glue => UnityEngine.Object.FindAnyObjectByType<StoryFlowGlue>();
        static BossActor Boss(string id) => Director != null ? Director.bosses.FirstOrDefault(b => b != null && b.bossId == id) : null;
        static object Get(object o, string name) { if (o == null) return null; var t = o.GetType(); var p = t.GetProperty(name, Any); if (p != null) return p.GetValue(o); return t.GetField(name, Any)?.GetValue(o); }
        static bool Flag(object o, string name) => Get(o, name) is bool b && b;
        static float TrainS => Glue != null ? Glue.TrainS : -1f;

        static float StopOf(BossActor b)
        {
            if (b == null) return -1f;
            var f = typeof(BossActor).GetField("vendingEncounterStop", Any);
            float v = f != null ? Convert.ToSingle(f.GetValue(b)) : 0f;
            return v > 0.01f ? v : b.StopS;
        }

        static object ActiveBattle() => typeof(DigiPhantLocomotion).Assembly.GetType("DigiPhant.BossBattle")?.GetProperty("Active", Any)?.GetValue(null);
        static string BattleBossId()
        {
            var b = ActiveBattle(); if (b == null) return "";
            foreach (var n in new[] { "boss", "Boss", "enemy", "actor" }) if (Get(b, n) is BossActor a) return a.bossId;
            foreach (var f in b.GetType().GetFields(Any)) if (f.FieldType == typeof(BossActor) && f.GetValue(b) is BossActor a2) return a2.bossId;
            return "?";
        }

        // the team's puzzle test hook stalls (see WFT_StoryPlayTest.PuzzleAssist): feed the picker's raise like a camera would
        static int assistFrame;
        static void PuzzleAssist()
        {
            var ch = Get(ActiveBattle(), "challenge");
            if (ch == null || ch.GetType().Name != "ShowcasePuzzle") return;
            if (Get(ch, "phase")?.ToString() != "Locked") return;
            assistFrame++;
            var t = ch.GetType();
            t.GetField("received", Any)?.SetValue(ch, Time.unscaledTime);
            t.GetField("pickerTracked", Any)?.SetValue(ch, true);
            t.GetField("pickerPose", Any)?.SetValue(ch, assistFrame % 2 == 0 ? 4 : 0);
        }

        static void Pulse(int mask, int period = 150, int hold = 60) => TDFTestDriver.Gesture(Time.frameCount % period < hold ? mask : 0);

        static void Chapter(string key, string text)
        {
            if (!chaptersShown.Add(key)) return;
            L(string.Format("t {0,6:F1} s  chapter: {1}", T, text));
            pendingShot = "chapter_" + key;
        }

        // ---------------------------------------------------------------- the run
        static void Tick()
        {
            try { Run1(); }
            catch (Exception e) { L("ERROR " + e); problems++; Stop(); }
        }

        static void Run1()
        {
            if (step == 99) { if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup - stopReal > 8) Finish(); return; }
            if (!EditorApplication.isPlaying) { if (EditorApplication.timeSinceStartup - realStart > 40) { L("play mode did not start"); problems++; Finish(); } return; }
            UseSimulatedInputs();
            if (step == -1) { StartRecording(); Next(0, "play mode, recording"); return; }
            if (EditorApplication.timeSinceStartup - realStart > 75 * 60) { L("FAIL real-time limit (75 min)"); problems++; Stop(); return; }
            if (T > 14 * 60) { L("FAIL game-time limit (14 min)"); problems++; Stop(); return; }

            KeepView();
            var loco = Loco;
            // the transition cutscenes (WFT_CutsceneDirector): the game is held by the director, nothing to drive meanwhile
            var cut = WinterFairyTale.WFT_CutscenePlayer.Current;
            string cutName = cut != null && cut.Playing ? cut.name : "";
            if (cutName != lastCut)
            {
                if (cutName != "") { L(string.Format("t {0,6:F1} s  cutscene starts: {1} (train s {2:F1})", T, cutName, TrainS)); pendingShot = "cut_" + cutName.Replace(" ", ""); cutscenes++; }
                else L(string.Format("t {0,6:F1} s  cutscene over: {1}", T, lastCut));
                lastCut = cutName;
            }
            if (cutName != "") { phaseT = T; return; }
            bool battle = TDFTestDriver.BattleActive;
            if (battle && !battleWas) { battleBoss = BattleBossId(); L(string.Format("t {0,6:F1} s  encounter starts: {1} (train s {2:F1})", T, battleBoss, TrainS)); if (loco != null) loco.StopMotion(); }
            if (!battle && battleWas) { battleEndT = T; L(string.Format("t {0,6:F1} s  encounter over: {1}", T, battleBoss)); if (battleBoss == "giant") giantDone = true; if (battleBoss == "candle") candleDone = true; }
            battleWas = battle;
            if (battle) { TDFTestDriver.BattleAutoHit(); PuzzleAssist(); }
            if (T >= nextCheckShot) { nextCheckShot = T + 15f; pendingShot = "t" + ((int)T).ToString("000"); }

            switch (step)
            {
                case 0:   // the title screen
                    Chapter("title", "Phanny's Birthday Ride  ·  full playthrough (auto-played)");
                    if (TDFTestDriver.GuideActive && Age > 4f) Next(1, "title shown, OK gesture");
                    else if (Age > 60f) { L("FAIL no title screen"); problems++; Next(5, "skip to the ride"); }
                    break;
                case 1:
                    TDFTestDriver.Gesture(1);
                    if (TDFTestDriver.StoryActive) Next(2, "story card");
                    else if (Age > 15f) { L("FAIL the OK gesture was not taken"); problems++; Next(5, "skip"); }
                    break;
                case 2: if (Age > 3f) Next(3, "story pages"); break;
                case 3:
                    Pulse(2);
                    if (!TDFTestDriver.StoryActive) Next(4, "story done, opening film");
                    else if (Age > 60f) { L("FAIL story card stuck"); problems++; Next(4, "film"); }
                    break;
                case 4:   // the opening film plays to its end, then the coal fight starts at the boarding
                    foreach (var vp in UnityEngine.Object.FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
                        if (vp.timeUpdateMode != VideoTimeUpdateMode.GameTime) vp.timeUpdateMode = VideoTimeUpdateMode.GameTime;
                    if (battle) { Chapter("coal", "Level 1  ·  The kitchen  ·  the coal imp (hearth fire)"); Next(5, "coal fight"); }
                    else if (Age > 75f) { TDFTestDriver.SkipFilm(); if (Age > 100f) { L("FAIL the coal fight did not start"); problems++; Next(5, "ride"); } }
                    break;
                case 5:   // riding and the encounters (they start by themselves at each boss's stop)
                    Ride(loco, battle);
                    break;
                case 6:   // the birthday ending
                    {
                        var ending = UnityEngine.Object.FindAnyObjectByType<RoyalRiderModeling.EndingSequence>();
                        if (ending == null || !ending.IsRunning || ending.Clock > RoyalRiderModeling.EndingSequence.Duration + 1f)
                        { if (Age > 4f) { L(string.Format("ending finished (clock {0:F1} s of {1:F1})", ending != null ? ending.Clock : -1f, RoyalRiderModeling.EndingSequence.Duration)); Stop(); } }
                        else phaseT = T;
                        if (T - endingStart > 70f) { L("ending ran past 70 s, stopping"); Stop(); }
                    }
                    break;
            }
        }

        static float endingStart;
        static string lastCut = "";
        static int cutscenes;

        static void Ride(DigiPhantLocomotion loco, bool battle)
        {
            if (loco == null) return;
            if (TDFTestDriver.GuideActive) { if (Age > 3f) Pulse(2); return; }          // the ride guide (and any other guide card)
            if (TDFTestDriver.StoryActive) { Pulse(2); return; }
            var ending = UnityEngine.Object.FindAnyObjectByType<RoyalRiderModeling.EndingSequence>();
            if (ending != null && ending.IsRunning) { Chapter("party", "Level 5  ·  The birthday party"); endingStart = T; Next(6, "ending"); return; }
            if (battle || candleDone) return;
            float s = TrainS;
            var g = Glue;
            // chapter lines as the train nears each boss
            var giant = Boss("giant"); var ghost = Boss("ghost"); var candle = Boss("candle");
            if (giant != null && s > StopOf(giant) - 60f && !giant.IsDefeated) Chapter("giant", "Level 2  ·  The misty forest  ·  the campfire giant");
            // (L2 v3: no chapter card after the forest cutscene: Cut4 ends with everyone boarding at the forest pickup)
            if (ghost != null && s > StopOf(ghost) - 75f && !ghost.IsDefeated) Chapter("ghost", "Level 3  ·  The crystal mine  ·  the will-o'-wisp lady");
            if (candle != null && s > StopOf(candle) - 45f && !candle.IsDefeated) Chapter("candle", "Level 4  ·  The castle  ·  the candle");
            // after the giant the glue walks everyone through the mist and moves the train: wait for it
            if (giantDone && (g == null || g.ForestMoves == 0)) { if (T - battleEndT < 25f) return; }
            if (T - battleEndT < 2.0f) return;
            if (Flag(loco, "Boarding")) return;
            var shop = Get(loco, "Shop");
            // brake before the next boss's stop (the game begins the encounter when the train reaches it)
            if (defaultMaxSpeed < 0f) defaultMaxSpeed = loco.railMaxSpeed;
            float next = float.MaxValue;
            foreach (var b in new[] { giant, ghost, candle }) if (b != null && !b.IsDefeated) { float st = StopOf(b); if (st > s - 0.5f) next = Mathf.Min(next, st); }
            float d = next - s;
            loco.railMaxSpeed = d < 30f ? Mathf.Lerp(2.2f, defaultMaxSpeed, Mathf.Clamp01((d - 4f) / 26f)) : defaultMaxSpeed;
            if (Flag(shop, "HandlingStop")) return;
            if (!Flag(loco, "ManualRailDrive"))
            {
                typeof(DigiPhantLocomotion).GetMethod("StartManualRailDrive", Any)?.Invoke(loco, null);
                L(string.Format("t {0,6:F1} s  manual drive from s {1:F1} (manual {2})", T, s, Flag(loco, "ManualRailDrive")));
            }
        }

        // ---------------------------------------------------------------- recording
        static MediaEncoder enc;
        static RenderTexture screenRt, fitRt;
        static Texture2D frameTex;
        static int frames, channels;
        static bool audioOn;
        static bool previousAudioMute;
        static bool audible;
        static string pendingShot;
        static double stopReal;

        static void StartRecording()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(VideoFile));
            if (File.Exists(VideoFile)) File.Delete(VideoFile);
            Time.captureFramerate = FPS;
            // -wftFrameBudget: the team's FrameBudget as in a normal Play (it leaves itself out of -executeMethod runs), so a
            // flicker check sees what players see
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wftFrameBudget") >= 0)
            {
                var fb = typeof(DigiPhantLocomotion).Assembly.GetType("DigiPhant.FrameBudget");
                if (fb != null && UnityEngine.Object.FindAnyObjectByType(fb) == null) { var fbGo = new GameObject("TDF Frame Budget (test)"); fbGo.AddComponent(fb); }
                L("FrameBudget on (as in a normal Play): " + (fb != null && UnityEngine.Object.FindAnyObjectByType(fb) != null));
            }
            var still = Path.Combine("TDF_Renders", "camera_layout_mock", "camera_mock.jpg");
            if (CameraStrip.TestPicture == null && File.Exists(still)) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(still)); CameraStrip.TestPicture = t; }
            var vattr = new VideoTrackAttributes { frameRate = new MediaRational(FPS), width = VW, height = VH, includeAlpha = false, bitRateMode = VideoBitrateMode.High };
            channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            previousAudioMute = EditorUtility.audioMasterMute;
            EditorUtility.audioMasterMute = false;
            audible = false;
            audioOn = AudioRenderer.Start();
            if (audioOn)
            {
                var aattr = new AudioTrackAttributes { sampleRate = new MediaRational(AudioSettings.outputSampleRate), channelCount = (ushort)channels, language = "en" };
                enc = new MediaEncoder(VideoFile, vattr, aattr);
            }
            else enc = new MediaEncoder(VideoFile, vattr);
            frameTex = new Texture2D(VW, VH, TextureFormat.RGBA32, false);
            var black = new Color32[VW * VH]; for (int i = 0; i < black.Length; i++) black[i] = new Color32(0, 0, 0, 255);
            frameTex.SetPixels32(black); frameTex.Apply(false);
            frames = 0; nextCheckShot = 0f;
            var go = new GameObject("_WFT_DemoCapture") { hideFlags = HideFlags.DontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<WFT_DemoCapture>();
            recording = true;
            L("recording " + VW + "x" + VH + " at " + FPS + " fps, sound " + (audioOn ? AudioSettings.outputSampleRate + " Hz x " + channels : "off (AudioRenderer did not start)") + ", UV starts at top " + SystemInfo.graphicsUVStartsAtTop);
        }

        /// <summary>The game view after everything (UI included) was drawn: into the video, pillar- / letter-boxed to 16:9.</summary>
        internal static void CaptureFrame()
        {
            if (!recording || enc == null) return;
            int sw = Screen.width, sh = Screen.height;
            if (sw < 16 || sh < 16) return;
            if (screenRt == null || screenRt.width != sw || screenRt.height != sh)
            {
                if (screenRt != null) screenRt.Release();
                screenRt = new RenderTexture(sw, sh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                float a = sw / (float)sh;
                int fw = a >= VW / (float)VH ? VW : Mathf.RoundToInt(VH * a) & ~1;
                int fh = a >= VW / (float)VH ? Mathf.RoundToInt(VW / a) & ~1 : VH;
                if (fitRt != null) fitRt.Release();
                fitRt = new RenderTexture(fw, fh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                L("game view " + sw + "x" + sh + " -> " + fw + "x" + fh + " in the " + VW + "x" + VH + " frame");
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(screenRt);
            bool flip = SystemInfo.graphicsUVStartsAtTop;
            Graphics.Blit(screenRt, fitRt, new Vector2(1f, flip ? -1f : 1f), new Vector2(0f, flip ? 1f : 0f));
            var prev = RenderTexture.active;
            RenderTexture.active = fitRt;
            frameTex.ReadPixels(new Rect(0, 0, fitRt.width, fitRt.height), (VW - fitRt.width) / 2, (VH - fitRt.height) / 2);
            frameTex.Apply(false);
            RenderTexture.active = prev;
            enc.AddFrame(frameTex);
            if (audioOn)
            {
                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                if (n > 0)
                {
                    using (var buf = new NativeArray<float>(n * channels, Allocator.Temp))
                    {
                        AudioRenderer.Render(buf);
                        if (!audible)
                            for (int i = 0; i < buf.Length; i++)
                                if (Mathf.Abs(buf[i]) > .001f)
                                {
                                    audible = true;
                                    L("Audible game mix at video time " + T.ToString("F2") + " s");
                                    break;
                                }
                        enc.AddSamples(buf);
                    }
                }
            }
            if (pendingShot != null) { File.WriteAllBytes(Path.Combine(ShotDir, frames.ToString("D5") + "_" + pendingShot + ".png"), frameTex.EncodeToPNG()); pendingShot = null; }
            frames++;
        }

        /// <summary>No camera in a recording: keep the team's tracking sidebar closed (its static panel flag).</summary>
        static void KeepView()
        {
            var f = typeof(DigiPhantController).GetField("panelOpen", Any);
            if (f != null && f.GetValue(null) is bool open && open) f.SetValue(null, false);
        }

        static void Stop()
        {
            if (step == 99) return;
            L(string.Format("t {0,6:F1} s  stop: {1} frames = {2:F1} s of video, {3:F0} s real", T, frames, frames / (float)FPS, EditorApplication.timeSinceStartup - realStart));
            recording = false;
            if (enc != null) { enc.Dispose(); enc = null; }
            if (audioOn) { AudioRenderer.Stop(); audioOn = false; }
            EditorUtility.audioMasterMute = previousAudioMute;
            Time.captureFramerate = 0;
            var loco = Loco; if (loco != null && defaultMaxSpeed > 0f) loco.railMaxSpeed = defaultMaxSpeed;
            L("console errors: " + errors);
            L("transition cutscenes played: " + cutscenes + " of 4");
            if (cutscenes < 4) problems++;
            L("RESULT: " + (problems == 0 && File.Exists(VideoFile) ? "OK" : "PROBLEMS (" + problems + ")") + " - " + VideoFile + (File.Exists(VideoFile) ? " (" + (new FileInfo(VideoFile).Length / 1048576f).ToString("F1") + " MB)" : " missing"));
            step = 99; stopReal = EditorApplication.timeSinceStartup;
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            if (screenRt != null) { screenRt.Release(); screenRt = null; }
            if (fitRt != null) { fitRt.Release(); fitRt = null; }
            PlayerSettings.runInBackground = SessionState.GetBool("WFT.StoryDemo.RunInBackgroundWas", false);
            step = -2;
            if (quit) EditorApplication.Exit(0);
        }
    }

    /// <summary>Play-mode helper of the playthrough video: grabs each finished frame and draws the chapter line.</summary>
    public class WFT_DemoCapture : MonoBehaviour
    {
        IEnumerator Start()
        {
            var eof = new WaitForEndOfFrame();
            while (true) { yield return eof; WFT_StoryDemoVideo.CaptureFrame(); }
        }
    }
}
