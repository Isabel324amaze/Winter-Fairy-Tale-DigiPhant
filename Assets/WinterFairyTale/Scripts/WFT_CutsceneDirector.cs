// When the four Blender-baked transition cutscenes play, and how the team's game flow is held around them. Glue only:
// the teammates' files are not changed; their private state is read / set by reflection, like StoryFlowGlue does.
//   1 Cut1_Stairs   after the story card: ElephantBoarding is paused before it starts the coal fight. The stove is
//                   already burning; the coal imp (and its embers) stay hidden while the party comes down, walks into the
//                   kitchen and talks. The cutscene ends on event coalAppear: the coal fight starts right there, in the real
//                   kitchen (BossBattle's real-kitchen mode, KitchenFight's layout): the coal imp jumps out of the smoke
//   2 Cut2_Station  the frame the coal fight ends (BossBattle.WorldFightOver, under its fade to black): Phanny and
//                   Little Ember walk out of the front door, down the carpet stair and up the ramp (both part of the
//                   level build) and get in; then the ride guide (GestureGuide, Ride chapter), the team's victory card and
//                   the ride. The cutscene's file is read in the background during the fight.
//   3 Cut3_Mist     the train is held just short of the campfire giant's stop (BossDirector.holdAt) for the TRACK
//                   CLOSED scene; its final blackout hands the camera directly to the walking elephant
//   4 Cut4_Forest   StoryFlowGlue calls PlayForest instead of its fade: everyone walks through the mist to the pickup
//                   station; the train is moved there half way (event moveTrain), the riders are hidden meanwhile
//   L4 (castle, separate from the four above: its own methods, its own PlayedMask bits 16 / 32, not in the "4 of 4" count)
//     Cut5_Castle   StoryFlowGlue.PlayCastleMeet: at the puzzle room's open door everyone gets off once and meets the
//                   candle; the riders on the train are hidden from here to the ending, the cutscene's walkers stay
//                   standing in the room (holdAtEnd) while the jigsaw is played
//     Cut6_Hall     StoryFlowGlue.PlayCastleHall: after the jigsaw everyone walks into the birthday hall; events light1..4
//                   cue the legacy lighting sequence. The gift finale takes over before the first light cue.
// A missing Resources/Cutscenes/<name>.json skips that cutscene (the old behaviour stays).
using System;
using System.Collections.Generic;
using System.Reflection;
using DigiPhant;
using UnityEngine;

namespace WinterFairyTale
{
    [DefaultExecutionOrder(340)]                 // before ElephantBoarding (350) in LateUpdate
    public class WFT_CutsceneDirector : MonoBehaviour
    {
        public bool cutscenesOn = true;
        [Tooltip("The train waits this far short of the giant's stop for the TRACK CLOSED cutscene (m)")] public float mistHold = 0.24f;
        public string LastEvent { get; private set; } = "";
        public int PlayedMask { get; private set; }
        public WFT_CutscenePlayer Playing => playing;
        public bool Busy => leading || (playing != null && playing.Playing);
        public bool CanPlayForestBoarding => isActiveAndEnabled && cutscenesOn && (PlayedMask & 8) == 0 && Has("Cut4_Forest");
        bool leading;   // a lead-in fade to black is running (WFT_CutsceneLeadIn): the cutscene starts when it is black

        /// <summary>Fade the game picture to black, then start a cutscene (Cut3 / Cut4 come from a bright picture).</summary>
        void LeadIn(Action start) { leading = true; WFT_CutsceneLeadIn.Run(WFT_CutsceneLeadIn.DefaultSeconds, () => { leading = false; start(); }); }

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        DigiPhantLocomotion loco;
        BossDirector director;
        BossActor coal, giant;
        WFT_CutscenePlayer playing;
        readonly List<(Renderer r, bool on)> hiddenRiders = new List<(Renderer, bool)>();
        Action forestMove, forestDone;

        void Start() { Init(); }
        void OnEnable() { BossBattle.WorldFightOver -= OnWorldFightOver; BossBattle.WorldFightOver += OnWorldFightOver; }
        void OnDisable() { BossBattle.WorldFightOver -= OnWorldFightOver; }

