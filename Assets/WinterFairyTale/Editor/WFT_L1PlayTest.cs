// Winter Fairy Tale - level 1 (the kitchen) in real play mode on the team's game scene, from the boarding to the ride:
//   cutscene 1 (foot of the stairs -> the kitchen, the stove already burning, the coal imp hidden) -> the coal fight in the
//   real kitchen with the game camera (pop out of the smoke, warning card, intro, auto-played fight, little friend) ->
//   in the same frame cutscene 2 (out of the door, down the carpet stair, up the ramp, into the train) -> the ride guide
//   -> the victory card -> Little Ember on its seat.
// Checks the order of the story beats, the boss facing the party, the stove fire on / out, the size of the little friend,
// the boarding steps being there the whole time, and the longest frames around the fight's end (the old hitch).
// The opening (title, story card, film) is skipped: the boarding starts straight away (ElephantBoarding.BeginIn).
// Needs an editor window (play mode): menu Tools > Winter Fairy Tale > Story: level 1 play test, or
//   Unity -projectPath . -executeMethod WinterFairyTale.EditorTools.WFT_L1PlayTest.RunAndQuit
// Log WFT_L1_PLAYTEST_LOG.txt, screenshots L1PlayShots/. Nothing is saved.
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
    public static class WFT_L1PlayTest
    {
        const string LogFile = "WFT_L1_PLAYTEST_LOG.txt", ShotDir = "L1PlayShots";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly List<string> lines = new List<string>();
        static readonly HashSet<string> shots = new HashSet<string>();
        static int step, fails, errors, warnings, lastFrame, lastShotFrame = -100;
        static bool quit;
        static double phaseStart, realStart;
        static string lastCut = "", lastState = "";
        static readonly List<string> order = new List<string>();
        static float worstFrame, worstFrameAt; static string worstWhere = "";
        static float fightEndClock = -1f; static int fightEndFrame = -1;
        static bool stepsAlwaysThere = true, coalSeenInCut1, guideAfterCut2Checked;

        [MenuItem("Tools/Winter Fairy Tale/Story: level 1 play test (kitchen, team scene)", false, 74)]
        public static void Run() { Begin(false); }
        public static void RunAndQuit() { Begin(true); }

        static void L(string s) { lines.Add(s); try { File.WriteAllLines(LogFile, lines); } catch { } }
        static void Check(bool ok, string what) { if (!ok) fails++; L((ok ? "  [PASS] " : "  [FAIL] ") + what); }
        static double Age => EditorApplication.timeSinceStartup - phaseStart;
        static void Next(int s, string why) { step = s; phaseStart = EditorApplication.timeSinceStartup; L(string.Format("t {0,6:F1} s  step {1}: {2}", Time.time, s, why)); }
        static void Beat(string b) { if (order.Count == 0 || order[order.Count - 1] != b) { order.Add(b); L(string.Format("t {0,6:F1} s  beat: {1}", Time.time, b)); } }
        static void Shot(string name)
        {
            if (!shots.Add(name)) return;
            lastShotFrame = Time.frameCount;
            ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, name + ".png"));
            L(string.Format("t {0,6:F1} s    shot {1}", Time.time, name));
        }

        static void Begin(bool quitWhenDone)
        {
            quit = quitWhenDone;
            lines.Clear(); shots.Clear(); order.Clear();
            step = -1; fails = errors = warnings = 0; lastCut = lastState = ""; worstFrame = 0f; worstWhere = "";
            fightEndClock = -1f; fightEndFrame = -1; stepsAlwaysThere = true; coalSeenInCut1 = false; guideAfterCut2Checked = false;
            L("level 1 play test " + DateTime.Now + " (builder " + WFT_Builder.Version + "), scene " + WFT_StoryScene.TeamScene);
            Directory.CreateDirectory(ShotDir);
            foreach (var f in Directory.GetFiles(ShotDir, "*.png")) File.Delete(f);
            EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene, OpenSceneMode.Single);
            SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", true);
            var gameView = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameView != null) { var w = EditorWindow.GetWindow(gameView, false, null, !quitWhenDone); w.position = new Rect(40, 40, 1600, 940); }
            SessionState.SetBool("WFT.L1Play.RunInBackgroundWas", PlayerSettings.runInBackground);
            PlayerSettings.runInBackground = true;
            Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            realStart = EditorApplication.timeSinceStartup;
            EditorApplication.isPlaying = true;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (stack.Contains("UnityEditor.Search") || stack.Contains("Internal_CallDelayFunctions")) return;
            if (type == LogType.Warning)
            {
                if (!msg.StartsWith("[WFT") && !msg.Contains("BossBattle") && !msg.Contains("cutscene")) return;
                warnings++;
                if (warnings <= 12) L("  console warning: " + msg.Split('\n')[0]);
                return;
            }
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errors++;
            if (errors <= 12) L("  console " + type + ": " + msg.Split('\n')[0] + (stack.Length > 0 ? " @ " + stack.Split('\n')[0] : ""));
        }

        // ---------------------------------------------------------------- scene objects
        static DigiPhantLocomotion Loco => UnityEngine.Object.FindAnyObjectByType<DigiPhantLocomotion>();
        static BossDirector Director => UnityEngine.Object.FindAnyObjectByType<BossDirector>();
        static BossActor Coal => Director != null ? Director.bosses.FirstOrDefault(b => b != null && b.bossId == "coal") : null;
        static KitchenFight Kitchen => UnityEngine.Object.FindAnyObjectByType<KitchenFight>();
        static object Get(object o, string name) { if (o == null) return null; var t = o.GetType(); var p = t.GetProperty(name, Any); if (p != null) return p.GetValue(o); return t.GetField(name, Any)?.GetValue(o); }
        static object Battle => typeof(DigiPhantLocomotion).Assembly.GetType("DigiPhant.BossBattle")?.GetProperty("Active", Any)?.GetValue(null);
        static GameObject Steps => GameObject.Find("L1_BoardingSteps");

        static float Height(GameObject g, out float width)
        {
            width = 0f;
            if (g == null) return 0f;
            var rs = g.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            if (rs.Length == 0) return 0f;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            width = Mathf.Min(b.size.x, b.size.z);
            return b.size.y;
        }

        static void Tick()
        {
            try { Run1(); }
            catch (Exception e) { L("ERROR " + e); fails++; Stop(); }
        }

        static void Run1()
        {
            if (step == 99) { if (!EditorApplication.isPlaying || Age > 8) Finish(); return; }
            if (!EditorApplication.isPlaying) { if (EditorApplication.timeSinceStartup - realStart > 60) { L("FAIL play mode did not start"); fails++; Finish(); } return; }
            if (EditorApplication.timeSinceStartup - realStart > 20 * 60) { L("FAIL real-time limit (20 min)"); fails++; Stop(); return; }
            KeepView();
            // one sample per game frame: the longest frames, the boarding steps
            if (Time.frameCount != lastFrame)
            {
                lastFrame = Time.frameCount;
                float dt = Time.unscaledDeltaTime;
                bool nearEnd = fightEndFrame > 0 ? Time.frameCount - fightEndFrame < 90 : Battle != null && (Get(Battle, "TestState") as string) == "outro";
                // a screenshot (written by this test) stalls the next frames: those are not the game's
                if (nearEnd && Time.frameCount > 30 && Time.frameCount - lastShotFrame > 3 && dt > worstFrame) { worstFrame = dt; worstFrameAt = Time.time; worstWhere = WhereNow(); }
                if (step >= 1 && (Steps == null || !Steps.activeInHierarchy)) { if (stepsAlwaysThere) L(string.Format("t {0,6:F1} s  the boarding steps are missing ({1})", Time.time, WhereNow())); stepsAlwaysThere = false; }
            }
            var cut = WFT_CutscenePlayer.Current;
            string cutName = cut != null && cut.Playing ? cut.data.name : "";
            if (cutName != lastCut)
            {
                if (cutName != "") Beat("cutscene " + cutName);
                lastCut = cutName;
            }
            var coal = Coal; var kitchen = Kitchen;
            switch (step)
            {
                case -1:
                    if (Time.time < 2f) return;
                    Check(kitchen != null && kitchen.hasLayout, "KitchenFight with the fight layout is in the team scene");
                    Check(Steps != null, "the boarding steps (L1_BoardingSteps) are in the team scene");
                    {
                        var begin = typeof(DigiPhantLocomotion).Assembly.GetType("DigiPhant.ElephantBoarding")?.GetMethod("BeginIn", Any);
                        begin?.Invoke(null, new object[] { UnityEngine.SceneManagement.SceneManager.GetActiveScene() });
                        Check(Loco != null && Get(Loco, "departure") != null, "the boarding started (ElephantBoarding)");
                    }
                    Shot("00_boarding_start");
                    Next(1, "cutscene 1");
                    break;
                case 1:   // cutscene 1
                    if (cutName == "Cut1_Stairs")
                    {
                        float c = cut.Clock, d = cut.data.duration;
                        if (coal != null && coal.bossForm != null && coal.bossForm.gameObject.activeInHierarchy) coalSeenInCut1 = true;
                        if (c > 1.0f) Shot("01_cut1_stairs");
                        if (c > 6.0f) Shot("02_cut1_foyer_talk");
                        if (c > 12.5f) Shot("03_cut1_to_kitchen");
                        if (c > d - 6.2f && !shots.Contains("04_cut1_kitchen_stove_burning")) { Shot("04_cut1_kitchen_stove_burning"); if (kitchen != null) Check(kitchen.stoveFire != null && kitchen.stoveFire.Current > 0.9f, "the stove burns when the party reaches the kitchen (" + (kitchen.stoveFire != null ? kitchen.stoveFire.Current.ToString("F2") : "-") + ")"); }
                        if (c > d - 0.8f) Shot("05_cut1_faces");
                    }
                    if (Battle != null)
                    {
                        Beat("coal fight");
                        Check(order.Contains("cutscene Cut1_Stairs"), "the fight starts after cutscene 1");
                        Check(!coalSeenInCut1, "the coal imp stays hidden during cutscene 1 (it jumps out after the talk)");
                        Check(Get(Battle, "World") is bool w && w, "the coal fight is played in the real kitchen with the game camera (no overlay)");
                        Next(2, "coal fight");
                    }
                    else if (Age > 90) { Check(false, "the coal fight started within 90 s"); Stop(); }
                    break;
                case 2:   // the fight, auto-played
                    {
                        var b = Battle;
                        if (b == null) { Next(3, "fight over"); return; }
                        TDFTestDriver.BattleAutoHit();
                        string st = TDFTestDriver.BattleState; float clock = TDFTestDriver.BattleClock;
                        if (st != lastState) { L(string.Format("t {0,6:F1} s    fight t {1:F1}: {2}", Time.time, clock, st)); lastState = st; }
                        if (clock > 0.25f) Shot("06_fight_coal_pops_out");
                        if (clock > 1.6f) Shot("07_fight_warning_card");
                        if (clock > 4.6f) Shot("08_fight_intro");
                        if ((st == "cue" || st == "together") && clock > 12f) Shot("09_fight_cues");
                        if (st == "fight" && clock > 18f) { Shot("10_fight_spray"); }
                        if (st == "transform") Shot("11_fight_little_friend_pops");
                        if (st == "outro") { Shot("12_fight_outro_friend"); fightEndClock = clock; }
                        if (clock > 3f && !shots.Contains("_facing"))
                        {
                            shots.Add("_facing");
                            var actors = Get(b, "actors") as GameObject[]; var feet = Get(b, "feet") as Vector3[];
                            if (actors != null && feet != null && actors[0] != null)
                            {
                                var mid = (feet[1] + feet[2] + feet[3]) / 3f - actors[0].transform.position; mid.y = 0;
                                var fw = actors[0].transform.forward; fw.y = 0;
                                float ang = Vector3.Angle(fw, mid);
                                Check(ang < 15f, "the coal imp faces the middle of the party (off by " + ang.ToString("F1") + " deg)");
                                for (int i = 1; i < 4; i++)
                                {
                                    var to = feet[0] - actors[i].transform.position; to.y = 0;
                                    L("    rider " + i + " at " + feet[i].ToString("F2") + ", height " + Height(actors[i], out _).ToString("F2") + " m");
                                }
                                L("    coal imp at " + feet[0].ToString("F2") + ", height " + Height(actors[0], out _).ToString("F2") + " m; camera " + Camera.main?.transform.position.ToString("F2"));
                            }
                        }
                        if (st == "outro" && !shots.Contains("_cute"))
                        {
                            shots.Add("_cute");
                            var cute = Get(b, "cute") as GameObject;
                            float h = Height(cute, out float wd);
                            Check(h > 0.95f, "the little friend in the fight is " + h.ToString("F2") + " m tall (was about 0.8)");
                            if (kitchen != null) L("    stove fire " + (kitchen.stoveFire != null ? kitchen.stoveFire.Current.ToString("F2") : "-") + ", smoke " + (kitchen.smoke != null ? kitchen.smoke.Current.ToString("F2") : "-"));
                        }
                        if (Age > 240) { Check(false, "the fight ended within 240 s"); Stop(); }
                    }
                    break;
                case 3:   // the hand-over: cutscene 2 must already be playing
                    if (fightEndFrame < 0) fightEndFrame = Time.frameCount;
                    Check(cutName == "Cut2_Station", "cutscene 2 starts right as the fight ends (" + (cutName == "" ? "nothing playing" : cutName) + ")");
                    Check(!TDFTestDriver.GuideActive, "no ride guide before boarding");
                    if (kitchen != null) Check(kitchen.stoveFire != null && kitchen.stoveFire.level < 0.01f, "the stove fire is put out by the win (level " + (kitchen.stoveFire != null ? kitchen.stoveFire.level.ToString("F2") : "-") + ")");
                    Next(4, "cutscene 2");
                    break;
                case 4:   // cutscene 2
                    if (cutName == "Cut2_Station")
                    {
                        float c = cut.Clock;
                        if (c > 0.7f) Shot("13_cut2_kitchen_fire_out");
                        if (c > 5.6f) Shot("14_cut2_door_and_stair");
                        if (c > 8.2f) Shot("15_cut2_down_the_stair");
                        if (c > 12.0f) Shot("16_cut2_up_the_ramp");
                        if (c > 15.0f) Shot("17_cut2_ramp_ember_hop");
                        if (c > 18.0f) Shot("18_cut2_landing");
                        if (c > 21.0f) Shot("19_cut2_all_aboard_steps_still_there");
                        if (c > 2f && !shots.Contains("_walker"))
                        {
                            shots.Add("_walker");
                            var w = cut.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("coal walking"));
                            float h = Height(w != null ? w.gameObject : null, out _);
                            Check(h > 1.0f, "Little Ember walks " + h.ToString("F2") + " m tall (was about 0.8)");
                        }
                    }
                    else
                    {
                        Beat("cutscene over");
                        Next(5, "after boarding");
                    }
                    break;
                case 5:   // the ride guide comes after boarding, then the victory card
                    if (!guideAfterCut2Checked && Age > 0.5)
                    {
                        guideAfterCut2Checked = true;
                        Check(TDFTestDriver.GuideActive, "the ride guide opens once everyone is aboard");
                        if (TDFTestDriver.GuideActive) Beat("ride guide");
                        Shot("20_ride_guide_after_boarding");
                    }
                    if (TDFTestDriver.GuideActive) { if (Age > 3) TDFTestDriver.Gesture(Time.frameCount % 120 < 50 ? 2 : 0); return; }
                    if (guideAfterCut2Checked && Age > 1.5) Shot("21_victory_card");
                    if (Age > 6)
                    {
                        var seat = coal != null && coal.cuteForm != null ? coal.cuteForm.parent : null;
                        Check(seat != null && seat.name.ToLowerInvariant().Contains("seat"), "Little Ember sits on " + (seat != null ? seat.name : "-"));
                        float h = Height(coal != null && coal.cuteForm != null ? coal.cuteForm.gameObject : null, out float wd);
                        L("    seated friend " + h.ToString("F2") + " m tall, " + wd.ToString("F2") + " m wide (seat limit 0.58)");
                        Shot("22_on_the_train");
                        Stop();
                    }
                    break;
            }
        }

        static string WhereNow()
        {
            var cut = WFT_CutscenePlayer.Current;
            return Battle != null ? "fight " + TDFTestDriver.BattleState + " t " + TDFTestDriver.BattleClock.ToString("F2") : cut != null && cut.Playing ? cut.data.name + " t " + cut.Clock.ToString("F2") : "game";
        }

        static void KeepView()
        {
            var f = typeof(DigiPhantController).GetField("panelOpen", Any);
            if (f != null && f.GetValue(null) is bool open && open) f.SetValue(null, false);
        }

        static void Stop()
        {
            if (step == 99) return;
            L("story beats: " + string.Join(" -> ", order));
            Check(order.SequenceEqual(new[] { "cutscene Cut1_Stairs", "coal fight", "cutscene Cut2_Station", "cutscene over", "ride guide" }), "the beats come in order: cutscene 1, fight, cutscene 2, ride guide");
            L(string.Format("longest frame around the fight's end: {0:F0} ms at t {1:F1} s ({2})", worstFrame * 1000f, worstFrameAt, worstWhere));
            Check(worstFrame < 0.25f, "no long freeze when the fight hands over to cutscene 2 (longest frame " + (worstFrame * 1000f).ToString("F0") + " ms)");
            Check(stepsAlwaysThere, "the boarding steps were there the whole time (before, during and after cutscene 2)");
            L("console errors: " + errors + ", WFT warnings: " + warnings);
            Check(errors == 0, "no console errors");
            L("RESULT: " + (fails == 0 ? "OK" : "FAILS " + fails));
            step = 99; phaseStart = EditorApplication.timeSinceStartup;
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            PlayerSettings.runInBackground = SessionState.GetBool("WFT.L1Play.RunInBackgroundWas", false);
            SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", false);
            step = -2;
            if (quit) EditorApplication.Exit(fails == 0 ? 0 : 1);
        }
    }
}
