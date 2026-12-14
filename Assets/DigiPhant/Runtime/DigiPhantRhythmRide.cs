using System;
using UnityEngine;

namespace DigiPhant
{
    internal sealed class DigiPhantRhythmRide : MonoBehaviour
    {
        [Serializable] sealed class Chart { public float bpm; public Cue[] cues; }
        [Serializable] struct Cue { public float time; public int action; }

        static readonly KeyCode[] Keys =
        {
            KeyCode.None, KeyCode.UpArrow, KeyCode.None, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.Alpha1, KeyCode.Alpha2
        };

        Chart chart;
        AudioSource music;
        RideWaitingMusic waitingMusic;
        const float RideVolume = .68f;
        int cueIndex = -1;
        DigiPhantLocomotion ride;
        DigiPhantController controls;
        float heldFor;
        float stepBeganAt;
        GestureBeatLane lane;
        float interruptedSeconds;
        float hitAt=float.NegativeInfinity;
        internal float BeatSeconds => 60f/chart.bpm;
        internal float SecondsToNextCue
        {
            get
            {
                if(!musicStarted) return CueDuration;
                float position=(float)music.timeSamples/music.clip.frequency;
                float start=chart.cues[cueIndex].time;
                // The audio mixer may already have wrapped the last sample of the loop.
                if(cueIndex==chart.cues.Length-1 && position<start-.1f)return 0;
                return Mathf.Clamp(start+CueDuration-position,0,CueDuration);
            }
        }
        internal void WaitForBoarding(float remaining)
        {
            interruptedSeconds=remaining;
            ClearMatch();
        }
        internal float ResumeAfterStation()
        {
            float remaining=interruptedSeconds;interruptedSeconds=0;
            return remaining;
        }
        internal float TakeStepDuration() => CueDuration;
        bool musicStarted, railMoving;
        public bool NextReady { get; private set; }
        internal float CueDuration
        {
            get
            {
                int next = cueIndex + 1;
                float end = next < chart.cues.Length ? chart.cues[next].time : music.clip.length;
                return end - chart.cues[cueIndex].time;
            }
        }
        public bool Playing { get; private set; }
        public bool Keyboard { get; private set; }

        void Awake()
        {
            ride=GetComponent<DigiPhantLocomotion>();
            controls=GetComponent<DigiPhantController>();
            var data = Resources.Load<TextAsset>("DigiPhantRhythm/Christmas Rap Cues");
            if (data) chart = JsonUtility.FromJson<Chart>(data.text);
            // Large-movement version: the song's fist and open-hand cues become left-arm and right-arm cues.
            if (chart?.cues != null)
                for (int i = 0; i < chart.cues.Length; i++)
                    if (chart.cues[i].action == 5) chart.cues[i].action = 3;
                    else if (chart.cues[i].action == 6) chart.cues[i].action = 4;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = 0f;
            music.clip = Resources.Load<AudioClip>("DigiPhantRhythm/Christmas Rap");
        }

        void Start()
        {
            waitingMusic = RideWaitingMusic.ForScene(gameObject.scene);
            waitingMusic.SetRiding(railMoving);
        }

        void Update()
        {
            if (!musicStarted) return;
            float gain=railMoving?1:0;
            if(Playing && railMoving && !NextReady)
                gain=Mathf.SmoothStep(0,1,Mathf.Clamp01(SecondsToNextCue/.075f));
            music.volume=Mathf.MoveTowards(music.volume,RideVolume*gain,Time.unscaledDeltaTime*RideVolume/.06f);
        }

        public void StartRound()
        {
            if (!music || !music.clip || chart?.cues == null || chart.cues.Length == 0) return;
            StopRound();
            lane ??= new GestureBeatLane();
            hitAt=float.NegativeInfinity;
            cueIndex = 0;
            Playing = true;
        }

        public void StopRound()
        {
            if (music) music.Stop();
            if (waitingMusic) waitingMusic.SetRiding(false);
            Playing = NextReady = musicStarted = railMoving = false;
            cueIndex = -1;
            interruptedSeconds = 0f;
            heldFor = 0f;
        }

        public void SetKeyboard(bool enabled)
        {
            Keyboard = enabled;
            heldFor = 0f;
        }

        void OnDisable() => StopRound();