        KitchenFight kitchen;
        bool preloaded;

        float mistStandstillSeconds;

        public void Init()
        {
            if (!preloaded) { preloaded = true; WFT_CutscenePlayer.Preload("Cut1_Stairs"); }
            if (kitchen == null) kitchen = FindAnyObjectByType<KitchenFight>();
            if (loco == null) loco = FindAnyObjectByType<DigiPhantLocomotion>();
            if (director == null) director = FindAnyObjectByType<BossDirector>();
            if (director != null)
                foreach (var b in director.bosses)
                {
                    if (b == null) continue;
                    if (b.bossId == "coal") coal = b;
                    if (b.bossId == "giant") giant = b;
                }
        }

        static bool Has(string name) => Resources.Load<TextAsset>("Cutscenes/" + name) != null;
        static object Get(object o, string f) => o?.GetType().GetField(f, Any)?.GetValue(o);
        static void Set(object o, string f, object v) => o?.GetType().GetField(f, Any)?.SetValue(o, v);
        static void Call(object o, string m) => o?.GetType().GetMethod(m, Any)?.Invoke(o, null);
        void Note(string s) { LastEvent = s; Debug.Log("[WFT cutscenes] " + s); }

        void LateUpdate() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            if (!cutscenesOn) return;
            Init();
            TickMazeRiders();
            if (loco == null || Busy) return;
            var eb = loco.departure as ElephantBoarding;
            // 1 · after the story card, before the coal fight
            if ((PlayedMask & 1) == 0 && eb != null && eb.enabled && coal != null && !coal.IsDefeated && !GestureGuide.Active && !BossBattle.Active && Has("Cut1_Stairs"))
            {
                PlayedMask |= 1;
                eb.enabled = false;
                var standing = Get(eb, "standing") as Transform;
                bool realKitchen = kitchen != null && kitchen.hasLayout;
                // ElephantOpening holds black until this cutscene takes over the camera.
                {
                if (standing) standing.gameObject.SetActive(false);
                // the stove burns from the start; the coal imp jumps out only when the party has talked
                if (realKitchen) { kitchen.HideCoal(); kitchen.StartCoalReveal(); if (coal.bossForm) coal.bossForm.gameObject.SetActive(false); }
                playing = WFT_CutscenePlayer.Play("Cut1_Stairs", e =>
                {
                    if (e == "coalAppear") Note("cut 1: the coal imp jumps out");
                }, () =>
                {
                    // the real-kitchen fight stands its own elephant where Phanny stopped; the old fight needs this one
                    if (standing && !realKitchen) standing.gameObject.SetActive(true);
                    if (coal.bossForm) coal.bossForm.gameObject.SetActive(true);
                    if (realKitchen) kitchen.CoalAppears();
                    WFT_CutscenePlayer.Preload("Cut2_Station");   // read in the background during the fight
                    Set(eb, "elapsed", 1.55f);                 // ElephantBoarding begins the coal fight in this frame's LateUpdate
                    eb.enabled = true;
                    Note("cut 1 done: the coal fight starts");
                });
                Note("cut 1 (stairs) plays");
                }
                return;
            }
            // 2 · right after the coal fight (if the fight's own hand-over did not start it already): to the train
            if ((PlayedMask & 2) == 0 && eb != null && eb.enabled && !eb.Complete && coal != null && coal.IsDefeated && !GestureGuide.Active && !BossBattle.Active
                && Get(eb, "passengerSeated") is bool seated && !seated && Has("Cut2_Station"))
            {
                PlayCut2(eb);
                return;
            }
            // 3 · the TRACK CLOSED stop in the misty forest
            if ((PlayedMask & 4) == 0 && giant != null && !giant.IsDefeated && director != null && Has("Cut3_Mist") && !loco.Boarding)
            {
                float s = loco.RailDistance, hold = giant.StopS - mistHold;
                if (s > hold - 45f && s < giant.StopS - 0.05f)
                {
                    director.holdAt = hold;
                    bool parked = s >= hold - 0.06f && Mathf.Abs(loco.CurrentSpeed) < 0.05f;
                    mistStandstillSeconds = parked ? mistStandstillSeconds + dt : 0f;
                    if (mistStandstillSeconds >= 1.35f)
                    {
                        PlayedMask |= 4;
                        loco.StopMotion();
                        LeadIn(() =>
                        {
                            playing = WFT_CutscenePlayer.Play("Cut3_Mist", null, () =>
                            {
                                director.holdAt = float.PositiveInfinity;
                                if (loco.Shop && loco.Shop.StartShowcaseAtStop(giant))
                                {
                                    WFT_CutsceneLeadIn.RevealForest();
                                    Note("cut 3 done: walking into the forest");
                                }
                            });
                            Note("cut 3 (mist) plays at s " + s.ToString("F2"));
                        });
                    }
                }
            }
        }

