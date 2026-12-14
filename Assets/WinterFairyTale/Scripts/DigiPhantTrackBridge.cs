// Winter Fairy Tale - glue between the teammates' DigiPhant train (DigiPhantController / DigiPhantLocomotion /
// DigiPhantRhythmRide, unchanged) and our ride (BossDirector, BossActor, diamonds, castle finale).
// Built and wired by WFT_Builder_DigiPhant (one component on Train_DigiPhant). It never moves the train itself:
//   - every frame it reports the front of the train to the BossDirector and collects the diamonds it passes;
//   - in front of the next boss stop (and the end of the track) it lowers DigiPhantLocomotion.railMaxSpeed so a
//     continuous drive brakes, and stops it (StopMotion) at the stop point; Manual drive resumes by itself when the boss
//     has become a friend (the locomotion's lift assist would otherwise creep up the sloping station ends);
//   - it decides when a boss is beaten:
//       Christmas Rap  the cue shown at the station is the attack: the first matched cue (after the boss taunted for
//                      minTauntSeconds) beats the boss and does NOT move the train or use up the cue; once the boss is a
//                      friend, the same cue drives on. So the 40 cues of the chart still carry the train through the ride.
//       Manual drive / Start ride  the boss gives up after the train has waited driveFightSeconds;
//       any mode       the F key or the HUD button.
// The DigiPhant rhythm mode moves the train 1/10 of the current segment per matched cue; its segments end at the 'stop'
// sections of DigiPhantLocomotion.railTrack. The builder gives the locomotion a copy of our track ("DigiPhant_RailView")
// whose only stop sections are the boss stop points and the castle finish, so 4 stretches x 10 cues = the 40 cues of the
// Christmas Rap chart = one complete ride, and every rhythm stretch ends exactly at a boss.
// Walk spans (Snow Ridge forest, track sections of kind "hidden"): the train waits at the drop-off station in front of
// the span until its boss (the campfire) is a friend, then SkipWalk() moves it across to the pickup station (the riders walk
// the maze meanwhile). autoSkipWalk does that after walkSeconds; a game that plays the maze sets autoSkipWalk = false and
// calls SkipWalk() itself. The rail view has a rhythm stop right behind the pickup point, so the next 10 cues start there.
// A boss whose stop is at the very end of the track (the candle at the castle station) is fought at the finish point.
// LateUpdate runs before DigiPhantController.LateUpdate (execution order -50) and only calls Tick(Time.deltaTime), so the
// editor ride test can step it by hand.
using System.Collections.Generic;
using System.Reflection;
using DigiPhant;
using UnityEngine;

namespace WinterFairyTale
{
    [DefaultExecutionOrder(-50)]
    public class DigiPhantTrackBridge : MonoBehaviour
    {
        [Header("Wiring (filled by the generator)")]
        [Tooltip("Our generated track (BossDirector and diamonds use its arc length)")] public CoasterTrack track;
        [Tooltip("The copy of the track the DigiPhant locomotion drives on (stop sections = boss stops + finish)")] public CoasterTrack railView;
        public BossDirector director;
        public DigiPhantLocomotion locomotion;
        public DigiPhantController controller;

        [Header("Train geometry (m, along the track)")]
        [Tooltip("From the locomotion's rail distance (centre of the elephant coach) forward to the front of the train")] public float frontOffset = 0.6f;
        [Tooltip("Front to rear of the whole train")] public float trainLength = 5f;
        [Tooltip("Arc length of the train front at the start (DigiPhantLocomotion.railStartDistance + frontOffset)")] public float startFront = 5f;
        [Tooltip("Arc length of the train front where the ride ends (castle party hall)")] public float finishFront = 785f;
        [Tooltip("The rhythm segments end this far before the hold point, so a rhythm step always completes before the hold")] public float holdBack = 0.1f;

        [Header("Boss fights")]
        [Tooltip("Christmas Rap: the boss must have taunted at least this long before a correct gesture beats it")] public float minTauntSeconds = 1f;
        [Tooltip("Manual drive / Start ride: the boss gives up after the train has waited this long")] public float driveFightSeconds = 4f;
        [Tooltip("Braking in front of a stop (m/s^2, world)")] public float brakeDecel = 6f;

