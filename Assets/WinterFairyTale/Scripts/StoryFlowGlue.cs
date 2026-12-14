// Winter Fairy Tale - story v2 glue between the generated Snow Ridge scene and the team's ride (DigiPhant locomotion,
// Isabel's showcase encounters, the RoyalRider ending). It does the two world events the team's runtime does not do:
//   1 forest  the track is closed at the mist stop: once the giant (campfire) is a friend and settled after the campfire
//             game, the screen fades out, the train is moved across the hidden walk span to the forest pickup station
//             and the screen fades back in (the boarding performance there is the game's). Skipped when our own
//             DigiPhantTrackBridge drives the ride (it has SkipWalk).
//   2 castle  (L4, 2026-12-07) the train comes through the castle's east gate to the puzzle room's door. The door opens
//             by itself when the front of the train is doorLead m from the stop (by track distance, like everything on
//             the ride); the train is held meetHold m short of the candle's stop until the door is 80 % open and the
//             meeting cutscene (Cut5_Castle: everyone gets off, the candle asks for its jigsaw first) is over. The jigsaw starts directly
//             in the real room through the same camera while the train stays at the platform. Solved
//             (StoryEvents "puzzleSolved"): the hall doors open, the hall lights come up (PartyHallMood); once the candle
//             is a friend, everyone walks into the hall. In the gift finale the parade visits the dispenser,
//             the giraffes present the gifts, and the four candles light before the celebration resumes.
// A ride reset (a boss is no longer beaten) closes the doors, puts the candles out and darkens the hall again.
// Nothing of the team's is modified: the train is moved like DigiPhantTrackBridge.SkipWalk does (the locomotion's
// rail distance + PlaceOnRail by reflection). Update only calls Tick(Time.deltaTime).
using System.Reflection;
using System.Collections.Generic;
using DigiPhant;
using UnityEngine;

namespace WinterFairyTale
{
    [DefaultExecutionOrder(-40)]
    public class StoryFlowGlue : MonoBehaviour
    {
        [Header("Wiring (found at start when empty)")]
        public DigiPhantLocomotion locomotion;
        public BossDirector director;
        [Tooltip("The foyer's double door to the birthday hall")] public StoryDoors doors;
        [Tooltip("The birthday hall's dark / party look")] public PartyHallMood partyMood;

        [Header("Forest (mist stop -> pickup)")]
        public bool forestSkip = true;
        [Tooltip("Seconds of the fade to black (and back)")] public float fadeSeconds = 0.6f;
        [Tooltip("Seconds the train waits at the mist stop after the campfire is aboard")] public float forestDelay = 0.4f;
        [Tooltip("Rear of the train this far inside the pickup station (m)")] public float pickupMargin = 0.3f;
        [Tooltip("From the locomotion's rail distance back to the rear of the train (m)")] public float trainBehind = 4.45f;

        [Header("Castle (puzzle room door, hall doors, hall lights, cake candles)")]
        [Tooltip("The puzzle room's door (opens by itself as the train comes close)")] public StoryDoors roomDoor;
        [Tooltip("The hall's front doorway (towards the main gate): opens with the hall doors")] public StoryDoors frontDoor;
        [Tooltip("The cake's four candles in light order")] public CakeCandles candles;
        [Tooltip("The room door opens when the front of the train is this far from the candle's stop (m)")] public float doorLead = 9f;
        [Tooltip("The train waits this far short of the candle's stop while the door opens and the meeting plays (m)")] public float meetHold = 0.8f;
        [Tooltip("Seconds the room door takes to open")] public float roomDoorSeconds = 1.4f;
        [Tooltip("Seconds after the jigsaw is solved before the hall doors open")] public float doorDelay = 0.6f;
        public float doorSeconds = 2.5f;
        [Tooltip("Seconds of the lights coming up (starts when the door is half open)")] public float revealSeconds = 3f;
        [Tooltip("The team's birthday ending (found at start when empty)")] public RoyalRiderModeling.EndingSequence ending;
        [Tooltip("Seconds after the last candle is lit before the ending plays")] public float endingDelay = 1.2f;
        [Tooltip("Without the hall cutscene: seconds between two candles")] public float candleStep = 0.9f;