        void OnWorldFightOver(BossActor boss)
        {
            if (!cutscenesOn || boss == null || boss.bossId != "coal" || (PlayedMask & 2) != 0 || Busy || !Has("Cut2_Station")) return;
            Init();
            var eb = loco != null ? loco.departure as ElephantBoarding : null;
            if (eb == null || eb.Complete) return;
            PlayCut2(eb);
        }

        void PlayCut2(ElephantBoarding eb)
        {
            PlayedMask |= 2;
            Set(eb, "rideGuideShown", true);               // the ride guide comes after boarding (below), not before
            eb.enabled = false;
            var standing = Get(eb, "standing") as Transform;
            if (standing) standing.gameObject.SetActive(false);
            var walk = Get(eb, "passengerWalk") as CoalBoardingWalk;
            walk?.Remove();
            if (coal.cuteForm) coal.cuteForm.gameObject.SetActive(false);
            HideRiders(true, giraffesOnly: true);
            playing = WFT_CutscenePlayer.Play("Cut2_Station", e =>
            {
                if (e.StartsWith("seat:")) ShowRider(e.Substring(5));
                if (e == "coalSeated") SeatCoal();
                if (e == "phannySeated")
                {
                    if (Get(eb, "hidden") is List<Renderer> hidden) foreach (var r in hidden) if (r) r.enabled = true;
                }
            }, () =>
            {
                HideRiders(false);
                if (coal.cuteForm && !coal.cuteForm.gameObject.activeSelf) SeatCoal();
                Call(eb, "Restore");                       // riders back on, its standing elephant removed, camera settings back
                Set(eb, "passengerSeated", true);          // ElephantBoarding goes on with its victory card, then Complete
                Set(eb, "victoryAge", 0f);
                Set(eb, "fade", 0f);
                eb.enabled = true;
                loco.UpdateRailCamera();
                GestureGuide.Open(eb, GestureGuide.Chapter.Ride);   // everyone is aboard: now how to drive (eb waits for it)
                Note("cut 2 done: everyone aboard, ride guide, then the victory card");
            });
            Note("cut 2 (station) plays");
        }

        bool mazeHidden;

        /// <summary>L2 v3: Isabel's campfire maze is played in the world now (its walking elephant in the misty forest), so
        /// the seated riders on the train at the mist stop are hidden meanwhile; they stay hidden until Cut4_Forest has
        /// boarded everyone at the forest pickup (or, without that cutscene, until the maze is over).</summary>
        void TickMazeRiders()
        {
            if (loco == null || giant == null) return;
            bool maze = BossBattle.Active && !giant.IsDefeated && Mathf.Abs(loco.RailDistance - giant.StopS) < 25f;
            if (maze && !mazeHidden) { HideRiders(true); mazeHidden = true; Note("the campfire maze plays in the misty forest: the seated riders are hidden"); }
            if (!maze && mazeHidden && !Busy && (!giant.IsDefeated || !Has("Cut4_Forest") || (PlayedMask & 8) != 0))
            {
                mazeHidden = false;
                HideRiders(false);
            }
        }

