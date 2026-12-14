using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// TDF: plays the game with the real webcam (no test picture) and checks the camera strip end to end:
// title with the big tracking panel, the strip after the title, Tab opening and closing the panel again.
// Start Unity the way Finder does (`open -a Unity --args ... -executeMethod TDF_LiveCameraCheck.Run`) so macOS
// gives Unity its own camera permission. Shots and a log go to TDF_Renders/camera_live_check; quits when done.
public static class TDF_LiveCameraCheck
{
    const string Scene = "Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity";
    static string Out => Path.Combine(Path.GetDirectoryName(Application.dataPath), "TDF_Renders", "camera_live_check");
    static readonly List<string> log = new();
    static int step;
    static double phaseStart, nextNote, shopStart;
    static bool battleShot, afterFightShot;
    static bool Shelves() => CameraStrip.ShelvesOnScreen();
    static bool quit;

    [MenuItem("Tools/TDF/Live Camera Strip Check")]
    public static void RunMenu() => Begin(false, false);
    public static void Run() => Begin(true, false);
    // Straight to the first water shop with the webcam (the "Test first water shop with webcam" practice):
    // the strip over the shop guide book, then at the top left on the shelves.
    [MenuItem("Tools/TDF/Live Camera Strip Check (Water Shop)")]
    public static void RunShopMenu() => Begin(false, true);
    public static void RunShop() => Begin(true, true);

    static void Begin(bool quitWhenDone, bool shop)
    {
        quit = quitWhenDone; step = shop ? 20 : 0; log.Clear(); battleShot = afterFightShot = false;
        if (shop)
        {
            SessionState.SetBool("DigiPhant.FirstShopPractice", true);
            SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", true);
        }
        Directory.CreateDirectory(Out);
        EditorSceneManager.OpenScene(Scene);
        var gameView = Type.GetType("UnityEditor.GameView,UnityEditor");
        if (gameView != null) { var w = EditorWindow.GetWindow(gameView, false, null, !quitWhenDone); w.position = new Rect(40, 40, 1600, 940); }
        SessionState.SetBool("TDF.LiveCheck.RunInBackgroundWas", PlayerSettings.runInBackground);
        PlayerSettings.runInBackground = true;
        CameraStrip.TestPicture = null;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        phaseStart = EditorApplication.timeSinceStartup;
        EditorApplication.isPlaying = true;
        Note("live camera check started");
    }

    static double Age => EditorApplication.timeSinceStartup - phaseStart;
    static void Next(string why) { step++; phaseStart = EditorApplication.timeSinceStartup; Note($"step {step}: {why}"); }
    static void Note(string s)
    {
        log.Add($"{EditorApplication.timeSinceStartup:0.0} {s}");
        File.WriteAllLines(Path.Combine(Out, "live_check_log.txt"), log);
    }
    static void Shot(string name) { ScreenCapture.CaptureScreenshot(Path.Combine(Out, name + ".png")); Note("shot " + name); }

    static DigiPhantCameraPreview LivePreview()
    {
        DigiPhantCameraPreview best = null;
        foreach (var p in UnityEngine.Object.FindObjectsByType<DigiPhantCameraPreview>())
            if (p.isActiveAndEnabled && (!best || (p.HasLiveFrame && !best.HasLiveFrame))) best = p;
        return best;
    }

    static string State()
    {
        var p = LivePreview();
        string cam = p ? $"camera live={p.HasLiveFrame} status=\"{p.Status}\" on {p.gameObject.name}" : "camera: no preview component";
        return $"{cam} | panel open={PanelOpen()} | strip: {CameraStrip.Report}";
    }