        public string LastEvent { get; private set; } = "";
        /// <summary>The locomotion's rail distance (for editor tests; the locomotion's own property is internal).</summary>
        public float TrainS => locomotion != null ? locomotion.RailDistance : -1f;
        public int ForestMoves { get; private set; }
        /// <summary>The team ending's own auto start is switched off (it is started by the castle steps).</summary>
        public bool EndingHeld => endingHeld;
        public bool EndingStarted => endingStarted;

        BossActor giant, candle;
        float hiddenStart = -1f, hiddenEnd, pickupStart, pickupEnd;
        enum Fade { None, Out, In }
        Fade fade;
        float fadeT, forestWait, savedCruise, savedLift;
        bool forestDone, revealed, frozen, inited, endingHeld, endingStarted;
        // castle: the steps of level 4 in order
        public enum CastleStep { Approach, Meeting, Puzzle, Solved, Friend, HallWalk, Candles, Ending }
        public CastleStep Castle { get; private set; } = CastleStep.Approach;
        float castleT, candleT;
        bool roomDoorOpened, meetPlayed, hallDoorOpened;
        static FieldInfo railDistanceField;
        Texture2D black;

        void Start() { Init(); }

        public void Init()
        {
            if (inited) return;
            inited = true;
            if (locomotion == null) locomotion = FindAnyObjectByType<DigiPhantLocomotion>();
            if (director == null) director = FindAnyObjectByType<BossDirector>();
            if (doors == null || roomDoor == null)
                foreach (var d in FindObjectsByType<StoryDoors>(FindObjectsSortMode.None))
                {
                    if (doors == null && d.name == "L4_HallDoors") doors = d;
                    if (roomDoor == null && d.name == "L4_RoomDoor") roomDoor = d;
                    if (frontDoor == null && d.name == "L4_FrontDoors") frontDoor = d;
                }
            if (candles == null) candles = FindAnyObjectByType<CakeCandles>();
            if (partyMood == null) partyMood = FindAnyObjectByType<PartyHallMood>();
            if (doors != null) doors.Init();
            if (roomDoor != null) roomDoor.Init();
            if (frontDoor != null) frontDoor.Init();
            if (candles != null) candles.Init();
            StoryEvents.OnEvent -= OnStoryEvent; StoryEvents.OnEvent += OnStoryEvent;
            if (director != null)
                foreach (var b in director.bosses)
                {
                    if (b == null) continue;
                    string id = (b.bossId ?? b.name).ToLowerInvariant();
                    if (id.Contains("giant")) giant = b;
                    if (id.Contains("candle")) candle = b;
                }
            // the ending waits for the candle fight and the door (it would start 1 s after the train stops at the end)
            if (ending == null) ending = FindAnyObjectByType<RoyalRiderModeling.EndingSequence>();
            if (ending != null && candle != null) { ending.autoStart = false; endingHeld = true; }
            // our own bridge already moves the train across walk spans in the generated scene
            var bridge = FindAnyObjectByType<DigiPhantTrackBridge>();
            if (bridge != null && bridge.isActiveAndEnabled) forestSkip = false;
            FindSpans();
            // the Blender-baked transition cutscenes (stairs / station / mist / forest walk)
            cutscenes = FindAnyObjectByType<WFT_CutsceneDirector>();
            if (cutscenes == null && Application.isPlaying) cutscenes = gameObject.AddComponent<WFT_CutsceneDirector>();
        }

        WFT_CutsceneDirector cutscenes;
        bool forestCut;

        /// <summary>The forest cutscene is playing (the train is held at the mist stop meanwhile).</summary>
        public bool ForestCutscene => forestCut;
        public bool WillPlayForestBoarding => isActiveAndEnabled && forestSkip && hiddenStart >= 0f &&
            cutscenes && cutscenes.CanPlayForestBoarding;

