// Winter Fairy Tale - runs the boss encounters along the coaster (one BossDirector on the coaster root).
// It only needs to know where the train is on the track:
//   - call director.ReportTrainS(s) every frame with the train's arc length on CoasterTrack, or
//   - assign 'train' (any Transform that moves with the train): the director finds the nearest track position.
// The train stops for a boss at director.NextStop(s) (front of the train, one metre before the end of the station).
// When the train comes near a boss station the boss starts taunting; your game logic then calls
// director.HitCurrent(damage) / director.DefeatCurrent() (or sets autoDefeatAfter for a hands-free demo).
// Defeated bosses turn into their friendly form and, if 'seats' are assigned, sit down on the train.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class BossDirector : MonoBehaviour
    {
        public CoasterTrack track;
        [Tooltip("Bosses in ride order (filled by the generator)")] public List<BossActor> bosses = new List<BossActor>();
        [Tooltip("Optional: something that moves with the train; leave empty and call ReportTrainS yourself")] public Transform train;
        [Tooltip("Arc length from the 'train' transform forward to the front of the train (m): the train stops with its FRONT at the stop point")] public float trainFrontOffset = 0f;
        [Tooltip("Seats for the defeated (friendly) bosses, one per boss in ride order")] public List<Transform> seats = new List<Transform>();
        [Tooltip("The boss starts taunting when the train is this many metres before its station")] public float tauntLead = 30f;
        [Tooltip("Demo: defeat the boss automatically after the train has waited this long at its station (0 = off)")] public float autoDefeatAfter = 0f;

        public event Action<BossActor> OnBossDefeated;
        /// <summary>The boss whose station the train is in (or approaching), null between stations.</summary>
        public BossActor Current { get; private set; }
        public float TrainS { get; private set; }

        /// <summary>Ease into the snow-covered canopy before the mist station.</summary>
        internal float ForestApproachSpeedLimit(float s)
        {
            if (Current == null || Current.bossId != "giant" || Current.IsDefeated)
                return float.PositiveInfinity;
            float metresToStop = Current.StopS - s;
            if (metresToStop < 0f || metresToStop >= 35f) return float.PositiveInfinity;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 35f, metresToStop));
            return Mathf.Lerp(2.25f, 10f, blend);
        }
        public int DefeatedCount { get; private set; }

        float dwell, lastS = -1f;

        bool inited;

        void Awake() { Init(); }

        /// <summary>Hook up the bosses (Awake does this in play mode).</summary>
        public void Init()
        {
            if (inited) return;
            inited = true;
            if (track == null) track = GetComponent<CoasterTrack>();
            foreach (var b in bosses) if (b != null) b.OnDefeated += HandleDefeated;
        }

        void Update()
        {
            if (train != null && track != null)
            {
                lastS = track.NearestS(train.position, lastS);
                ReportTrainS(lastS + trainFrontOffset);
            }
        }

        // The mist arrival continues along the brake track beyond the platform.
        static float EncounterEnd(BossActor boss)
        {
            float end = boss.stationEnd + 3f;
            return boss.bossId == "giant" ? Mathf.Max(end, boss.StopS + .1f) : end;
        }

        /// <summary>Tell the director where the train is (arc length on the track, metres).</summary>
        public void ReportTrainS(float s) { ReportTrainS(s, Time.deltaTime); }

        /// <summary>Same, with an explicit time step (for controllers that do not run on Unity's frame clock).</summary>
        public void ReportTrainS(float s, float dt)
        {
            TrainS = s;
            BossActor now = null;
            foreach (var b in bosses)
            {
                if (b == null || b.IsDefeated) continue;
                bool near = s >= b.stationStart - tauntLead && s <= EncounterEnd(b);
                b.Taunt(near);
                if (near && b.bossId == "giant" && track)
                {
                    track.Evaluate(Mathf.Min(s, b.StopS), out var rider, out _);
                    b.FaceArrivingRiders(rider);
                }
                if (near && now == null) now = b;
            }
            if (now != Current) { Current = now; dwell = 0f; }
            if (Current != null && s >= Current.StopS - 0.6f)
            {
                dwell += dt;
                if (!Current.vendingEncounterStop.HasValue && autoDefeatAfter > 0f && dwell >= autoDefeatAfter) Current.Defeat();
            }
        }

        /// <summary>Extra stop (arc length) set by WFT_CutsceneDirector while a cutscene plays in front of a boss stop;
        /// positive infinity = none.</summary>
        [NonSerialized] public float holdAt = float.PositiveInfinity;

        /// <summary>Arc length where the front of the train has to stop next: the stop point of the first boss ahead
        /// that has not finished turning into its friendly form (positive infinity when there is none).
        /// Train controllers clamp with it:  s = Mathf.Min(s + speed * dt, director.NextStop(s));</summary>
        public float NextStop(float s)
        {
            float best = float.PositiveInfinity;
            if (s <= holdAt + 0.01f) best = Mathf.Max(holdAt, s);   // a cutscene holds the train short of a stop
            foreach (var b in bosses)
            {
                if (b == null || b.IsSettled) continue;
                if (s > EncounterEnd(b)) continue;           // really past this station
                float stop = Mathf.Max(b.StopS, s);            // already beyond the stop point (but still in the station): wait right here
                if (stop < best) best = stop;
            }
            return best;
        }

        /// <summary>True while the train has to wait at a boss station (the boss there is not beaten yet).</summary>
        public bool MustWaitAt(float s) { return s >= NextStop(s) - 0.05f; }

        public void HitCurrent(float damage) { if (Current != null) Current.Hit(damage); }
        public void DefeatCurrent() { if (Current != null) Current.Defeat(); }

        void HandleDefeated(BossActor b)
        {
            int i = bosses.IndexOf(b);
            if (!b.staysOnFoot && i >= 0 && i < seats.Count && seats[i] != null) b.SeatCute(seats[i]);
            DefeatedCount++;
            if (OnBossDefeated != null) OnBossDefeated(b);
        }

        /// <summary>New ride: every boss back at its station.</summary>
        public void ResetAll() => ResetAll(null);

        internal void ResetAll(BossActor seatedAtDeparture)
        {
            foreach (var b in bosses) if (b != null && b != seatedAtDeparture) b.ResetBoss();
            DefeatedCount = seatedAtDeparture && seatedAtDeparture.IsSettled ? 1 : 0; Current = null; dwell = 0f; lastS = -1f;
        }
    }
}
