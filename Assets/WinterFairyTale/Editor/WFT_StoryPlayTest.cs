// Winter Fairy Tale - story v2 play test: the team's game scene (WinterFairyTale_RoyalRider_Modeling.unity) in real play
// mode, with Isabel's four boss encounters played by the team's own test hooks (TDFTestDriver: free water, auto input).
// For each boss in ride order the train is put at its stop (like StoryFlowGlue moves it), the encounter is started and
// played to the end, and the result is checked: which minigame ran, the boss became a friend on a seat; after the giant
// the train must be moved through the mist to the forest pickup (StoryFlowGlue). L4 (castle): the puzzle room door opens by
// itself as the train comes close, the train is held at the door for the meeting (Cut5_Castle), the jigsaw is played in
// the room, the candle stays on foot, the hall doors open and the lights come up, everyone walks into the hall
// (Cut6_Hall), the four cake candles light one by one and the team's ending plays from its dance. Screenshots of the game view go to StoryPlayShots/ (Temp/ is emptied when the editor quits).
// Needs an editor window (the game view renders the encounters): menu Tools > Winter Fairy Tale > Story: play test, or
//   Unity -projectPath . -executeMethod WinterFairyTale.EditorTools.WFT_StoryPlayTest.RunAndQuit
// Writes WFT_STORY_PLAYTEST_LOG.txt. Nothing is saved; the scene is not changed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static class WFT_StoryPlayTest
    {
        const string LogFile = "WFT_STORY_PLAYTEST_LOG.txt", ShotDir = "StoryPlayShots";
        static readonly string[] AllBosses = { "coal", "giant", "ghost", "candle" };
        static string[] Order = AllBosses;
        static readonly Dictionary<string, string> ExpectGame = new Dictionary<string, string>
            { { "coal", "water fight" }, { "giant", "Follow the Little Flame" }, { "ghost", "Amethyst Hunt" }, { "candle", "Candler's Puzzle" } };

        static readonly List<string> lines = new List<string>();
        static int fails, errors, step, bossIndex;
        static double phaseStart;
        static bool quit;
        static string lastState = "";
        static readonly HashSet<string> shots = new HashSet<string>();
        static float battleTime;
        static bool candleCamLogged;

        [MenuItem("Tools/Winter Fairy Tale/Story: play test (team scene, four minigames)", false, 71)]
        public static void Run() { Begin(false); }
        public static void RunAndQuit() { Begin(true); }

        static void L(string s) { lines.Add(s); Flush(); }
        static void Check(bool ok, string what) { if (!ok) fails++; L((ok ? "  [PASS] " : "  [FAIL] ") + what); }
        static void Flush() { try { File.WriteAllLines(LogFile, lines); } catch { } }
        static double Age => EditorApplication.timeSinceStartup - phaseStart;
        static void Next(int s) { step = s; phaseStart = EditorApplication.timeSinceStartup; }

        static void Begin(bool quitWhenDone)
        {
            quit = quitWhenDone;
            lines.Clear(); shots.Clear(); fails = 0; errors = 0; bossIndex = 0; lastState = ""; candleCamLogged = false;
            // -wftStoryOnly <id>[,<id>]: only these bosses (e.g. ghost), the train is moved to each stop as usual
            Order = AllBosses;
            var args = Environment.GetCommandLineArgs();
            int oi = Array.IndexOf(args, "-wftStoryOnly");
            if (oi >= 0 && oi + 1 < args.Length) Order = args[oi + 1].Split(',').Where(x => AllBosses.Contains(x)).ToArray();
            L("story play test " + DateTime.Now + " (builder " + WFT_Builder.Version + "), scene " + WFT_StoryScene.TeamScene);
            Directory.CreateDirectory(ShotDir);
            foreach (var f in Directory.GetFiles(ShotDir, "*.png")) File.Delete(f);
            EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene, OpenSceneMode.Single);
            SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", true);
            var gameView = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameView != null) { var w = EditorWindow.GetWindow(gameView, false, null, !quitWhenDone); w.position = new Rect(40, 40, 1600, 940); }
            SessionState.SetBool("WFT.StoryPlay.RunInBackgroundWas", PlayerSettings.runInBackground);
            PlayerSettings.runInBackground = true;
            Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            Next(0);
            EditorApplication.isPlaying = true;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (stack.Contains("UnityEditor.Search") || stack.Contains("UnityEditor.EditorApplication.Internal_CallDelayFunctions")) return;   // the editor's own indexer at start-up
            errors++;
            if (errors <= 12) L("  console " + type + ": " + msg.Split('\n')[0] + (stack.Length > 0 ? " @ " + stack.Split('\n')[0] : ""));
        }

        static void Shot(string name)
        {
            if (!shots.Add(name)) return;
            ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, name + ".png"));
            L("    shot " + name);
        }

        // ---------------------------------------------------------------- scene objects
        static DigiPhantLocomotion Loco => UnityEngine.Object.FindAnyObjectByType<DigiPhantLocomotion>();
        static BossDirector Director => UnityEngine.Object.FindAnyObjectByType<BossDirector>();
        static StoryFlowGlue Glue => UnityEngine.Object.FindAnyObjectByType<StoryFlowGlue>();
        static BossActor Boss(string id) => Director != null ? Director.bosses.FirstOrDefault(b => b != null && b.bossId == id) : null;

        static object ActiveBattle()
        {
            var t = typeof(DigiPhantLocomotion).Assembly.GetType("DigiPhant.BossBattle");
            return t?.GetProperty("Active", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null);
        }

        static string BattleGame(object battle)
        {
            if (battle == null) return "-";
            var t = battle.GetType();
            var ch = t.GetField("challenge", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(battle);
            var title = t.GetField("title", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(battle) as string;
            return ch == null ? "water fight" : (title ?? ch.GetType().Name) + " (" + ch.GetType().Name + ")";
        }

        static float StopOf(BossActor b)
        {
            var f = typeof(BossActor).GetField("vendingEncounterStop", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            float v = f != null ? Convert.ToSingle(f.GetValue(b)) : 0f;
            return v > 0.01f ? v : b.StopS;
        }

        static bool MoveTrain(float s)
        {
            var loco = Loco; if (loco == null) return false;
            var t = typeof(DigiPhantLocomotion);
            var rd = t.GetField("railDistance", BindingFlags.Instance | BindingFlags.NonPublic);
            var place = t.GetMethod("PlaceOnRail", BindingFlags.Instance | BindingFlags.NonPublic);
            if (rd == null || place == null) return false;
            loco.StopMotion();
            rd.SetValue(loco, s);
            place.Invoke(loco, null);
            loco.UpdateRailCamera();
            if (Director != null) Director.ReportTrainS(s, 0f);
            return true;
        }

        // The team's ShowcasePuzzle.TestInput sets pickerCanDrop when a piece is locked, but the puzzle's own update clears it the
        // next frame because no fresh camera packet came in, so the drop never happens (the auto play stalls at 0 / 12). Here
        // the picker's raise is fed like a camera would: a fresh packet every frame, both arms up on every other frame.
        static int assistFrame;
        static void PuzzleAssist()
        {
            var ch = ActiveBattle() is object b ? b.GetType().GetField("challenge", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(b) : null;
            if (ch == null || ch.GetType().Name != "ShowcasePuzzle") return;
            var t = ch.GetType(); const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var phase = t.GetField("phase", F)?.GetValue(ch)?.ToString();
            if (phase != "Locked") return;
            assistFrame++;
            t.GetField("received", F)?.SetValue(ch, Time.unscaledTime);
            t.GetField("pickerTracked", F)?.SetValue(ch, true);
            t.GetField("pickerPose", F)?.SetValue(ch, assistFrame % 2 == 0 ? 4 : 0);
        }

        static bool BattleInWorld(object battle)
        {
            if (battle == null) return false;
            var t = battle.GetType();
            bool inWorld = t.GetField("inWorld", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(battle) is bool b && b;
            bool covers = t.GetProperty("CoversScreen", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(battle) is bool c && c;
            var cam = t.GetField("cam", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(battle) as Camera;
            L("    mine view: in the scene " + inWorld + ", covers the screen " + covers + ", camera " + (cam != null ? cam.name + (cam.targetTexture != null ? " (renders to a texture)" : " (draws to the screen)") : "-"));
            return inWorld && !covers && cam != null && cam.targetTexture == null;
        }

        static StoryDoors Door(string name)
        {
            foreach (var d in UnityEngine.Object.FindObjectsByType<StoryDoors>(FindObjectsSortMode.None)) if (d.name == name) return d;
            return null;
        }

        static string SeatOf(BossActor b)
        {
            if (b == null || b.cuteForm == null) return "-";
            var p = b.cuteForm.parent;
            return p != null && p.name.ToLowerInvariant().Contains("seat") ? p.name : "(not on a seat: under " + (p != null ? p.name : "-") + ")";
        }

        // ---------------------------------------------------------------- the run
        static void Tick()
        {
            try { Run1(); }
            catch (Exception e) { L("ERROR " + e); fails++; Finish(); }
        }

        static void Run1()
        {
            if (step == 99) { if (!EditorApplication.isPlaying || Age > 6) Finish(); return; }
            if (!EditorApplication.isPlaying) { if (Age > 30) { L("play mode did not start"); fails++; Finish(); } return; }
            string id = bossIndex < Order.Length ? Order[bossIndex] : "";
            var boss = id.Length > 0 ? Boss(id) : null;
            switch (step)
            {
                case 0:   // settle; describe the wiring
                    if (Age < 6) return;
                    {
                        var loco = Loco; var dir = Director;
                        L("train: locomotion " + (loco != null) + ", track " + (loco != null && loco.railTrack != null ? loco.railTrack.length.ToString("F0") + " m" : "-") + ", rail distance " + (Glue != null ? Glue.TrainS.ToString("F1") : "-"));
                        if (dir != null) foreach (var b in dir.bosses) if (b != null) L("  boss " + b.order + " '" + b.bossId + "' at " + b.stationLabel + ", stop " + StopOf(b).ToString("F1") + " m, defeated " + b.IsDefeated);
                        Check(Glue != null, "story glue in the scene (StoryFlowGlue)");
                        // -wftFrameBudget: the team's FrameBudget as in a normal Play (it leaves itself out of -executeMethod runs)
                        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-wftFrameBudget") >= 0)
                        {
                            var fb = typeof(DigiPhantLocomotion).Assembly.GetType("DigiPhant.FrameBudget");
                            if (fb != null && UnityEngine.Object.FindAnyObjectByType(fb) == null) { var go = new GameObject("TDF Frame Budget (test)"); go.AddComponent(fb); }
                            L("  FrameBudget on (as in a normal Play): " + (fb != null && UnityEngine.Object.FindAnyObjectByType(fb) != null));
                        }
                        Shot("00_start");
                        Next(1);
                    }
                    break;
                case 1:   // the train to the boss's stop (the first boss: the train is already at the start station)
                    if (boss == null) { L("no boss '" + id + "'"); fails++; bossIndex++; if (bossIndex >= Order.Length) Next(50); return; }
                    L("== boss " + boss.order + " '" + id + "' (" + boss.stationLabel + ")");
                    lastState = ""; battleTime = 0f;
                    if (id == "candle") {
                        float s = StopOf(boss) - 14f;
                        // This test can jump directly here without visiting the earlier stations.
                        Loco.Initialise();
                        var shop = Loco.GetComponent<RideWaterShop>();
                        if (shop) shop.GetType().GetMethod("ResetStops", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(shop, new object[] { s });
                        L("  L4: train moved to s " + s.ToString("F1") + " (approaching the castle's east gate): " + MoveTrain(s)); Next(30); break; }
                    if (bossIndex > 0 || id != "coal") { float s = StopOf(boss) - 0.4f; L("  train moved to s " + s.ToString("F1") + ": " + MoveTrain(s)); }
                    Next(2);
                    break;
                case 2:   // the encounter starts (by the game itself, or by the test hook)
                    if (Age < 2.5) return;
                    if (!TDFTestDriver.BattleActive && !TDFTestDriver.BeginBattle(id)) { if (Age > 8) { Check(false, id + ": the encounter started"); bossIndex++; Next(bossIndex >= Order.Length ? 50 : 1); } return; }
                    {
                        string game = BattleGame(ActiveBattle());
                        L("  encounter: " + game);
                        Check(game.StartsWith(ExpectGame[id]), id + ": the minigame is " + ExpectGame[id] + " (got " + game + ")");
                        if (id == "ghost") Check(BattleInWorld(ActiveBattle()), "ghost: the claw game is played in the real mine with the ride's camera (no stage camera, nothing covers the screen)");
                        Next(3);
                    }
                    break;
                case 3:   // play it to the end
                    if (!TDFTestDriver.BattleActive)
                    {
                        L("  encounter finished after " + Age.ToString("F1") + " s");
                        Next(4); return;
                    }
                    TDFTestDriver.BattleAutoHit();
                    PuzzleAssist();
                    if (id == "candle" && Age > 6 && !candleCamLogged)
                    {
                        candleCamLogged = true;
                        var gc = Loco != null && Loco.followCamera != null ? Loco.followCamera : Camera.main;
                        Check(gc != null && gc.enabled && gc.cullingMask != 0 && gc.targetTexture == null, "candle: the jigsaw is drawn by the game camera (culling mask " + (gc != null ? gc.cullingMask.ToString() : "-") + ", target texture " + (gc != null && gc.targetTexture != null) + ")");
                    }
                    {
                        string st = TDFTestDriver.BattleState; float clock = TDFTestDriver.BattleClock;
                        if (st != lastState) { L("    t " + clock.ToString("F1") + " s: " + st); lastState = st; battleTime = clock; }
                        if (st == "intro" && clock - battleTime > 1.6f) Shot((bossIndex + 1) + "_" + id + "_a_intro");
                        if ((st == "challenge" || st == "cue") && clock - battleTime > 2.5f) Shot((bossIndex + 1) + "_" + id + "_b_play");
                        if ((st == "challenge" || st == "cue") && clock - battleTime > 9f) Shot((bossIndex + 1) + "_" + id + "_c_play");
                        if (st == "outro" && clock - battleTime > 0.8f) Shot((bossIndex + 1) + "_" + id + "_d_outro");
                        if (id == "ghost")   // the mine: the deal, the claw in the hall, the amethysts flying to her
                        {
                            if (st == "intro" && clock - battleTime > 6f) Shot("3_ghost_a2_deal");
                            if (st == "outro" && clock - battleTime > 2.4f) Shot("3_ghost_d2_handover");
                            if (st == "outro" && clock - battleTime > 5.2f) Shot("3_ghost_d3_handover");
                        }
                    }
                    if (Age > 240) { Check(false, id + ": the encounter ended within 240 s"); Next(4); }
                    break;
                case 4:   // the boss is a friend on a seat (L4: the candle stays on its feet in the puzzle room)
                    if (Age < 3) return;
                    Check(boss.IsDefeated, id + ": defeated (" + boss.state + ")");
                    if (id == "candle") Check(SeatOf(boss).StartsWith("("), id + ": its friend form stays on foot, no seat (everyone has got off) - " + SeatOf(boss));
                    else Check(!SeatOf(boss).StartsWith("("), id + ": its friend form sits on " + SeatOf(boss));
                    Shot((bossIndex + 1) + "_" + id + "_e_after");
                    Next(id == "giant" ? 10 : id == "candle" ? 34 : 5);
                    break;
                case 5: bossIndex++; Next(bossIndex >= Order.Length ? 50 : 1); break;
                case 10:  // the walk through the mist: the glue moves the train to the forest pickup
                    {
                        var g = Glue;
                        if (g != null && g.ForestMoves > 0)
                        {
                            float s = g.TrainS;
                            var secs = Loco.railTrack.sections;
                            int pi = secs.FindIndex(x => x.kind == "station" && x.label == "Station_ForestPickup");
                            bool inPick = pi >= 0 && s >= secs[pi].start - 0.5f && s <= secs[pi].end + 0.5f;
                            Check(inPick, "giant: the train was moved through the mist to the forest pickup (s " + s.ToString("F1") + (pi >= 0 ? ", station " + secs[pi].start.ToString("F0") + "-" + secs[pi].end.ToString("F0") : "") + ") - " + g.LastEvent);
                            Next(11); return;
                        }
                        if (Age > 20) { Check(false, "giant: the train was moved to the forest pickup within 20 s (glue " + (g != null ? g.LastEvent : "missing") + ")"); Next(5); }
                    }
                    break;
                case 11:  // L2 v3: Cut4 boards everyone at the forest pickup (pictures along the way)
                    if (Age > 2.5) Shot("2_giant_f_pickup");
                    if (Age > 6.5) Shot("2_giant_g_boarding");
                    if (Age > 10.8) Shot("2_giant_h_boarding");
                    if (Age > 13.4) Shot("2_giant_i_aboard");
                    if (Age > 13.6) Next(5);
                    break;
                case 20:  // the foyer door, the hall lights, the ending
                    {
                        var g = Glue; var doors = UnityEngine.Object.FindAnyObjectByType<StoryDoors>();
                        if (doors != null && doors.Amount > 0.3f) Shot("4_candle_f_door_opening");
                        if (doors != null && doors.Opened)
                        {
                            Check(true, "candle: the foyer door opened (" + (g != null ? g.LastEvent : "") + ")");
                            Next(21); return;
                        }
                        if (Age > 15) { Check(false, "candle: the foyer door opened within 15 s (amount " + (doors != null ? doors.Amount.ToString("F2") : "no door") + ")"); Next(21); }
                    }
                    break;
                case 21:
                    {
                        var mood = UnityEngine.Object.FindAnyObjectByType<PartyHallMood>();
                        var ending = UnityEngine.Object.FindAnyObjectByType<RoyalRiderModeling.EndingSequence>();
                        if (Age > 1.5) Shot("4_candle_g_hall_lights");
                        if (ending != null && ending.IsRunning)
                        {
                            Check(mood != null && mood.mood > 0.5f, "candle: the hall lights came up (mood " + (mood != null ? mood.mood.ToString("F2") : "-") + ")");
                            Check(true, "the birthday ending is playing");
                            Next(22); return;
                        }
                        if (Age > 15) { Check(false, "the birthday ending started within 15 s (ending " + (ending != null) + ")"); Next(50); }
                    }
                    break;
                case 22:  // the ending, a few pictures along the way
                    foreach (float t in new[] { 2f, 6f, 10f, 14f, 18f, 22f, 26f, 30f, 36f })
                        if (Age > t) Shot("5_ending_" + t.ToString("00") + "s");
                    if (Age > 38) Next(50);
                    break;
                // ---------------------------------------------------------------- L4 castle (2026-12-07)
                case 30:  // approaching: the room door is still shut
                    if (Age < 1.5) return;
                    {
                        var rd = Door("L4_RoomDoor");
                        Check(rd != null && rd.Amount < 0.01f, "candle: the puzzle room door is shut while the train is still far (amount " + (rd != null ? rd.Amount.ToString("F2") : "no door") + ")");
                        float s = StopOf(boss) - 7f; L("  train moved to s " + s.ToString("F1") + " (inside the door's reach): " + MoveTrain(s));
                        Next(31);
                    }
                    break;
                case 31:  // the door opens by itself; the train is held short of the stop
                    {
                        var rd = Door("L4_RoomDoor"); var g = Glue;
                        if (rd != null && rd.Amount > 0.35f) Shot("4_candle_a_room_door_opening");
                        if (rd != null && rd.Opened)
                        {
                            Check(true, "candle: the puzzle room door opened by itself as the train came close (" + (g != null ? g.LastEvent : "") + ")");
                            var dir = Director;
                            float hold = StopOf(boss) - (g != null ? g.meetHold : 0.8f);
                            Check(dir != null && Mathf.Abs(dir.holdAt - hold) < 0.02f, "candle: the train is held " + (g != null ? g.meetHold : 0.8f) + " m short of the stop (holdAt " + (dir != null ? dir.holdAt.ToString("F2") : "-") + ")");
                            L("  train moved to the hold point s " + hold.ToString("F2") + ": " + MoveTrain(hold));
                            Next(32); return;
                        }
                        if (Age > 8) { Check(false, "candle: the room door opened within 8 s (amount " + (rd != null ? rd.Amount.ToString("F2") : "no door") + ", glue " + (g != null ? g.LastEvent : "-") + ")"); Next(33); }
                    }
                    break;
                case 32:  // Cut5_Castle: everyone gets off once and meets the candle; then the jigsaw
                    {
                        var g = Glue; var cd = UnityEngine.Object.FindAnyObjectByType<WFT_CutsceneDirector>();
                        if (g != null && g.Castle == StoryFlowGlue.CastleStep.Meeting)
                        {
                            var pl = cd != null ? cd.Playing : null;
                            float c = pl != null ? pl.Clock : 0f;
                            foreach (float t in new[] { 1.5f, 4.0f, 7.0f, 11.0f, 15.0f, 19.5f, 24.0f }) if (c > t) Shot("4_candle_b_meet_" + t.ToString("00.0") + "s");
                        }
                        if (g != null && g.Castle >= StoryFlowGlue.CastleStep.Puzzle)
                        {
                            Check(cd != null && (cd.CastlePlayed & 1) != 0, "candle: the meeting cutscene played (Cut5_Castle) - " + (cd != null ? cd.LastEvent : "no director"));
                            var held = cd != null ? cd.CastleHeld : null;
                            Check(held && held.Holding && !held.gameObject.activeSelf, "candle: the meeting cast handed over to the puzzle cast");
                            Check(TDFTestDriver.BattleActive && !Loco.followElephant, "candle: the jigsaw starts on the last meeting frame");
                            Check(Mathf.Abs(Glue.TrainS - (StopOf(boss) - Glue.meetHold)) < .05f, "candle: the train stayed at the platform");
                            var audience = GameObject.Find("Puzzle audience");
                            Check(audience && audience.transform.childCount == 6 && audience.transform.Find("coal walking path"),
                                "candle: Phanny, two giraffes and three fire friends including Toasty are present");
                            var rider = Loco != null && Loco.travelRoot != null ? Loco.travelRoot.Find("Circus Elephant") : null;
                            var rr = rider != null ? rider.GetComponentInChildren<Renderer>() : null;
                            Check(rr == null || !rr.enabled, "candle: the riders on the train are hidden (they got off)");
                            Shot("4_candle_c_in_the_room");
                            Next(33); return;
                        }
                        if (Age > 45) { Check(false, "candle: the meeting ended within 45 s (glue " + (g != null ? g.Castle + " " + g.LastEvent : "-") + ")"); Next(33); }
                    }
                    break;
                case 33:  // the company is already in the room
                    if (Age < 1.0) return;
                    Next(2);
                    break;
                case 34:  // solved: the hall doors open, the lights come up
                    {
                        var hd = Door("L4_HallDoors"); var g = Glue;
                        var mood = UnityEngine.Object.FindAnyObjectByType<PartyHallMood>();
                        if (hd != null && hd.Amount > 0.4f) Shot("4_candle_f_hall_doors_opening");
                        if (hd != null && hd.Opened && mood != null && mood.mood > 0.5f)
                        {
                            Check(true, "candle: the hall doors opened and the lights came up (mood " + mood.mood.ToString("F2") + ") - " + (g != null ? g.LastEvent : ""));
                            Next(35); return;
                        }
                        if (Age > 20) { Check(false, "candle: the hall doors opened within 20 s (amount " + (hd != null ? hd.Amount.ToString("F2") : "no door") + ", mood " + (mood != null ? mood.mood.ToString("F2") : "-") + ")"); Next(35); }
                    }
                    break;
                case 35:  // Cut6_Hall: into the hall, the four candles one by one, then the ending from its dance
                    {
                        var g = Glue; var cd = UnityEngine.Object.FindAnyObjectByType<WFT_CutsceneDirector>();
                        var cc = UnityEngine.Object.FindAnyObjectByType<CakeCandles>();
                        var ending = UnityEngine.Object.FindAnyObjectByType<RoyalRiderModeling.EndingSequence>();
                        if (g != null && g.LastEvent != lastState) { L("    glue: " + g.LastEvent); lastState = g.LastEvent; }
                        var pl = cd != null ? cd.Playing : null;
                        if (g != null && g.Castle == StoryFlowGlue.CastleStep.HallWalk && pl != null)
                            foreach (float t in new[] { 2.0f, 8.0f, 13.0f, 15.9f, 16.7f, 17.5f, 18.4f, 21.0f }) if (pl.Clock > t) Shot("4_candle_g_hall_" + t.ToString("00.0") + "s");
                        if (ending != null && ending.IsRunning)
                        {
                            Check(cd != null && (cd.CastlePlayed & 2) != 0, "candle: everyone walked into the birthday hall (Cut6_Hall)");
                            bool giftsFirst = ending.GetComponent<RoyalRiderModeling.CastleGiftShop>() != null;
                            Check(cc != null && (giftsFirst ? cc.LitCount == 0 : cc.AllLit), "hall candle state on parade entry matches the gift flow");
                            Check(ending.StartedFromDance, "the birthday ending started from its dance (no second getting-off), clock " + ending.Clock.ToString("F1") + " s (dance " + RoyalRiderModeling.EndingSequence.DanceTime.ToString("F1") + " s)");
                            var mood = UnityEngine.Object.FindAnyObjectByType<PartyHallMood>();
                            Check(mood != null && mood.mood > 0.5f, "candle: the hall lights are up (mood " + (mood != null ? mood.mood.ToString("F2") : "-") + ")");
                            Check(true, "the birthday ending is playing");
                            Next(22); return;
                        }
                        if (Age > 50) { Check(false, "the birthday ending started within 50 s (glue " + (g != null ? g.Castle + " " + g.LastEvent : "-") + ", candles " + (cc != null ? cc.LitCount.ToString() : "-") + ")"); Next(50); }
                    }
                    break;
                case 50:
                    L("---- summary");
                    Check(errors == 0, "no errors or exceptions in the console (" + errors + ")");
                    L("RESULT: " + (fails == 0 ? "PASS" : "FAIL (" + fails + " problems)"));
                    EditorApplication.isPlaying = false;
                    Next(99);
                    break;
            }
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            PlayerSettings.runInBackground = SessionState.GetBool("WFT.StoryPlay.RunInBackgroundWas", false);
            SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", false);
            step = -1;
            Flush();
            if (quit) EditorApplication.Exit(0);
        }
    }
}