        [Header("Walk spans (forest maze)")]
        [Tooltip("Move the train across a walk span by itself once the drop-off boss is a friend (off: the game calls SkipWalk)")] public bool autoSkipWalk = true;
        [Tooltip("With autoSkipWalk: seconds the train waits at the drop-off before it is moved across")] public float walkSeconds = 1.5f;

        [Header("Story levels (Snow Ridge, filled by the generator; the game side may drive them itself)")]
        [Tooltip("Level 1: the kitchen fire, smoke and coal embers go out when the coal imp is beaten")] public KitchenFight kitchenFight;
        [Tooltip("Level 4: the dark castle hall; revealed at the finish until the puzzle does it")] public PartyHallMood partyMood;
        [Tooltip("Reveal the party hall when the ride finishes (turn off once the puzzle calls SetMood itself)")] public bool revealAtFinish = true;

        [Header("UI")]
        public bool showHud = true;
        [Tooltip("Keep the Christmas Rap playing at the party hall after the ride")] public bool finaleMusic = true;

        public bool Finished { get; private set; }
        /// <summary>Arc length of the train front on our track (m).</summary>
        public float FrontS { get { return locomotion != null ? locomotion.RailDistance + frontOffset : 0f; } }
        public bool Ready { get { return locomotion != null && locomotion.AnimationActive && locomotion.UsesRail; } }
        public bool RhythmAvailable { get { return locomotion != null && locomotion.Rhythm != null; } }
        public bool RhythmPlaying { get { return RhythmAvailable && locomotion.Rhythm.Playing; } }
        public bool RhythmKeyboard { get { return RhythmAvailable && locomotion.Rhythm.Keyboard; } }
        public bool StepActive { get { return locomotion != null && locomotion.RhythmStepActive; } }
        public bool ManualDrive { get { return locomotion != null && locomotion.ManualRailDrive; } }
        /// <summary>The boss the train is waiting for (or braking for), null when the way is clear.</summary>
        public BossActor BossAhead { get; private set; }
        public bool WaitingForBoss { get; private set; }
        public float WaitTime { get; private set; }
        public string LastEvent { get; private set; } = "";
        /// <summary>False when UnityEngine.Input is switched off (Active Input Handling not yet 'Both' after a restart).</summary>
        public bool LegacyInputAvailable { get; private set; } = true;
        public float HoldS { get; private set; }
        /// <summary>The train stands at a drop-off station and waits for the riders' walk (SkipWalk).</summary>
        public bool WalkPending { get; private set; }
        /// <summary>The train stands at a drop-off whose boss is a friend: matched cues do not move it (the walk comes first).</summary>
        public bool AtWalk { get; private set; }
        /// <summary>Number of walk spans the train was moved across in this ride.</summary>
        public int WalksDone { get; private set; }

        struct WalkSpan { public float hold, pickupFront, hiddenStart, hiddenEnd; public bool done; }
        readonly List<WalkSpan> walks = new List<WalkSpan>();
        float walkTimer;
        static FieldInfo railDistanceField;
        static MethodInfo placeOnRailMethod;

        /// <summary>A stopped train counts as "at the stop" this close to it (the director uses the same 0.6 m).</summary>
        public const float ArriveTolerance = 0.6f;

        bool inited, finaleStarted, prevStepActive, parked;
        float parkedCruise, parkedLift;
        int poseVersion = -1, resumeDrive;
        float prevFront, originalMaxSpeed = -1f, eventTime;
        AudioSource finale;
        string inputWarning = "";

        void Start() { Init(); }

        /// <summary>Find missing references, remember the locomotion's top speed (play mode calls this from Start).</summary>
        public void Init()
        {
            if (inited) return;
            inited = true;
            if (locomotion == null) locomotion = GetComponentInChildren<DigiPhantLocomotion>();
            if (controller == null && locomotion != null) controller = locomotion.GetComponent<DigiPhantController>();
            if (director != null) director.Init();
            if (locomotion != null) originalMaxSpeed = locomotion.railMaxSpeed;
            FindWalkSpans();
            if (Application.isPlaying)
            {
                if (locomotion != null && locomotion.followCamera == null) locomotion.followCamera = Camera.main;
                try { Input.GetKey(KeyCode.None); LegacyInputAvailable = true; }
                catch (System.InvalidOperationException) { LegacyInputAvailable = false; }
                if (finaleMusic)
                {
                    finale = gameObject.AddComponent<AudioSource>();
                    finale.playOnAwake = false; finale.loop = true; finale.spatialBlend = 0f; finale.volume = 0.6f;
                    finale.clip = Resources.Load<AudioClip>("DigiPhantRhythm/Christmas Rap");
                }
            }
        }