        void SeatCoal()
        {
            if (coal == null || director == null || director.seats.Count == 0) return;
            CoalBoardingWalk.SeatPassenger(coal, director.seats[0]);
        }

        /// <summary>4 · StoryFlowGlue: play the walk through the mist (true) or not (false: use the old fade).</summary>
        public bool PlayForest(Action moveTrain, Action done, bool fromMaze = false)
        {
            if (Busy || !CanPlayForestBoarding) return false;
            PlayedMask |= 8;
            forestMove = moveTrain; forestDone = done;
            void StartBoarding()
            {
                if (hiddenRiders.Count > 0) HideRiders(false);   // hidden for the maze: hide again with the friends seated since
                HideRiders(true);
                forestMove?.Invoke();
                playing = WFT_CutscenePlayer.Play("Cut4_Forest", e =>
                {
                    if (e == "showRiders") HideRiders(false);
                    if (e.StartsWith("seat:")) ShowRider(e.Substring(5));   // L2 v3: a walker has hopped into its seat
                }, () =>
                {
                    HideRiders(false);
                    forestDone?.Invoke();
                    Note("cut 4 done: the train leaves the forest pickup");
                }, startAt:fromMaze ? WFT_CutscenePlayer.ForestBoardingStart : 0f);
                Note("cut 4 (forest walk) plays");
            }
            if (fromMaze) StartBoarding();
            else LeadIn(StartBoarding);
            return true;
        }

        readonly List<string> hiddenKeys = new List<string>();

        // ---------------------------------------------------------------- L4 castle
        WFT_CutscenePlayer castleHeld;
        readonly List<(Renderer r, bool on)> castleHidden = new List<(Renderer, bool)>();
        BossActor candleBoss;
        public int CastlePlayed { get; private set; }     // bit 1 = Cut5_Castle, bit 2 = Cut6_Hall
        public WFT_CutscenePlayer CastleHeld => castleHeld;

        bool followBeforeCastle;
        internal void HideMeetingCast()
        {
            if (castleHeld && castleHeld.gameObject.activeSelf && castleHeld.Holding && castleHeld.data.name == "Cut5_Castle")
                castleHeld.gameObject.SetActive(false);
        }

        BossActor Candle()
        {
            if (candleBoss == null && director != null) foreach (var b in director.bosses) if (b != null && b.bossId == "candle") candleBoss = b;
            return candleBoss;
        }

        /// <summary>L4 · everyone gets off at the puzzle room and meets the candle (false: no cutscene, nothing done).</summary>
        public bool PlayCastleMeet(Action done)
        {
            if (!cutscenesOn || Busy || (PlayedMask & 16) != 0 || !Has("Cut5_Castle")) return false;
            followBeforeCastle = loco && loco.followElephant;
            PlayedMask |= 16; CastlePlayed |= 1;
            var p = WFT_CutscenePlayer.Play("Cut5_Castle", e => { if (e == "hideRiders") HideRidersForCastle(); }, () =>
            {
                HideRidersForCastle();
                Note("cut 5 done: everyone is in the puzzle room, the jigsaw starts");
                done?.Invoke();
            }, true);
            if (p == null) return false;
            playing = p; castleHeld = p;
            Note("cut 5 (castle: get off, meet the candle) plays");
            return true;
        }

        /// <summary>L4 · everyone walks from the puzzle room into the hall; events light1..4 (false: no cutscene).</summary>
        public bool PlayCastleHall(Action<string> onEvent, Action done, bool entryOnly = false)
        {
            if (!cutscenesOn || Busy || (PlayedMask & 32) != 0 || !Has("Cut6_Hall")) return false;
            PlayedMask |= 32; CastlePlayed |= 2;
            HideRidersForCastle();
            var c = Candle();
            if (c != null && c.cuteForm != null) c.cuteForm.gameObject.SetActive(false);   // its walking self is in the cutscene
            var p = WFT_CutscenePlayer.Play("Cut6_Hall", onEvent, () => { Note("cut 6 done: everyone arrived at the cake"); done?.Invoke(); }, true);
            if (p == null) return false;
            if (entryOnly) p.StopBeforeEvent("light1");
            if (castleHeld != null) castleHeld.Release();      // the room walkers hand over to the hall walkers
            playing = p; castleHeld = p;
            Note("cut 6 (castle: into the birthday hall, the four candles) plays");
            return true;
        }