        void FindSpans()
        {
            var track = locomotion != null ? locomotion.railTrack : null;
            if (track == null) return;
            var secs = track.sections;
            for (int i = 0; i < secs.Count; i++)
            {
                if (secs[i].kind != "hidden") continue;
                hiddenStart = secs[i].start; hiddenEnd = secs[i].end;
                float best = float.MaxValue;
                for (int k = 0; k < secs.Count; k++)
                    if (secs[k].kind == "station" && secs[k].start >= hiddenEnd - 0.01f && secs[k].start < best) { best = secs[k].start; pickupStart = secs[k].start; pickupEnd = secs[k].end; }
                break;
            }
        }

        void Update() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            Init();
            TickForest(dt);
            TickCastle(dt);
        }

        // ---------------------------------------------------------------- forest
        void TickForest(float dt)
        {
            if (fade != Fade.None)
            {
                fadeT += dt / Mathf.Max(0.05f, fadeSeconds);
                if (fade == Fade.Out && fadeT >= 1f) { MoveToPickup(); fade = Fade.In; fadeT = 0f; }
                else if (fade == Fade.In && fadeT >= 1f) { fade = Fade.None; RestoreTrainLayer(); Freeze(false); }
                return;
            }
            if (forestCut) return;
            if (!forestSkip || locomotion == null || giant == null || hiddenStart < 0f) return;
            if (!giant.IsDefeated) { forestDone = false; forestWait = 0f; return; }   // ride reset
            if (forestDone || !giant.IsSettled) return;
            float s = locomotion.RailDistance;
            if (s < giant.stationStart - 15f || s > hiddenEnd) return;
            // hold the train at the stop (it must not roll onto the hidden span), then fade
            Freeze(true);
            forestWait += dt;
            if (forestWait < forestDelay && s < hiddenStart - 0.5f) return;
            // the walk through the mist as a cutscene (the train moves to the pickup half way), else the old fade
            if (cutscenes != null && cutscenes.PlayForest(() => MoveToPickup(), () => { forestCut = false; RestoreTrainLayer(); Freeze(false); })) { forestCut = true; forestDone = true; return; }
            fade = Fade.Out; fadeT = 0f;
        }

        void Freeze(bool on)
        {
            if (locomotion == null || on == frozen) return;
            frozen = on;
            if (on) { savedCruise = locomotion.railCruiseSpeed; savedLift = locomotion.railLiftSpeed; locomotion.railCruiseSpeed = 0f; locomotion.railLiftSpeed = 0f; locomotion.StopMotion(); }
            else { locomotion.railCruiseSpeed = savedCruise; locomotion.railLiftSpeed = savedLift; }
        }

        readonly List<GameObject> parkedTrainMeshes = new();

        internal void ParkTrainForForestWalk()
        {
            if (!WillPlayForestBoarding) return;
            locomotion.ParkForestCoaches(ForestPickupDistance);
            // The world camera renders parked coaches with the platform's depth, even when
            // the separate foreground camera used for diamond collection is disabled.
            int foreground = LayerMask.NameToLayer("RideForeground");
            var train = locomotion.travelRoot.Find("Winter Circus Train");
            if (!train || foreground < 0) return;
            foreach (var mesh in train.GetComponentsInChildren<Renderer>(true))
            {
                if (mesh.gameObject.layer != foreground) continue;
                parkedTrainMeshes.Add(mesh.gameObject);
                mesh.gameObject.layer = 0;
            }
        }

        internal void BoardFromForestExit()
        {
            if (!WillPlayForestBoarding || forestDone) return;
            Freeze(true);
            if (cutscenes.PlayForest(() => MoveToPickup(), () => {
                forestCut=false;
                if (locomotion.Shop) locomotion.Shop.FinishForestPickup();
                RestoreTrainLayer();
                Freeze(false);
            }, fromMaze:true)) forestCut=forestDone=true;
        }

        void RestoreTrainLayer()
        {
            int foreground = LayerMask.NameToLayer("RideForeground");
            foreach (var part in parkedTrainMeshes)
                if (part && foreground >= 0) part.layer = foreground;
            parkedTrainMeshes.Clear();
        }

        float ForestPickupDistance => Mathf.Min(pickupEnd - .6f, pickupStart + trainBehind + pickupMargin);