    // DigiPhantController keeps these internal; the check only reads the panel state and presses its Tab switch.
    static DigiPhantController Controller() => LivePreview() ? LivePreview().GetComponent<DigiPhantController>() : null;
    static bool PanelOpen()
    {
        var c = Controller();
        var prop = typeof(DigiPhantController).GetProperty("ControlsVisible", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return c && prop != null && (bool)prop.GetValue(c);
    }
    static void PressTab()
    {
        var c = Controller();
        typeof(DigiPhantController).GetMethod("ToggleRidePanel", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(c, null);
    }

    static void Tick()
    {
        try { Step(); }
        catch (Exception e) { Note("ERROR " + e); Finish(); }
    }

    static void Step()
    {
        if (!EditorApplication.isPlaying) { if ((step == 9 || step == 29) && Age > 3) Finish(); return; }   // 9 and 29 mean "stopping"; 20 is the shop start
        if (EditorApplication.timeSinceStartup > nextNote) { nextNote = EditorApplication.timeSinceStartup + 3; Note(State()); }
        var preview = LivePreview();
        switch (step)
        {
            case 0: if (TDFTestDriver.GuideActive && Age > 3) Next("title shown"); else if (Age > 60) Stop("no title"); break;
            case 1:   // wait for real camera frames on the title
                if (preview && preview.HasLiveFrame && Age > 4) { Shot("1_title_live"); Next("camera live on title"); }
                else if (Age > 45) { Shot("1_title_no_camera"); Next("camera did not go live in 45 s"); }
                break;
            case 2: TDFTestDriver.Gesture(1); if (TDFTestDriver.StoryActive) Next("left the title (simulated arms up)"); else if (Age > 30) Stop("title did not advance (a real player in view with arms down overrides the simulated arms up)"); break;
            case 3: TDFTestDriver.Gesture(0); if (Age > 2.5) { Shot("2_story_strip"); Next("story with strip"); } break;
            case 4: PressTab(); Next("Tab pressed"); break;
            // a shot is taken at the end of the frame, so never press Tab in the same tick as a shot
            case 5: if (Age > 1.5) { Note("after Tab " + State()); Shot("3_tab_panel_open"); Next("panel shot"); } break;
            case 6: if (Age > .5) { PressTab(); Next("Tab pressed again"); } break;
            case 7: if (Age > 1.5) { Note("after second Tab " + State()); Shot("4_tab_panel_closed"); Next("done"); } break;
            case 8: if (Age > 1) { Note("final " + State()); EditorApplication.isPlaying = false; step = 9; phaseStart = EditorApplication.timeSinceStartup; } break;
            // water shop practice: no title here, so close the panel the way Tab would
            case 20: if (Age > 4 && preview) { if (PanelOpen()) PressTab(); Next("at the shop, panel closed"); } else if (Age > 40) Stop("no camera preview at the shop"); break;
            case 21: if (TDFTestDriver.GuideActive && Age > 2.5) { Shot("5_shop_guide"); Next("shop guide shot"); } else if (Age > 25) { Note("shop guide never opened"); Next("no guide"); } break;
            case 22: TDFTestDriver.Gesture(1); if (!TDFTestDriver.GuideActive && Age > 1) Next("guide closed (simulated arms up)"); else if (Age > 30) Stop("shop guide did not close"); break;
            case 23: TDFTestDriver.Gesture(0); if (Age > 3) { Note("at the stop " + State()); Shot("6_at_stop"); shopStart = EditorApplication.timeSinceStartup; Next("stop shot"); } break;
            case 24:   // a stop can open with a boss fight: auto-play it, then wait for the shelves
                if (TDFTestDriver.BattleActive)
                {
                    TDFTestDriver.BattleAutoHit();
                    if (!battleShot && TDFTestDriver.BattleState == "cue") { battleShot = true; Note("fight " + State()); Shot("7_stop_fight"); }
                    phaseStart = EditorApplication.timeSinceStartup;
                }
                else if (Shelves() && Age > 2) { Note("shelves " + State()); Shot("8_shop_shelves"); Next("shelves shot"); }
                else if (!Shelves() && !afterFightShot && Age > 3) { afterFightShot = true; Note("after the fight " + State()); Shot("7b_after_fight"); }
                if (EditorApplication.timeSinceStartup - shopStart > 180) Stop("stop fight took too long");
                break;
            case 25: if (Age > 1) { Note("final " + State()); EditorApplication.isPlaying = false; step = 29; phaseStart = EditorApplication.timeSinceStartup; } break;
        }
    }

    static void Stop(string why) { Note("FAILED " + why); Note("final " + State()); EditorApplication.isPlaying = false; step = 9; phaseStart = EditorApplication.timeSinceStartup; }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        PlayerSettings.runInBackground = SessionState.GetBool("TDF.LiveCheck.RunInBackgroundWas", false);
        SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", false);
        AssetDatabase.SaveAssets();
        Note("finished");
        if (quit) EditorApplication.Exit(0);
    }
}