        void LateUpdate() { Tick(Time.deltaTime); }

        /// <summary>One frame of the ride logic. Runs before DigiPhantLocomotion.Evaluate of the same frame.</summary>
        public void Tick(float dt)
        {
            if (!inited) Init();
            if (locomotion == null || track == null) return;
            if (!LegacyInputAvailable && RhythmKeyboard)
            {
                // the teammates' keyboard test reads UnityEngine.Input, which only works after Unity restarted with 'Both'
                locomotion.Rhythm.SetKeyboard(false);
                inputWarning = "Keyboard test needs one Unity restart (Player Settings > Active Input Handling = Both). Use Camera gestures or Manual drive for now.";
            }
            if (!Ready) return;                                   // DigiPhantLocomotion initialises in its first Evaluate
            if (locomotion.RailPoseVersion != poseVersion) { poseVersion = locomotion.RailPoseVersion; ResetRide(); }

            float front = FrontS;
            if (director != null) director.ReportTrainS(front, dt);
            DiamondCollection.CollectAlongTrack(Mathf.Min(prevFront, front) - 1f, front + 1f);
            prevFront = front;

            // where the train has to wait next: the next boss that is not a friend yet, a walk span, else the castle
            BossAhead = NextBoss(front);
            float hold = finishFront;
            if (BossAhead != null) hold = Mathf.Min(hold, Mathf.Max(StopOf(BossAhead), front));
            int walk = NextWalk(front);
            if (walk >= 0) hold = Mathf.Min(hold, Mathf.Max(walks[walk].hold, front));
            HoldS = hold;
            WaitingForBoss = BossAhead != null && front >= StopOf(BossAhead) - ArriveTolerance;
            // at a drop-off whose boss is a friend (only a boss *before* the drop-off holds the walk up; the bosses further on
            // wait for the train at their own stops): the riders walk, the train must not drive into the closed track
            bool bossBeforeWalk = walk >= 0 && BossAhead != null && StopOf(BossAhead) <= walks[walk].hold + ArriveTolerance;
            AtWalk = walk >= 0 && !bossBeforeWalk && front >= walks[walk].hold - ArriveTolerance;
            // parked at a boss: the locomotion gets no motor at all, so a cue matched for the attack (or held while the boss
            // turns into a friend) neither creeps the train up the sloping station end (the lift assist of
            // DigiPhantLocomotion.UpdateRailSpeed ignores railMaxSpeed) nor un-pauses the Christmas Rap for a frame
            SetParked((WaitingForBoss || AtWalk) && (parked || (!StepActive && Mathf.Abs(locomotion.CurrentSpeed) < 0.01f)));
            bool stepStarted = StepActive && !prevStepActive;          // a cue was matched since the last frame
            if (AtWalk && stepStarted) locomotion.StopMotion();        // a cue matched during the walk does not move the train (the cue stays)
            float pb = Mathf.Max(0.1f, locomotion.railPlaybackSpeed);
            float step = Mathf.Min(dt, 0.1f);

            // continuous drives (Manual drive, Start ride) stop at the hold point; rhythm steps end there by themselves
            bool continuous = ManualDrive || (!RhythmAvailable && locomotion.HasDeparted && Mathf.Abs(locomotion.CurrentSpeed) > 0.001f);
            float move = Mathf.Abs(locomotion.CurrentSpeed) * pb * step;
            if (continuous && front + move + 0.02f >= hold)
            {
                resumeDrive = hold < finishFront - 0.01f || BossAhead != null ? (ManualDrive ? 1 : 2) : 0;
                locomotion.StopMotion();
            }

            // at a drop-off with its boss a friend: wait for the walk, then move the train across the hidden span
            WalkPending = AtWalk && !StepActive && Mathf.Abs(locomotion.CurrentSpeed) < 0.01f;
            if (WalkPending)
            {
                if (ManualDrive) { locomotion.StopMotion(); resumeDrive = 1; }
                walkTimer += dt;
                if (autoSkipWalk && walkTimer >= walkSeconds) SkipWalk();
            }
            else walkTimer = 0f;

            if (WaitingForBoss)
            {
                WaitTime += dt;
                if (stepStarted) Attack();       // normally PostTick already did this in the frame the cue was matched
                else if (!BossAhead.IsDefeated && resumeDrive != 0 && WaitTime >= driveFightSeconds) DefeatBossAhead("waiting");
            }
            else
            {
                WaitTime = 0f;
                if (resumeDrive != 0 && !Finished && !WalkPending)
                {
                    if (resumeDrive == 1) locomotion.StartManualRailDrive();
                    else locomotion.StartRailTrip();
                    resumeDrive = 0;
                }
            }
            prevStepActive = StepActive;

            // brake smoothly in front of the hold point (the locomotion clamps its speed with this; uphill its lift assist
            // can still push, the StopMotion above catches that)
            if (originalMaxSpeed < 0f) originalMaxSpeed = locomotion.railMaxSpeed;
            float d = Mathf.Max(0f, hold - front);
            float limit = Mathf.Min(originalMaxSpeed, Mathf.Sqrt(2f * brakeDecel * d) / pb);
            if (step > 0f) limit = Mathf.Min(limit, d / (step * pb));
            if (d < 0.002f) limit = 0f;
            locomotion.railMaxSpeed = limit;

            if (!Finished && BossAhead == null && front >= finishFront - ArriveTolerance && Mathf.Abs(locomotion.CurrentSpeed) < 0.01f && !StepActive && !ManualDrive) FinishRide();
        }