        public bool MoveToPickup()
        {
            if (locomotion == null || hiddenStart < 0f) return false;
            if (railDistanceField == null)
            {
                var t = typeof(DigiPhantLocomotion);
                railDistanceField = t.GetField("railDistance", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            if (railDistanceField == null) { LastEvent = "forest: the locomotion changed, the train cannot be moved"; Debug.LogWarning("[StoryFlowGlue] " + LastEvent); forestDone = true; return false; }
            float target = ForestPickupDistance;
            locomotion.StopMotion();
            railDistanceField.SetValue(locomotion, target);
            locomotion.ParkForestCoaches(null);
            locomotion.UpdateRailCamera();
            if (director != null) director.ReportTrainS(target, 0f);
            forestDone = true; ForestMoves++;
            LastEvent = "forest: everyone walked through the mist - the train waits at the forest pickup (s " + target.ToString("F1") + ")";
            return true;
        }

        // ---------------------------------------------------------------- castle
        void OnDestroy() { RestoreTrainLayer(); StoryEvents.OnEvent -= OnStoryEvent; }

        void OnStoryEvent(string e)
        {
            if (e == "puzzleSolved" && Castle <= CastleStep.Puzzle) { Castle = CastleStep.Solved; castleT = 0f; LastEvent = "castle: the jigsaw is done"; }
        }

        void TickCastle(float dt)
        {
            if (candle == null) return;
            castleT += dt;
            if (!candle.IsDefeated && Castle > CastleStep.Solved) ResetCastle();   // ride reset
            float s = locomotion != null ? locomotion.RailDistance : -1f;
            float stop = candle.StopS;
            switch (Castle)
            {
                case CastleStep.Approach:
                case CastleStep.Meeting:
                    if (candle.IsDefeated) { Castle = CastleStep.Solved; castleT = 0f; break; }
                    if (locomotion == null || director == null) break;
                    if (s < stop - 60f || s > stop + 3f) break;
                    // the door opens by itself as the train comes close
                    if (!roomDoorOpened && s >= stop - doorLead && roomDoor != null)
                    {
                        roomDoorOpened = true; roomDoor.Open(roomDoorSeconds);
                        LastEvent = "castle: the puzzle room door opens by itself as the train comes close (s " + s.ToString("F1") + ")";
                    }
                    bool doorReady = roomDoor == null || roomDoor.Amount >= 0.8f;
                    if (!meetPlayed) director.holdAt = stop - meetHold;
                    // the meeting: once the train stands at the hold point with the door open
                    if (Castle == CastleStep.Approach && !meetPlayed && doorReady && s >= stop - meetHold - 0.08f && Mathf.Abs(locomotion.CurrentSpeed) < 0.05f && !BossBattle.Active)
                    {
                        Castle = CastleStep.Meeting; castleT = 0f;
                        locomotion.StopMotion();
                        if (locomotion.Rhythm) locomotion.Rhythm.StopRound();
                        bool played = cutscenes != null && cutscenes.PlayCastleMeet(BeginCastlePuzzle);
                        if (!played) BeginCastlePuzzle();
                        else LastEvent = "castle: everyone gets off and meets the candle (Cut5_Castle)";
                    }
                    break;
                case CastleStep.Puzzle:
                    if (BossBattle.Active) cutscenes?.HideMeetingCast();
                    if (candle.IsDefeated) { Castle = CastleStep.Solved; castleT = 0f; }
                    break;
                case CastleStep.Solved:
                    // the hall doors open (the candle keeps its promise), the lights come up behind them
                    if (!hallDoorOpened && castleT >= doorDelay && doors != null)
                    {
                        hallDoorOpened = true; doors.Open(doorSeconds);
                        if (frontDoor != null) frontDoor.Open(doorSeconds);
                        LastEvent = "castle: the candle opens the doors to the birthday hall";
                        // the team's ending narrows the cake for its parade when it starts; do it now, while the hall is
                        // still dark, so the cake does not jump later (the candle flames follow)
                        RoyalRiderModeling.CakeParadeAisle.Prepare();
                        if (candles != null) candles.Squeeze(new Vector3(0f, 29.87f, 183.4f), 0.8f);
                    }
                    if (doors == null) hallDoorOpened = true;
                    if (!revealed && (doors == null || doors.Amount >= 0.45f))
                    {
                        revealed = true;
                        if (partyMood != null) partyMood.SetMood(1f, revealSeconds);
                        LastEvent = "castle: the lights come up in the birthday hall";
                    }
                    if (candle.IsDefeated && candle.IsSettled && revealed) { Castle = CastleStep.Friend; castleT = 0f; }
                    break;
                case CastleStep.Friend:
                    // Wicky accompanies the party through the doors on foot.
                    if (BossBattle.Active) break;
                    {
                        // The gift finale takes over at the cake, before the first lighting cue.
                        bool played = cutscenes != null && cutscenes.PlayCastleHall(e =>
                        {
                            if (!GiftFinale && e.StartsWith("light") && candles != null) { string f = candles.LightNext(); if (f != null) LastEvent = "castle: the " + f + " candle is lit (" + candles.LitCount + " / 4)"; }
                        }, () => { Castle = CastleStep.Candles; castleT = 0f; candleT = 0f; }, GiftFinale);
                        Castle = played ? CastleStep.HallWalk : CastleStep.Candles;
                        castleT = 0f; candleT = 0f;
                        LastEvent = played ? "castle: everyone walks into the birthday hall (Cut6_Hall)" : "castle: (no hall cutscene) the candles";
                    }
                    break;
                case CastleStep.HallWalk:
                    break;
                case CastleStep.Candles:
                    if (!GiftFinale && candles != null && !candles.AllLit)
                    {
                        candleT += dt;
                        if (candleT >= candleStep) { candleT = 0f; string f = candles.LightNext(); LastEvent = "castle: the " + f + " candle is lit (" + candles.LitCount + " / 4)"; }
                        break;
                    }
                    if (GiftFinale || castleT >= endingDelay || candles == null)
                    {
                        Castle = CastleStep.Ending; castleT = 0f;
                        if (cutscenes != null) cutscenes.ReleaseCastle();
                        if (ending != null && !ending.IsRunning)
                        {
                            ending.PlayFromDance(GiftFinale ? candles : null, candleStep);
                            endingStarted = true;
                            LastEvent = "castle: everyone celebrates the elephant's birthday (the team's ending, from the dance)";
                        }
                    }
                    break;
                case CastleStep.Ending:
                    break;
            }
        }

        bool GiftFinale => ending && ending.GetComponent<RoyalRiderModeling.CastleGiftShop>();

        void BeginCastlePuzzle()
        {
            meetPlayed = true;
            Castle = CastleStep.Puzzle;
            // The party has already left the train. Start at the meeting point without advancing the rail camera.
            if (locomotion.Shop && locomotion.Shop.StartShowcaseAtStop(candle))
            {
                director.holdAt = locomotion.RailDistance;
                cutscenes?.HideMeetingCast();
            }
            else director.holdAt = float.PositiveInfinity; // A layout without a direct encounter uses its station trigger.
            LastEvent = "castle: the candle hands the room directly to the jigsaw";
        }

        void ResetCastle()
        {
            Castle = CastleStep.Approach; castleT = 0f;
            if (director) director.holdAt = float.PositiveInfinity;
            roomDoorOpened = meetPlayed = hallDoorOpened = revealed = endingStarted = false;
            if (doors != null) doors.Close();
            if (roomDoor != null) roomDoor.Close();
            if (frontDoor != null) frontDoor.Close();
            if (candles != null) candles.ResetAll();
            if (partyMood != null) partyMood.SetMood(0f, 0f);
            if (cutscenes != null) cutscenes.ReleaseCastle();
            StoryEvents.Clear("puzzleSolved");
        }

        void OnGUI()
        {
            if (fade == Fade.None) return;
            if (black == null) { black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply(); }
            float a = fade == Fade.Out ? Mathf.Clamp01(fadeT) : 1f - Mathf.Clamp01(fadeT);
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, a);
            GUI.depth = -1000;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
            GUI.color = prev;
        }
    }
}