        /// <summary>L4 · the team's ending has its own walkers: the held cutscene characters go (the riders stay hidden: the
        /// ending hides them itself), or after a ride reset everything comes back.</summary>
        public void ReleaseCastle()
        {
            if (castleHeld != null) { castleHeld.Release(); castleHeld = null; }
            var c = Candle();
            if (c != null && !c.IsDefeated) { if (loco) loco.followElephant = followBeforeCastle; foreach (var (r, on) in castleHidden) if (r) r.enabled = on; castleHidden.Clear(); PlayedMask &= ~(16 | 32); CastlePlayed = 0; return; }
            // the ending starts: the friends' forms are the ending's to show or hide (its baked lap sets them inactive and
            // walks its own companions; its procedural version walks these very forms), so their renderers come back on
            if (director != null)
                foreach (var b in director.bosses)
                {
                    if (b == null || b.cuteForm == null) continue;
                    castleHidden.RemoveAll(h =>
                    {
                        if (h.r == null || !h.r.transform.IsChildOf(b.cuteForm)) return false;
                        h.r.enabled = h.on; return true;
                    });
                }
        }

        /// <summary>Everyone has got off at the castle: the seated riders and friends on the train stay hidden.</summary>
        void HideRidersForCastle()
        {
            if (castleHidden.Count > 0 || loco == null) return;
            var roots = new List<Transform>();
            var rider = loco.travelRoot != null ? loco.travelRoot.Find("Circus Elephant") : null;
            if (rider) roots.Add(rider);
            foreach (var g in FindObjectsByType<GiraffeSeatedIdle>(FindObjectsSortMode.None)) roots.Add(g.transform);
            if (director != null)
                foreach (var b in director.bosses)
                    if (b != null && b.IsDefeated && b.cuteForm != null && b.cuteForm.parent != b.transform) roots.Add(b.cuteForm);
            foreach (var t in roots)
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { castleHidden.Add((r, r.enabled)); r.enabled = false; }
        }

        /// <summary>The seated riders (elephant, giraffes, friends) while their walking selves are in a cutscene.</summary>
        void HideRiders(bool hide, bool giraffesOnly = false)
        {
            if (!hide)
            {
                foreach (var (r, on) in hiddenRiders) if (r) r.enabled = on;
                hiddenRiders.Clear(); hiddenKeys.Clear();
                return;
            }
            if (hiddenRiders.Count > 0) return;
            var roots = new List<(Transform t, string key)>();
            var rider = loco.travelRoot != null ? loco.travelRoot.Find("Circus Elephant") : null;
            if (!giraffesOnly && rider) roots.Add((rider, "elephant"));
            // giraffes by name order (the cutscene reference export lists them the same way): giraffe0, giraffe1
            var gs = new List<GiraffeSeatedIdle>(FindObjectsByType<GiraffeSeatedIdle>(FindObjectsSortMode.None));
            gs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < gs.Count; i++) roots.Add((gs[i].transform, "giraffe" + i));
            if (!giraffesOnly && director != null)
                foreach (var b in director.bosses)
                    if (b != null && b.IsDefeated && b.cuteForm != null && b.cuteForm.parent != b.transform) roots.Add((b.cuteForm, b.bossId));
            foreach (var (t, key) in roots)
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { hiddenRiders.Add((r, r.enabled)); hiddenKeys.Add(key); r.enabled = false; }
        }

        /// <summary>L2 v3: one seated rider back (elephant, giraffe0 / giraffe1, or a friend's boss id) when its walking self
        /// lands in the seat.</summary>
        void ShowRider(string key)
        {
            for (int i = 0; i < hiddenRiders.Count; i++)
                if (hiddenKeys[i] == key && hiddenRiders[i].r) hiddenRiders[i].r.enabled = hiddenRiders[i].on;
        }
    }
}