        /// <summary>Second half of the frame (DigiPhantTrackBridgeLate, after DigiPhantController.LateUpdate): a cue matched in
        /// this frame while the train waits at a boss becomes the attack right away, before the audio update, so the
        /// rhythm ride's one-frame "train moving" (music un-paused) never reaches the speakers. A step that was already
        /// running when the train came within ArriveTolerance (the step that brings it to the stop) is left alone.</summary>
        public void PostTick()
        {
            if (!inited || locomotion == null || !Ready || Finished) return;
            if (WaitingForBoss && BossAhead != null && StepActive && !prevStepActive) Attack();
            else if (AtWalk && StepActive && !prevStepActive) locomotion.StopMotion();   // the riders are walking: the cue stays
            prevStepActive = StepActive;
        }

        /// <summary>The matched cue attacks the boss instead of moving the train (the cue stays the same).</summary>
        void Attack()
        {
            locomotion.StopMotion();
            if (BossAhead == null || BossAhead.IsDefeated) return;
            if (WaitTime >= minTauntSeconds) DefeatBossAhead("gesture");
            else Note("Keep holding the cue - the boss is still taunting!");
        }

        /// <summary>Where the train front waits for this boss: BossActor.StopS, except for the boss of the station the train
        /// starts in (the villa kitchen): the whole train stands in that station and fights it at the start position.</summary>
        public float StopOf(BossActor b)
        {
            if (startFront >= b.stationStart - 0.01f && startFront < b.StopS) return startFront;
            return b.StopS > finishFront - 2f ? finishFront : b.StopS;     // a boss at the end of the track: fought at the finish
        }

        // ---------------------------------------------------------------- walk spans
        void FindWalkSpans()
        {
            walks.Clear();
            if (track == null) return;
            var secs = track.sections;
            for (int i = 0; i < secs.Count; i++)
            {
                if (secs[i].kind != "hidden") continue;
                int di = -1, pi = -1;   // Section is a struct: indices instead of null
                for (int k = 0; k < secs.Count; k++)
                {
                    var s = secs[k];
                    if (s.kind != "station" && s.kind != "stop") continue;
                    if (s.end <= secs[i].start + 0.01f && (di < 0 || s.end > secs[di].end)) di = k;
                    if (s.start >= secs[i].end - 0.01f && (pi < 0 || s.start < secs[pi].start)) pi = k;
                }
                if (di < 0 || pi < 0) continue;
                var drop = secs[di];
                walks.Add(new WalkSpan { hold = Mathf.Max(drop.start, drop.end - 1f), pickupFront = PickupFront(secs[pi]), hiddenStart = secs[i].start, hiddenEnd = secs[i].end });
            }
        }