        bool IsDetected(int cue, DigiPhantController controller, float now, bool moving)
        {
            int action = chart.cues[cue].action;
            return action > 0 && action < Keys.Length && (Keyboard
                ? Input.GetKey(Keys[action]) : controller.HasRhythmAction(action, now, moving ? stepBeganAt : float.NegativeInfinity));
        }

        public bool TryMatch(DigiPhantController controller, float now, float dt, bool moving)
        {
            if (!Playing || NextReady) return false;
            // Once moving, remember the next cue even when the hand is released before its beat.

            int cue = moving ? (cueIndex + 1) % chart.cues.Length : cueIndex;
            bool detected = IsDetected(cue, controller, now, moving);
            heldFor = detected ? heldFor + dt : Mathf.Max(0, heldFor - dt);
            if (!detected || heldFor < .045f) return false;
            heldFor = 0;
            NextReady = moving;
            if (!moving)
            {
                stepBeganAt = now;
                hitAt = Time.unscaledTime;
            }
            return !moving;
        }

        public void SetRailMoving(bool moving)
        {
            if (railMoving == moving || !music || !music.clip) return;
            railMoving = moving;
            if (waitingMusic) waitingMusic.SetRiding(moving);
            if (!moving)
            {
                if(music.isPlaying)music.Pause();
                music.volume=0;
            }
            else if (musicStarted)
            {
                if (!music.isPlaying) music.UnPause();
            }
            else
            {
                music.volume = 0f;
                music.Play();
                musicStarted = true;
            }
        }

        public void ClearMatch()
        {
            stepBeganAt = Time.realtimeSinceStartup;
            NextReady = false;
            heldFor = 0f;
            SetRailMoving(false);
        }

        public void CompleteStep(bool continuing)
        {
            if (Playing) cueIndex = (cueIndex + 1) % chart.cues.Length;
            NextReady = false;
            heldFor = 0;
            if (continuing)
            {
                stepBeganAt = Time.realtimeSinceStartup;
                hitAt = Time.unscaledTime;
            }
            else
            {
                SetRailMoving(false);
                if(Playing)music.timeSamples=Mathf.Clamp(Mathf.RoundToInt(chart.cues[cueIndex].time*music.clip.frequency),0,music.clip.samples-1);
            }
        }

        void OnDestroy() => lane?.Dispose();

        void OnGUI()
        {
            if(!Playing || !controls || controls.Boarding || controls.AtWaterStation || BossBattle.Active)return;   // TDF: never over a fight
            float sidebar=controls.ControlsVisible ? Mathf.Min(350,Screen.width*.32f)+20 : 0;
            var safe=Screen.safeArea;
            var controlButton=new Rect(Mathf.Max(sidebar,safe.x)+5,Screen.height-safe.yMax+5,Mathf.Min(100,Screen.width*.095f),GestureBeatLane.Height*.8f);
            if(controls.showControls && GUI.Button(controlButton,new GUIContent("", "Ride controls (Tab)"),GUIStyle.none))controls.ToggleRidePanel();
            DrawOverlay(sidebar,ride.RhythmStepActive,controls);
        }

        int LiveInputMask(DigiPhantController controller)
        {
            if (!Keyboard) return controller.DetectedRhythmActions(Time.realtimeSinceStartup);
            int mask = 0;
            for (int action = 1; action < Keys.Length; action++)
                if (Keys[action] != KeyCode.None && Input.GetKey(Keys[action]))
                    mask |= 1 << (action - 1);
            return mask;
        }

        public void DrawOverlay(float controlsWidth,bool moving,DigiPhantController controller)
        {
            if(!Playing || lane==null || Event.current.type!=EventType.Repaint)return;
            float offset=moving?Mathf.Clamp(ride.RhythmRemaining,0,CueDuration)-CueDuration:0;
            lane.Begin(controlsWidth,BeatSeconds,offset,LiveInputMask(controller),controller.DiamondRide ? controller.DiamondRide.CollectorTurn : null);
            int index=cueIndex;
            for(int i=0;i<12;i++)
            {
                bool target=moving?i==1:i==0;
                if(!lane.DrawNote(chart.cues[index].action,offset,target,target && !moving,target && NextReady,Keyboard))break;
                int next=(index+1)%chart.cues.Length;
                offset+=(next==0?music.clip.length:chart.cues[next].time)-chart.cues[index].time;
                index=next;
            }
            lane.End(Time.unscaledTime-hitAt);
        }
    }
}
