// Winter Fairy Tale - a boss waiting at a coaster station.
// Built by the editor generator (WFT_Builder_Bosses + one file per boss). Each boss has two forms:
//   bossForm  the opponent at the station (origin at its feet, facing local +Z = toward the track)
//   cuteForm  the friendly form after it is defeated (origin at the seat point, about 1 m tall) - it can be
//             parented to a coaster seat with SeatCute(seat) so the new friend rides along.
// Animation is procedural: every moving part has a BossPartMotion (bob / sway / pulse / spin / flame flicker), so no
// animation clips are needed. States: Idle (calm loop), Taunt (train is at the station: faster, bigger), Defeated.
//   boss.Taunt(true)   boss.Hit(damage)   boss.Defeat()   boss.ResetBoss()   boss.OnDefeated += ...
using System;
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    [Serializable]
    public class BossPartMotion
    {
        public Transform part;
        [Tooltip("bob: offset = move * sin(time * moveSpeed + phase), local metres")] public Vector3 move;
        public float moveSpeed = 1.5f;
        [Tooltip("sway: euler degrees * sin(time * rotateSpeed + phase)")] public Vector3 rotate;
        public float rotateSpeed = 1.5f;
        [Tooltip("squash / stretch: scale *= 1 + pulse * sin(time * pulseSpeed + phase)")] public Vector3 pulse;
        public float pulseSpeed = 2f;
        [Tooltip("continuous rotation, degrees per second")] public Vector3 spin;
        [Tooltip("use smooth noise instead of sine waves (flames, sparks)")] public bool flicker;
        public float phase;
        [NonSerialized] public Vector3 basePos, baseScale;
        [NonSerialized] public Quaternion baseRot;
        [NonSerialized] public bool cached;
    }

    public class BossActor : MonoBehaviour
    {
        public enum State { Idle, Taunt, Defeated }

        [Header("Identity")]
        public string bossId;
        [Tooltip("1 = first station ... 4 = last")] public int order = 1;
        [Range(1, 4)] public int difficulty = 1;
        public float maxHealth = 100f;
        public string stationLabel;
        [Tooltip("Arc length range of this boss's station on CoasterTrack (m)")] public float stationStart, stationEnd;

        [Header("Forms")]
        public Transform bossForm;
        public Transform cuteForm;

        [Header("Procedural animation")]
        public List<BossPartMotion> motions = new List<BossPartMotion>();
        [Tooltip("animation speed / size multipliers while taunting")] public float tauntSpeed = 1.8f, tauntAmount = 1.6f;

        [Header("Effects")]
        [Tooltip("Optional: played once when the boss is defeated (the steam of its fire going out)")] public ParticleSystem defeatBurst;
        [Header("Skeletal animation (optional)")]
        [Tooltip("rigged model (the coal boss friendly form Little Coal, Sit clip); runs next to the part motions")] public BossRig rig;

        [Header("State (read only)")]
        public State state = State.Idle;
        public float health;

        public event Action<BossActor> OnDefeated;
        public bool IsDefeated { get { return state == State.Defeated; } }
        /// <summary>Defeated and finished changing into the friendly form (the train may leave now).</summary>
        [Tooltip("A friend from the start: only the friendly form is shown where the boss stands; Defeat() skips the shrink " +
                 "and seats it right away (off in the showcase story, where every boss is fought)")]
        public bool friendlyFromStart;
        [Tooltip("L4: once beaten the friendly form stays on its feet where it is (the riders have got off): no seat on the train")] public bool staysOnFoot;
        public bool IsSettled { get { return state == State.Defeated && transition < 0f && cutePop < 0f && !walkingToSeat; } }
        /// <summary>Arc length on the track where the front of the train stops to fight this boss.</summary>
        internal float? vendingEncounterStop;
        internal int waterRequired;
        public float StopS => vendingEncounterStop ?? Mathf.Max(stationStart, stationEnd - 1f);

        internal float SeatedMotionWeight { get; set; } = 1f;
        internal Func<BossActor,bool> PresentStationDefeat;
        internal Action CancelStationDefeat;
        internal GhostDefeat GhostPerformance {get; private set;}
        bool presenting;
        bool walkingToSeat;
        internal void BeginBoardingWalk() => walkingToSeat=true;
        internal void CompleteBoarding(Transform seat) {walkingToSeat=false;SeatCute(seat);}

        float clock, energy = 1f, speed = 1f, punch, transition = -1f, cutePop = -1f;
        Vector3 bossScale = Vector3.one, cuteScale = Vector3.one;

        internal BossStageFire StageFire { get; private set; }
        CoalAgitation coalAgitation;
        bool inited;
        Quaternion stationStandRotation;
        Vector3? arrivingRiders;
        float greetingWeight;

        internal void FaceArrivingRiders(Vector3 riderPosition) => arrivingRiders = riderPosition;

        void Awake() { Init(); }

        /// <summary>Set up the boss (Awake does this in play mode; editor tools that step the boss by hand call it).</summary>
        public void Init()
        {
            if (inited) return;
            inited = true;
            health = maxHealth;
            // Bosses keep the size they were modelled at (coal 1.4 m, candle 2.4 m, ghost 5.2 m, giant 7.5 m: each one
            // bigger than the last). The playable build used to enlarge them for the 12 m decks: candle x3.65,
            // ghost x2.45, giant x1.32; put those numbers back here to get the big versions again.
            if (Application.isPlaying && bossForm)
            {
                float stageScale = 1f;
                bossForm.localScale *= stageScale;
                // Only an enlarged ghost needs lifting, so its veil clears the deck while the pool of light stays on it.
                if (stageScale > 1f && bossId == "ghost" && bossForm.Find("Float") is Transform floating)
                    floating.localPosition += Vector3.up * .31f;
            }
            if (bossForm != null)
            {
                bossScale = bossForm.localScale;
                stationStandRotation = bossForm.localRotation;
            }
            if (Application.isPlaying) {
                StageFire = BossStageFire.Build(this);
                if(bossId=="ghost" && bossForm) GhostPerformance=new GhostDefeat(bossForm);
                if(bossId=="candle" && bossForm) CandleWick.Wick(bossForm.Find("Core"));
            }
            if (cuteForm != null) { cuteScale = cuteForm.localScale; cuteForm.gameObject.SetActive(false); }
            ShowStartForm();
            if (Application.isPlaying && bossId == "coal" && bossForm) coalAgitation = new CoalAgitation(bossForm);
            CacheBases();
        }

        void CacheBases()
        {
            foreach (var m in motions)
            {
                if (m.part == null || m.cached) continue;
                m.basePos = m.part.localPosition; m.baseRot = m.part.localRotation; m.baseScale = m.part.localScale; m.cached = true;
            }
        }

        void Update() { if(!presenting)Tick(Time.deltaTime); }

        /// <summary>Advance the animation and the defeat / friend-form transitions by dt seconds.</summary>
        public void Tick(float dt)
        {
            float targetE = state == State.Taunt ? tauntAmount : 1f, targetS = state == State.Taunt ? tauntSpeed : 1f;
            energy = Mathf.MoveTowards(energy, targetE, dt * 2f);
            speed = Mathf.MoveTowards(speed, targetS, dt * 2f);
            clock += dt * speed;
            bool aboard = IsDefeated && !walkingToSeat && cuteForm && cuteForm.parent != transform;
            ApplyMotions(clock, energy, aboard ? SeatedMotionWeight : 1f);
            if (!IsDefeated)
            {
                coalAgitation?.Advance(clock, dt);
                if (bossId == "giant" && arrivingRiders.HasValue && bossForm)
                    PoseArrival(arrivingRiders.Value, dt);
            }

            if (punch > 0f && bossForm != null && transition < 0f)          // hit reaction: quick squash
            {
                punch = Mathf.Max(0f, punch - dt * 4f);
                float k = Mathf.Sin(punch * Mathf.PI);
                bossForm.localScale = Vector3.Scale(bossScale, new Vector3(1f + 0.18f * k, 1f - 0.22f * k, 1f + 0.18f * k));
            }
            if (transition >= 0f)                                            // defeat: shiver, shrink, vanish
            {
                transition += dt / 0.7f;
                float k = Mathf.Clamp01(transition);
                if (bossForm != null)
                {
                    bossForm.localScale = bossScale * (1f - k * k) * (1f + 0.12f * Mathf.Sin(k * 40f));
                    bossForm.localRotation = Quaternion.Euler(0f, k * k * 540f, 0f);
                }
                if (k >= 1f) FinishDefeat();
            }
            if (cutePop >= 0f && cuteForm == null) cutePop = -1f;            // the friend form was removed: nothing to pop
            if (cutePop >= 0f)                                               // friend form pops in with a bounce
            {
                cutePop += dt / 0.5f;
                float k = Mathf.Clamp01(cutePop);
                float bounce = 1f + 0.35f * Mathf.Sin(k * Mathf.PI) * (1f - k);
                cuteForm.localScale = cuteScale * (k * bounce + (1f - k) * 0f) * Mathf.Lerp(0.2f, 1f, k);
                if (k >= 1f) { cutePop = -1f; cuteForm.localScale = cuteScale; }
            }
        }

        void PoseArrival(Vector3 riders, float dt)
        {
            Vector3 gaze = Vector3.ProjectOnPlane(riders - bossForm.position, Vector3.up);
            if (gaze.sqrMagnitude < 0.01f) return;
            bossForm.rotation = Quaternion.RotateTowards(bossForm.rotation, Quaternion.LookRotation(gaze), 55f * dt);

            greetingWeight = Mathf.MoveTowards(greetingWeight, state == State.Taunt ? 1f : 0f, dt);
            // Layer the greeting on the existing rig motion. The feet stay planted.
            float nod = 10f + 5f * Mathf.Sin(clock * 1.48f);
            float raise = 12f * (0.5f + 0.5f * Mathf.Sin(clock * 1.2f));
            foreach (var motion in motions)
            {
                if (!motion.part) continue;
                switch (motion.part.name)
                {
                    case "Head":
                        motion.part.localRotation *= Quaternion.Euler(nod * greetingWeight, 0f, 0f);
                        break;
                    case "ArmL":
                        motion.part.localRotation *= Quaternion.Euler(-raise * greetingWeight, 0f, -5f * greetingWeight);
                        break;
                }
            }
        }

        // the boss form is gone: show the friendly form and tell the director (which seats it on the train)
        void FinishDefeat()
        {
            transition = -1f;
            if (bossForm != null) bossForm.gameObject.SetActive(false);
            if (cuteForm != null) { cuteForm.gameObject.SetActive(true); cuteForm.localScale = Vector3.zero; cutePop = 0f; }
            if (OnDefeated != null) OnDefeated(this);
        }

        /// <summary>Apply every part motion for a given time (also used by the editor to pose previews).</summary>
        /// <summary>Friend from the start: friendly form at the boss's spot, boss form hidden.</summary>
        void ShowStartForm()
        {
            if (!friendlyFromStart) return;
            if (bossForm != null) bossForm.gameObject.SetActive(false);
            if (cuteForm != null) cuteForm.gameObject.SetActive(true);
        }

        public void ApplyMotions(float time, float amount) => ApplyMotions(time, amount, 1f);

        void ApplyMotions(float time, float amount, float weight)
        {
            CacheBases();
            amount *= weight;
            foreach (var m in motions)
            {
                if (m.part == null) continue;
                float a = time * m.moveSpeed + m.phase, b = time * m.rotateSpeed + m.phase + 1.3f, c = time * m.pulseSpeed + m.phase * 2f;
                float wa, wb, wc;
                if (m.flicker)
                {
                    wa = Mathf.PerlinNoise(a * 0.9f, m.phase) * 2f - 1f;
                    wb = Mathf.PerlinNoise(b * 0.9f, m.phase + 7.1f) * 2f - 1f;
                    wc = Mathf.PerlinNoise(c * 0.9f, m.phase + 13.7f) * 2f - 1f;
                }
                else { wa = Mathf.Sin(a); wb = Mathf.Sin(b); wc = Mathf.Sin(c); }
                m.part.localPosition = m.basePos + m.move * (wa * amount);
                Quaternion spin = m.spin == Vector3.zero ? Quaternion.identity : Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(m.spin * time), weight);
                m.part.localRotation = m.baseRot * spin * Quaternion.Euler(m.rotate * (wb * amount));
                m.part.localScale = Vector3.Scale(m.baseScale, Vector3.one + m.pulse * (wc * amount));
            }
            if (rig != null) rig.Pose(time, amount > 1f + (tauntAmount - 1f) * 0.4f);   // taunt clip once the energy is ramping up
        }

        /// <summary>The train is at this boss's station: animate faster and bigger.</summary>
        public void Taunt(bool on)
        {
            if (state == State.Defeated) return;
            state = on ? State.Taunt : State.Idle;
        }

        /// <summary>Damage the boss (squash reaction); it is defeated when its health reaches zero.</summary>
        public void Hit(float damage)
        {
            if (state == State.Defeated) return;
            health = Mathf.Max(0f, health - damage);
            punch = 1f;
            if (rig != null) rig.Hit();
            if (health <= 0f) Defeat();
        }

        /// <summary>Beat the boss: it shrinks away and its friendly form pops up in its place.</summary>
        public void Defeat() => FinishFight(false);

        internal void FinishFight(bool paidDuringBattle, bool presentStationDefeat = true, bool boardingInFilm = false)
        {
            if (state == State.Defeated || (!paidDuringBattle && !DiamondCollection.UseWater(waterRequired))) return;
            Init();
            coalAgitation?.Reset();
            state = State.Defeated;
            health = 0f;
            if (friendlyFromStart)                                           // already a friend: no shrink, no pop
            {
                transition = -1f; cutePop = -1f;
                if (cuteForm != null) { cuteForm.gameObject.SetActive(true); cuteForm.localScale = cuteScale; }
                if (OnDefeated != null) OnDefeated(this);
                return;
            }
            if (boardingInFilm || (staysOnFoot && !presentStationDefeat))
            {
                // The solved puzzle already opened the doorway. The next shot has its own walking Candler.
                FinishDefeat();
                cutePop = -1f;
                if (cuteForm) cuteForm.localScale = cuteScale;
                return;
            }
            if(presentStationDefeat && PresentStationDefeat?.Invoke(this)==true){
                presenting=true;
                BeginBoardingWalk();
                return;
            }
            transition = 0f;
            if (defeatBurst != null && Application.isPlaying) defeatBurst.Play(true);
            if (Application.isPlaying && !isActiveAndEnabled)               // nobody will tick the transition: finish it now
            {
                FinishDefeat();
                cutePop = -1f;
                if (cuteForm != null) cuteForm.localScale = cuteScale;
            }
        }

        internal void FinishStationDefeat(){
            presenting=false;walkingToSeat=false;
            bossForm.gameObject.SetActive(false);
            cuteForm.gameObject.SetActive(true);cuteForm.localScale=cuteScale;
            OnDefeated?.Invoke(this);
        }

        /// <summary>Put the friendly form on a coaster seat (it keeps animating and rides along).</summary>
        public void SeatCute(Transform seat)
        {
            if (walkingToSeat || cuteForm == null || seat == null) return;
            cuteForm.SetParent(seat, false);
            cuteForm.localPosition = Vector3.zero;
            cuteForm.localRotation = Quaternion.identity;
        }

        /// <summary>Back to the start of the ride: boss form at its station, full health.</summary>
        public void ResetBoss()
        {
            coalAgitation?.Reset();
            if(presenting)CancelStationDefeat?.Invoke();
            presenting=false; walkingToSeat=false;
            state = State.Idle; health = maxHealth; transition = -1f; cutePop = -1f; punch = 0f;
            if (defeatBurst != null) defeatBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (cuteForm != null)
            {
                cuteForm.SetParent(transform, false);
                cuteForm.localPosition = Vector3.zero; cuteForm.localRotation = Quaternion.identity; cuteForm.localScale = cuteScale;
                cuteForm.gameObject.SetActive(false);
            }
            if (bossForm != null) { bossForm.gameObject.SetActive(true); bossForm.localScale = bossScale; bossForm.localRotation = stationStandRotation; }
            arrivingRiders = null;
            greetingWeight = 0f;
        }
    }
}