        /// <summary>Where the train front stands after a walk: its rear coach 0.3 m inside the pickup station.</summary>
        public float PickupFront(CoasterTrack.Section pick) { return Mathf.Min(pick.end - 0.5f, pick.start + trainLength + 0.3f); }

        int NextWalk(float front)
        {
            for (int i = 0; i < walks.Count; i++) if (!walks[i].done && front < walks[i].hiddenStart) return i;
            return -1;
        }

        /// <summary>Move the waiting train across the walk span to the pickup station (the riders walked the maze).
        /// Returns false when the train is not waiting at a drop-off.</summary>
        public bool SkipWalk()
        {
            int i = NextWalk(FrontS);
            if (i < 0 || locomotion == null || !Ready) return false;
            var w = walks[i];
            if (railDistanceField == null)
            {
                var t = typeof(DigiPhantLocomotion);
                railDistanceField = t.GetField("railDistance", BindingFlags.Instance | BindingFlags.NonPublic);
                placeOnRailMethod = t.GetMethod("PlaceOnRail", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            if (railDistanceField == null || placeOnRailMethod == null) { Note("Walk span: the DigiPhant locomotion changed, the train cannot be moved"); return false; }
            locomotion.StopMotion();
            railDistanceField.SetValue(locomotion, w.pickupFront - frontOffset);
            placeOnRailMethod.Invoke(locomotion, null);
            locomotion.UpdateRailCamera();
            w.done = true; walks[i] = w;
            WalksDone++;
            prevFront = FrontS; walkTimer = 0f; WalkPending = false; AtWalk = false;
            Note("Everyone walked through the forest - all aboard at the next station!");
            return true;
        }

        BossActor NextBoss(float front)
        {
            if (director == null) return null;
            BossActor best = null;
            foreach (var b in director.bosses)
            {
                if (b == null || b.IsSettled || front > b.stationEnd + 3f) continue;
                if (best == null || StopOf(b) < StopOf(best)) best = b;
            }
            return best;
        }

        /// <summary>Beat the boss the train is waiting for (F key / HUD button / the rules above).</summary>
        public void DefeatBossAhead(string why = "button")
        {
            var b = BossAhead != null ? BossAhead : NextBoss(FrontS);
            if (b == null || b.IsDefeated) return;
            b.Defeat();
            if (kitchenFight != null && b.bossId == "coal") kitchenFight.Victory();
            Note("Boss " + b.order + " beaten (" + why + ") - a new friend climbs aboard!");
        }

        void FinishRide()
        {
            Finished = true;
            SetParked(false);
            if (ManualDrive) locomotion.StopMotion();
            if (RhythmPlaying) locomotion.Rhythm.StopRound();
            Note("Welcome to the castle party!");
            if (partyMood != null && revealAtFinish) partyMood.SetMood(1f, 3f);
            if (finale != null && finale.clip != null && !finaleStarted) { finale.Play(); finaleStarted = true; }
        }

        void SetParked(bool on)
        {
            if (on == parked || locomotion == null) return;
            parked = on;
            if (on) { parkedCruise = locomotion.railCruiseSpeed; parkedLift = locomotion.railLiftSpeed; locomotion.railCruiseSpeed = 0f; locomotion.railLiftSpeed = 0f; }
            else { locomotion.railCruiseSpeed = parkedCruise; locomotion.railLiftSpeed = parkedLift; }
        }

        /// <summary>True while the train stands at a boss with its motor switched off (see SetParked).</summary>
        public bool Parked { get { return parked; } }

        void OnDisable() { SetParked(false); }

        /// <summary>New ride (the train went back to the start): bosses, diamonds and the finale start over.</summary>
        void ResetRide()
        {
            SetParked(false);
            Finished = false; finaleStarted = false; WaitTime = 0f; resumeDrive = 0; prevStepActive = StepActive;
            for (int i = 0; i < walks.Count; i++) { var w = walks[i]; w.done = false; walks[i] = w; }
            WalksDone = 0; walkTimer = 0f; WalkPending = false; AtWalk = false;
            if (finale != null) finale.Stop();
            if (director != null) director.ResetAll();
            if (kitchenFight != null) kitchenFight.ResetFight();
            if (partyMood != null) partyMood.SetMood(0f, 0f);
            DiamondCollection.ResetAll();
            prevFront = FrontS;
            Note("");
        }

        void Note(string s) { LastEvent = s; eventTime = Time.realtimeSinceStartup; }

        // ---------------------------------------------------------------- the teammates' buttons, for tests and tools
        /// <summary>Same as the DigiPhant "Start Christmas Rap" button (keyboard or camera cues).</summary>
        public void StartRhythmRound(bool keyboard)
        {
            if (!RhythmAvailable) return;
            locomotion.ResetPosition();
            locomotion.Rhythm.SetKeyboard(keyboard);
            locomotion.Rhythm.StartRound();
        }

        /// <summary>Same as the DigiPhant "Manual drive" button.</summary>
        public void StartManualDrive() { if (locomotion != null) locomotion.StartManualRailDrive(); }

        // ---------------------------------------------------------------- HUD (bottom of the screen, clear of the DigiPhant panels)
        string Status()
        {
            if (!Ready) return "";
            if (Finished) return "Castle party hall! " + Friends() + " friends on the train, diamonds " + DiamondCollection.Collected + "/" + DiamondCollection.Total + ".";
            var b = BossAhead;
            if (b != null && WaitingForBoss)
            {
                string who = "Boss " + b.order + " (" + BossName(b.bossId) + ")";
                if (b.IsDefeated) return who + " is turning into a friend...";
                if (RhythmPlaying) return who + " blocks the track! Show the cue to attack it" + (WaitTime < minTauntSeconds ? " (it is still taunting)" : "") + " - when it is a friend, the same cue drives on.";
                if (resumeDrive != 0 || ManualDrive)
                    return who + " blocks the track! Fighting... " + Mathf.Max(0f, driveFightSeconds - WaitTime).ToString("0.0") + " s";
                return who + " is waiting. Start Christmas Rap or Manual drive, or press F to beat it.";
            }
            if (WalkPending) return "Track closed ahead - everyone walks through the forest to the next station" + (autoSkipWalk ? "..." : " (the game moves the train when the walk is done).");
            if (b != null) return "Next: Boss " + b.order + " (" + BossName(b.bossId) + ") in " + Mathf.Max(0f, StopOf(b) - FrontS).ToString("0") + " m.";
            return "All four bosses are friends - on to the castle (" + Mathf.Max(0f, finishFront - FrontS).ToString("0") + " m).";
        }

        int Friends() { int n = 0; if (director != null) foreach (var b in director.bosses) if (b != null && b.IsDefeated) n++; return n; }

        static string BossName(string id)
        {
            switch (id)
            {
                case "coal": return "Coal Imp";
                case "candle": return "Candle Flame";
                case "ghost": return "Ghost Lady";
                case "giant": return "Fire Crystal Giant";
                default: return id;
            }
        }

        void OnGUI()
        {
            if (!showHud || !Ready) return;
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.F) { DefeatBossAhead("F key"); e.Use(); }   // Event works with either input system
            float left = controller != null && controller.showControls ? Mathf.Min(350f, Screen.width * 0.32f) + 30f : 10f;
            float w = Mathf.Min(620f, Screen.width - left - 10f);
            if (w < 160f) return;
            var r = new Rect(left + (Screen.width - left - 10f - w) * 0.5f, Screen.height - 104f, w, 94f);
            GUI.Box(r, GUIContent.none);
            var style = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 13 };
            GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 4f, r.width - 16f, r.height - 8f));
            int defeated = Friends(), total = director != null ? director.bosses.Count : 0;
            GUILayout.Label("WINTER FAIRY TALE RIDE  ·  friends " + defeated + "/" + total + "  ·  diamonds " + DiamondCollection.Collected + "/" + DiamondCollection.Total +
                "  ·  " + FrontS.ToString("0") + " / " + finishFront.ToString("0") + " m", style);
            GUILayout.Label(Status(), style);
            GUILayout.BeginHorizontal();
            string note = inputWarning.Length > 0 ? inputWarning : (Time.realtimeSinceStartup - eventTime < 4f ? LastEvent : "Christmas Rap: the cue at a station attacks the boss · Manual drive: bosses give up after " + driveFightSeconds.ToString("0") + " s · F = beat it now");
            GUILayout.Label(note, style);
            if (BossAhead != null && WaitingForBoss && !BossAhead.IsDefeated && GUILayout.Button("Beat boss (F)", GUILayout.Width(110f))) DefeatBossAhead();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
