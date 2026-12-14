using WinterFairyTale;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DigiPhant
{
    public enum SignalCombination { Sum, Average }
    [Serializable] public class MovementSource
    {
        [Range(1, 4)] public int performer = 1;
        public Movement movement;
        [Range(-2, 2)] public float weight = 1;
    }
    [Serializable] public class MovementDriver
    {
        public SignalCombination combination = SignalCombination.Average;
        public MovementSource[] sources = Array.Empty<MovementSource>();
        [Range(0, 3)] public float sensitivity = 1;
        [Range(0, .5f)] public float deadZone = .12f;
        public bool TryRead(DigiPhantController controller, float now, out float value)
        {
            value = 0;
            float totalWeight = 0;
            foreach (var source in sources)
            {
                if (source == null || Mathf.Abs(source.weight) < .0001f) continue;
                if (!controller.TryReadMovement(source.performer, source.movement, now, out float input)) return false;
                value += input * source.weight;
                totalWeight += Mathf.Abs(source.weight);
            }
            if (totalWeight == 0) return true; // An empty mapping leaves this channel at zero.
            if (combination == SignalCombination.Average) value /= totalWeight;
            value = Mathf.Clamp(value * sensitivity, -1, 1);
            value = Mathf.Abs(value) <= deadZone ? 0 : Mathf.Sign(value) * Mathf.InverseLerp(deadZone, 1, Mathf.Abs(value));
            return true;
        }
    }

    public class DigiPhantLocomotion : MonoBehaviour
    {
        public bool enableLocomotion = true;
        public Transform travelRoot;
        public Animator elephantAnimator;
        public Transform animationMotionRoot;
        public Camera followCamera;
        public bool followElephant = true;
        public DigiPhantCoasterRide coasterRide;
        public CoasterTrack railTrack;
        public BossDirector bossStations;
        [Min(0)] public float railStartDistance;
        [Min(0)] public float railClearance = .10f;
        [Min(.1f)] public float railPlaybackSpeed = 1f;
        [Min(.1f)] public float railCruiseSpeed = 4.7f;
        [Min(1f)] public float collectingCruiseSpeed = 5.5f;
        [Min(.1f)] public float railLiftSpeed = 2.2f;
        [Min(.1f)] public float railMaxSpeed = 18f;
        public Transform railCameraRearAnchor;
        [Min(0)] public float railCameraRearDistance;
        [Range(0, 89)] public float railCameraDownAngle;
        public bool railCameraFacesRiders;
        public bool enableRhythmRide;
        internal DigiPhantRhythmRide Rhythm { get; private set; }
        [Tooltip("Changes which small rider gestures play along the track.")]
        public int railGestureSeed = 4813;
        internal RideWaterShop Shop { get; private set; }
        internal float RailDistance => railDistance;
        public int RailPoseVersion { get; private set; }
        public Vector3 railCameraOffset = new Vector3(0, .30f, -2.45f);
        public bool UsesRail => railTrack && railTrack.points.Count >= 2 && railTrack.spacing > 0;
        public AnimationClip idle, walk, run, backward, turnLeft, turnRight, walkLeft, walkRight, runLeft, runRight;
        public MovementDriver forward = new MovementDriver { sources = new[] { new MovementSource { movement = Movement.LeftHandHeight } } };
        public MovementDriver steering = new MovementDriver { sources = new[] { new MovementSource { movement = Movement.Lean } } };
        [Min(.01f)] public float walkSpeed = 1.8f;
        [Min(.01f)] public float runSpeed = 4.5f;
        [Min(.01f)] public float backwardSpeed = 1.2f;
        [Min(0)] public float turnDegreesPerSecond = 60;
        [Range(.2f, .95f)] public float runThreshold = .65f;
        [Min(.01f)] public float animationBlendSeconds = .25f;
        [Range(0, 20)] public float inputSmoothing = 6;
        [Tooltip("Maximum travel distance from the starting point, in Unity units. Zero disables the limit.")]
        [Min(0)] public float stageRadius = 15;
        [Range(-1, 1)] public float testForward;
        [Range(-1, 1)] public float testSteering;
        public string CurrentAction { get; private set; } = "Idle";
        public float CurrentSpeed { get; private set; }
        public bool HasDeparted { get; private set; }
        public bool AnimationActive => graph.IsValid();
        DigiPhantController controller;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] playables;
        AnimationClip[] clips;
        readonly string[] actions = { "Idle", "Walk", "Run", "Backward", "Turn left", "Turn right", "Walk left", "Walk right", "Run left", "Run right" };
        readonly Dictionary<Transform, Pose> restPose = new Dictionary<Transform, Pose>();
        Vector3 startPosition, cameraOffset, cameraStart, motionPosition;
        Quaternion startRotation, motionRotation, cameraStartRotation;
        Transform railCameraHead;
        bool initialised;
        bool previousAnimatorEnabled, previousRootMotion;
        AnimatorCullingMode previousCulling;
        RuntimeAnimatorController previousController;
        float throttle, turn, cycle, railDistance;
        int railTripDirection;
        float rhythmStepRemaining;
        readonly List<(float start, float end, float baseHeight, float entryEnergy)> inversionProfiles = new();
        bool inversionCommitted;
        const float InversionLead = 28f;
        const float InversionRunout = 12f;
        internal ElephantBoarding departure;
        internal float PassengerMotionWeight => Boarding ? 0f : Shop ? Shop.PassengerMotionWeight : 1f;
        internal bool Boarding => (departure && !departure.Complete) || WinterFairyTale.WFT_CutscenePlayer.ForestBoarding;
        internal float RhythmRemaining => rhythmStepRemaining;
        internal bool RhythmStepActive => rhythmStepRemaining > 0;
        internal bool ManualRailDrive { get; private set; }

        void OnEnable()
        {
            controller = GetComponent<DigiPhantController>();
            if (enableRhythmRide && Application.isPlaying)
            {
                Rhythm = GetComponent<DigiPhantRhythmRide>();
                if (!Rhythm) Rhythm = gameObject.AddComponent<DigiPhantRhythmRide>();
            }
        }
        public bool Initialise()
        {
            if (initialised) return true;
            if (!travelRoot || !elephantAnimator || !animationMotionRoot || !idle || !walk || !run || !backward || !turnLeft || !turnRight)
            { CurrentAction = "Locomotion setup incomplete"; return false; }
            controller = GetComponent<DigiPhantController>();
            if (UsesRail)
            {
                railDistance = railTrack.ConstrainDistance(railStartDistance);
                PlaceOnRail();
                BuildInversionProfiles();
                if (Shop) Shop.ResetStops(railDistance);
                else if (Application.isPlaying && bossStations)
                {
                    Shop = gameObject.AddComponent<RideWaterShop>();
                    Shop.BindShowcase(this);
                    if (!GetComponent<ShowcaseRoadDiamonds>()) gameObject.AddComponent<ShowcaseRoadDiamonds>();
                    foreach (var root in gameObject.scene.GetRootGameObjects())
                        if (root.name == "RRM_WaterVendingMachines")
                        {
                            root.SetActive(false);
                            break;
                        }
                }
            }
            startPosition = travelRoot.position;
            startRotation = travelRoot.rotation;
            if (followCamera)
            {
                normalFieldOfView = followCamera.fieldOfView;
                normalNearClip = followCamera.nearClipPlane;
                cameraStart = followCamera.transform.position;
                cameraStartRotation = followCamera.transform.rotation;
                cameraOffset = cameraStart - startPosition;
            }
            motionPosition = animationMotionRoot.localPosition;
            motionRotation = animationMotionRoot.localRotation;
            foreach (var bone in elephantAnimator.GetComponentsInChildren<Transform>())
            {
                restPose[bone] = new Pose(bone.localPosition, bone.localRotation);
                if (bone.name == "elephant_Head_bone") railCameraHead = bone;
            }
            initialised = true;
            return true;
        }
        bool StartAnimation()
        {
            if (graph.IsValid()) return true;
            if (!Initialise()) return false;
            previousAnimatorEnabled = elephantAnimator.enabled;
            previousRootMotion = elephantAnimator.applyRootMotion;
            previousCulling = elephantAnimator.cullingMode;
            previousController = elephantAnimator.runtimeAnimatorController;
            elephantAnimator.runtimeAnimatorController = null;
            elephantAnimator.applyRootMotion = false;
            elephantAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            elephantAnimator.enabled = true;
            graph = PlayableGraph.Create("DigiPhant locomotion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            clips = new[] { idle, walk, run, backward, turnLeft, turnRight, walkLeft ? walkLeft : walk,
                walkRight ? walkRight : walk, runLeft ? runLeft : run, runRight ? runRight : run };
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            playables = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                playables[i] = AnimationClipPlayable.Create(graph, clips[i]);
                playables[i].SetApplyFootIK(false);
                graph.Connect(playables[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == 0 ? 1 : 0);
            }
            var output = AnimationPlayableOutput.Create(graph, "Elephant gait", elephantAnimator);
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }
        public bool InputsVisible(float now)
        {
            if (!enableLocomotion) return true;
            if (controller == null) controller = GetComponent<DigiPhantController>();
            return InputsVisible(forward, now) && (UsesRail || InputsVisible(steering, now));
        }
        bool InputsVisible(MovementDriver driver, float now)
        {
            foreach (var source in driver.sources)
                if (source != null && Mathf.Abs(source.weight) > .0001f &&
                    !controller.IsMovementVisible(source.performer, source.movement, now)) return false;
            return true;
        }
        public void ClampPerformers(int count)
        {
            foreach (var driver in new[] { forward, steering })
                foreach (var source in driver.sources)
                    if (source != null) source.performer = Mathf.Clamp(source.performer, 1, count);
            StopMotion();
        }
        public void StartRailTrip(bool reverse = false)
        {
            if (!UsesRail || !enableLocomotion || Rhythm) return;
            testForward = 0;
            railTripDirection = reverse ? -1 : 1;
            HasDeparted = true;
        }
        internal void StartManualRailDrive()
        {
            if (Boarding || !UsesRail || !enableLocomotion || !Rhythm) return;
            Rhythm.StopRound();
            StopMotion();
            ManualRailDrive = true;
        }

        // Real-time deceleration; rail simulation time runs faster during playback.
        [Min(.1f)] public float railBrakeDeceleration = 2.4f;
        bool requestedBrake;
        public void RequestRailStop()
        {
            if (!UsesRail) { StopMotion(); return; }
            ManualRailDrive = false;
            railTripDirection = 0;
            rhythmStepRemaining = 0;
            testForward = 0;
            requestedBrake = true;
        }

        internal void ParkRhythmAtShop()
        {
            if (!Rhythm || !Rhythm.Playing) return;
            float remaining=rhythmStepRemaining;
            StopMotion();
            Rhythm.WaitForBoarding(remaining);
        }

        public void StopMotion()
        {
            requestedBrake = false;
            inversionCommitted = false;
            railTripDirection = 0;
            ManualRailDrive = false;
            rhythmStepRemaining = 0;
            if (Rhythm) Rhythm.ClearMatch();
            testForward = testSteering = throttle = turn = CurrentSpeed = 0;
            CurrentAction = "Idle";
        }
        public bool Evaluate(float now, float dt)
        {
            bool seated = coasterRide && coasterRide.isActiveAndEnabled;
            if (!enableLocomotion && !seated) { StopAnimation(); return false; }
            if (!StartAnimation()) return false;
            if (Boarding) return true;
            dt = Mathf.Clamp(dt, 0, .1f);
            bool onRail = UsesRail;
            float inputDt = dt;
            if (onRail) dt *= railPlaybackSpeed;
            float desiredForward = testForward, desiredTurn = onRail ? 0 : testSteering;
            bool valid = true;
            if (controller.inputMode == InputMode.Camera)
            {
                bool moving = forward.TryRead(controller, now, out desiredForward);
                bool turning = onRail || steering.TryRead(controller, now, out desiredTurn);
                valid = moving && turning;
            }
            bool stationMove = onRail && Shop && Shop.HandlingStop;
            bool beatDriving=onRail && Rhythm && Rhythm.Playing && !stationMove && !ManualRailDrive;
            if (stationMove)
            {
                desiredForward = Shop.Transferring ? 1 : 0;
                valid = true;
            }
            else if (onRail && Rhythm)
            {
                if (!RhythmStepActive && !requestedBrake) rhythmStepRemaining=Rhythm.ResumeAfterStation();
                if (!requestedBrake && !ManualRailDrive && Rhythm.TryMatch(controller, now, inputDt, RhythmStepActive))
                {
                    rhythmStepRemaining = Rhythm.TakeStepDuration();
                    if (!RhythmStepActive) Rhythm.ClearMatch();
                }
                desiredForward = ManualRailDrive || RhythmStepActive ? 1f : 0f;
                valid = true;
            }
            else if (onRail)
            {
                if (Application.isPlaying)
                {
                    if (Input.GetKeyDown(KeyCode.UpArrow)) StartRailTrip();
                    if (Input.GetKeyDown(KeyCode.DownArrow)) StartRailTrip(reverse: true);
                    if (Input.GetKeyDown(KeyCode.Space))
                    {
                        RequestRailStop();
                        desiredForward = 0;
                    }
                }
                if (railTripDirection != 0)
                {
                    desiredForward = railTripDirection;
                    valid = true;
                }
            }
            // Free driving uses held keys. Either keyboard mode can operate without camera tracking.
            else if (seated && Application.isPlaying)
            {
                bool up = Input.GetKey(KeyCode.UpArrow);
                bool down = Input.GetKey(KeyCode.DownArrow);
                bool left = Input.GetKey(KeyCode.LeftArrow);
                bool right = Input.GetKey(KeyCode.RightArrow);
                if (up || down || left || right)
                {
                    desiredForward = (up ? runThreshold : 0f) - (down ? runThreshold : 0f);
                    desiredTurn = (right ? 1f : 0f) - (left ? 1f : 0f);
                    valid = true;
                }
            }
            if (!valid || !enableLocomotion) { throttle = turn = 0; }
            else
            {
                float blend = inputSmoothing <= 0 ? 1 : 1 - Mathf.Exp(-inputSmoothing * dt);
                throttle = Mathf.Lerp(throttle, Mathf.Clamp(desiredForward, -1, 1), blend);
                turn = Mathf.Lerp(turn, Mathf.Clamp(desiredTurn, -1, 1), blend);
            }
            if (Mathf.Abs(throttle) < .015f) throttle = 0;
            if (Mathf.Abs(turn) < .015f) turn = 0;
            bool running = throttle > runThreshold;
            if (onRail)
            {
                bool inInversion = TryInversionSpeed(out float inversionSpeed);
                inversionCommitted = inInversion && (!beatDriving || RhythmStepActive) && (inversionCommitted || (throttle > 0 && !requestedBrake));
                if (requestedBrake) throttle = 0;
                if (inversionCommitted)
                    CurrentSpeed = inversionSpeed;
                else
                    UpdateRailSpeed(dt);
                if (requestedBrake && CurrentSpeed == 0) requestedBrake = false;
                if (controller.Collecting && !inversionCommitted) {
                    float grade = Mathf.Clamp(travelRoot.forward.y, -.55f, .55f);
                    float cruise = collectingCruiseSpeed * (1f - .68f * grade);
                    CurrentSpeed = Mathf.Min(CurrentSpeed, cruise / railPlaybackSpeed);
                }
                if(beatDriving && !RhythmStepActive) CurrentSpeed=0;
                if (stationMove) CurrentSpeed = Shop.Transferring ? Mathf.Clamp(CurrentSpeed, 0f, 2.6f / railPlaybackSpeed) : 0f;
                if (CurrentSpeed > 0)
                {
                    float stop = railTrack.closedLoop ? float.PositiveInfinity : railTrack.SampledLength;
                    if (bossStations)
                    {
                        stop = Mathf.Min(stop, bossStations.NextStop(railDistance));
                        CurrentSpeed = Mathf.Min(CurrentSpeed, bossStations.ForestApproachSpeedLimit(railDistance) / railPlaybackSpeed);
                    }

                    if (Shop) stop = Mathf.Min(stop, Shop.NextLimit);
                    float remaining = Mathf.Max(0, stop - railDistance);
                    float speedCap = Mathf.Sqrt(2 * railBrakeDeceleration * remaining) / railPlaybackSpeed;
                    if (beatDriving && RhythmStepActive && !Rhythm.NextReady)
                        speedCap = Mathf.Min(speedCap, (railBrakeDeceleration + 1.8f) * rhythmStepRemaining / railPlaybackSpeed);
                    CurrentSpeed = Mathf.Min(CurrentSpeed, speedCap);
                }
            }
            else CurrentSpeed = throttle < 0 ? throttle * backwardSpeed : throttle <= runThreshold
                ? throttle / runThreshold * walkSpeed : Mathf.Lerp(walkSpeed, runSpeed, Mathf.InverseLerp(runThreshold, 1, throttle));
            int action = throttle < 0 ? 3 : throttle > 0 ? (running ? 2 : 1) : turn < 0 ? 4 : turn > 0 ? 5 : 0;
            if (throttle > 0 && Mathf.Abs(turn) > .15f) action = running ? (turn < 0 ? 8 : 9) : (turn < 0 ? 6 : 7);
            CurrentAction = actions[action];
            float animationRate = action == 0 ? 1 : throttle != 0
                ? Mathf.Max(.15f, Mathf.Abs(CurrentSpeed) / (throttle < 0 ? backwardSpeed : running ? runSpeed : walkSpeed))
                : Mathf.Max(.15f, Mathf.Abs(turn) * turnDegreesPerSecond / 18.75f);
            cycle += dt * animationRate / Mathf.Max(.01f, clips[action].length);
            cycle = Mathf.Repeat(cycle, 1);
            float weightBlend = 1 - Mathf.Exp(-dt / Mathf.Max(.01f, animationBlendSeconds));
            for (int i = 0; i < clips.Length; i++)
            {
                float weight = seated
                    ? (i == 0 ? 1 : 0)
                    : Mathf.Lerp(mixer.GetInputWeight(i), i == action ? 1 : 0, weightBlend);
                mixer.SetInputWeight(i, weight);
                playables[i].SetTime(seated ? 0 : cycle * clips[i].length);
            }
            graph.Evaluate(0);
            // The travel parent alone owns world movement. Remove exported motion-node drift.
            animationMotionRoot.localPosition = motionPosition;
            animationMotionRoot.localRotation = motionRotation;
            if (seated) coasterRide.Pose(animationMotionRoot, travelRoot);
            if (onRail)
            {
                HasDeparted |= Mathf.Abs(CurrentSpeed) > .01f;
                float requested = railDistance + CurrentSpeed * dt;
                if (bossStations && requested > railDistance)
                {
                    float stop = bossStations.NextStop(railDistance);
                    if (requested >= stop) { requested = stop; CurrentSpeed = 0; }
                }
                if (Shop && requested > railDistance) requested = Mathf.Min(requested, Shop.NextLimit);
                float previousDistance = railDistance;
                float firstStop = !railTrack.closedLoop && railTrack.stationStart>0 ? railStartDistance : 0;
                railDistance = railTrack.ConstrainDistance(Mathf.Max(firstStop,requested));
                bool advanced = railDistance > previousDistance;
                // Count time only while the soundtrack is advancing with the train.
                if (beatDriving && RhythmStepActive && (advanced || Rhythm.SecondsToNextCue<.035f))
                {
                    rhythmStepRemaining=Rhythm.SecondsToNextCue;
                    if (rhythmStepRemaining <= .0001f)
                    {
                        bool continuing = Rhythm.NextReady && railDistance < railTrack.SampledLength;
                        Rhythm.CompleteStep(continuing);
                        if (continuing) rhythmStepRemaining = Rhythm.CueDuration;
                        else StopMotion();
                    }
                }
                if (bossStations)
                {
                    bossStations.ReportTrainS(railDistance, inputDt);
                    if (!controller.Collecting && railDistance != previousDistance)
                        DiamondCollection.CollectAlongTrack(previousDistance, railDistance);
                }
                bool atTrackEnd = !railTrack.closedLoop && (requested < firstStop || requested >= railTrack.SampledLength);
                if (atTrackEnd)
                {
                    StopMotion();
                    CurrentAction = "End of track";
                    if (Rhythm) Rhythm.StopRound();
                }
                PlaceOnRail();
                if (Shop && !Shop.TryBeginShowcaseEncounter(previousDistance, railDistance))
                    Shop.Arrive(previousDistance, railDistance);
                UpdateRailCamera();
                if (Rhythm)
                {
                    bool driving = (ManualRailDrive || (Rhythm.Playing && RhythmStepActive)) && !(Shop && Shop.HandlingStop);
                    Rhythm.SetRailMoving(driving && (advanced || (RhythmStepActive && rhythmStepRemaining<.035f)) && !atTrackEnd);
                }
                return true;
            }
            travelRoot.Rotate(Vector3.up, turn * turnDegreesPerSecond * dt, Space.World);
            Vector3 destination = travelRoot.position + travelRoot.forward * CurrentSpeed * dt;
            if (stageRadius > 0)
            {
                Vector3 offset = destination - startPosition;
                offset.y = 0;
                if (offset.magnitude > stageRadius)
                {
                    destination = startPosition + Vector3.ClampMagnitude(offset, stageRadius);
                    CurrentAction += " · stage edge";
                }
            }
            destination.y = startPosition.y;
            travelRoot.position = destination;
            if (followElephant && followCamera) followCamera.transform.position = destination + cameraOffset;
            return true;
        }
        void BuildInversionProfiles()
        {
            inversionProfiles.Clear();
            foreach (var section in railTrack.sections)
            {
                if (section.kind != "loop") continue;
                railTrack.Evaluate(section.start, out var entry, out _);
                float energy = 0;
                for (float s = section.start; s <= section.end; s += railTrack.spacing)
                {
                    railTrack.Evaluate(s, out var point, out var frame);
                    Vector3 normal = frame * Vector3.up;
                    railTrack.Evaluate(s - 1.5f, out _, out var before);
                    railTrack.Evaluate(s + 1.5f, out _, out var after);
                    float curvature = Vector3.Dot((after * Vector3.forward - before * Vector3.forward) / 3f, normal);
                    float needed = normal.y < 0 && curvature > .01f
                        ? (.18f - normal.y) * 9.81f / curvature : 0;
                    energy = Mathf.Max(energy, needed + 2f * (9.81f * (point.y-entry.y) + .16f * (s-section.start)));
                }
                inversionProfiles.Add((section.start, section.end, entry.y, energy));
            }
        }

        bool TryInversionSpeed(out float speed)
        {
            foreach (var profile in inversionProfiles)
            {
                if (railDistance < profile.start-InversionLead || railDistance >= profile.end+InversionRunout) continue;
                railTrack.Evaluate(railDistance, out var point, out _);
                float distance = railDistance-profile.start;
                float physicalEnergy = profile.entryEnergy - 2f * (9.81f * (point.y-profile.baseHeight) + .16f * distance);
                // Present the energy-based speed in slow motion so the playable gestures and camera stay readable.
                float rideSpeedSquared = Mathf.Max(4f, physicalEnergy) * .25f;
                float blend = railDistance < profile.start
                    ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-InversionLead, 0, distance))
                    : 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(profile.end, profile.end+InversionRunout, railDistance));
                speed = Mathf.Sqrt(Mathf.Lerp(collectingCruiseSpeed * collectingCruiseSpeed, rideSpeedSquared, blend)) / railPlaybackSpeed;
                return true;
            }
            speed = 0;
            return false;
        }

        void UpdateRailSpeed(float dt)
        {
            float brake = railBrakeDeceleration / (railPlaybackSpeed * railPlaybackSpeed);
            if (throttle == 0 || CurrentSpeed * throttle < 0)
            {
                CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, 0, brake * dt);
                return;
            }

            float direction = Mathf.Sign(throttle);
            float speed = Mathf.Abs(CurrentSpeed);
            float grade = travelRoot.forward.y * direction;
            float motorTarget = Mathf.Lerp(railCruiseSpeed, railLiftSpeed, Mathf.InverseLerp(.02f, .25f, grade))
                * Mathf.Abs(throttle);
            float gravity = -9.81f * grade;
            float rollingResistance = .24f + .025f * speed * speed;
            float motor = speed < motorTarget ? Mathf.Min(6f, Mathf.Max(0, rollingResistance - gravity) +
                2.4f * (motorTarget - speed)) : 0;
            float next = Mathf.Clamp(speed + (gravity + motor - rollingResistance) * dt, 0, railMaxSpeed);

            // A lift can pull from rest on a steep grade that normal traction cannot climb.
            if (grade > .02f && next < motorTarget)
                next = Mathf.Min(motorTarget, Mathf.Max(next, speed + 1.15f * dt));
            CurrentSpeed = direction * next;
        }

        internal bool CollectionCamera;
        float normalFieldOfView, normalNearClip;

        void FollowLastCoach()
        {
            var rear = rearCoaches[rearCoaches.Count-1];
            float rearS = railDistance + rear.offset;
            const float setback = 3.35f;
            float lensS = rearS - setback;
            bool startStation = !railTrack.closedLoop && bossStations && railTrack.stationEnd > 0;
            // At the start the full setback puts the lens back beside the villa wall (about 1 m away, a third
            // of the picture). Until the train has pulled clear, hold the lens no further back than the station
            // start, and never closer than 1.2 m behind the last coach.
            if (startStation && railTrack.stationStart > 0)
                lensS = Mathf.Max(lensS, Mathf.Min(rearS - 1.2f, railTrack.stationStart + .2f));
            float sampleS = startStation ? Mathf.Max(.35f, lensS) : lensS;
            // Sample behind the train on the rail. Extending the car-to-car chord cuts
            // across the inside of a tight loop and can cross another part of the track.
            railTrack.Evaluate(sampleS, out var guide, out var heading);
            Vector3 back = rear.pivot.position;
            Vector3 up = heading * Vector3.up;
            Vector3 lens = guide + up * (railClearance + 1.70f);
            Vector3 tangent = heading * Vector3.forward;
            float bend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.995f, .86f,
                Vector3.Dot(tangent, travelRoot.forward)));
            Vector3 target = Vector3.Lerp(back, travelRoot.position, Mathf.Lerp(.55f, .45f, bend))
                + up * Mathf.Lerp(1.05f, .52f, bend);
            Vector3 aim = (target - lens).normalized;
            // Transport the lens frame onto the sightline without rebuilding the roll from world up.
            Quaternion rotation = Quaternion.FromToRotation(tangent, aim) * heading;
            // Keep the same lens through the doorway and between diamond groups.
            float tan = Mathf.Max(.62f, .70f / Mathf.Max(.5f, followCamera.aspect));
            followCamera.fieldOfView = 2f * Mathf.Atan(tan) * Mathf.Rad2Deg;
            followCamera.nearClipPlane = Mathf.Min(.08f, normalNearClip);
            followCamera.transform.SetPositionAndRotation(lens, rotation);
        }

        bool mineBoardingFramed;
        Vector3 mineBoardingLens;
        Quaternion mineBoardingRotation;
        float mineBoardingFov;
        static readonly Vector3[] MineBoardingOffsets =
        {
            new(2.75f, 3.05f, 4.15f), new(-2.75f, 3.05f, 4.15f),
            new(2.15f, 2.75f, 3.6f), new(-2.15f, 2.75f, 3.6f),
            new(1.45f, 2.30f, 3.1f), new(-1.45f, 2.30f, 3.1f),
            new(1.15f, 2.00f, 2.7f), new(-1.15f, 2.00f, 2.7f)
        };
        readonly RaycastHit[] mineCameraHits = new RaycastHit[24];

        void FrameMineBoarding()
        {
            if (!mineBoardingFramed)
            {
                Vector3 front = travelRoot.position + Vector3.up * 1.4f;
                Vector3 middle = rearCoaches[0].pivot.position + Vector3.up * 1.75f;
                Vector3 rear = rearCoaches[rearCoaches.Count - 1].pivot.position + Vector3.up * .9f;
                Vector3 target = Vector3.Lerp(front, middle, .77f) - Vector3.up * .24f;
                float best = -1f;
                foreach (Vector3 offset in MineBoardingOffsets)
                {
                    Vector3 lens = travelRoot.TransformPoint(offset);
                    Quaternion rotation = Quaternion.LookRotation(target - lens, Vector3.up);
                    float score = (MineSightClear(lens, front) ? 4 : 0)
                        + (MineSightClear(lens, middle) ? 3 : 0)
                        + (MineSightClear(lens, rear) ? 2 : 0);
                    if (score <= best) continue;
                    best = score;
                    mineBoardingLens = lens;
                    mineBoardingRotation = rotation;
                    Vector3 rearLocal = Quaternion.Inverse(rotation) * (rear - lens);
                    float tan = Mathf.Abs(rearLocal.x) / (Mathf.Max(1f, rearLocal.z) * followCamera.aspect);
                    mineBoardingFov = Mathf.Clamp(Mathf.Atan(tan * 1.4f) * 2f * Mathf.Rad2Deg, 66f, 76f);
                }
                mineBoardingFramed = true;
            }

            followCamera.nearClipPlane = .08f;
            followCamera.fieldOfView = mineBoardingFov;
            followCamera.transform.SetPositionAndRotation(mineBoardingLens, mineBoardingRotation);
        }

        bool MineSightClear(Vector3 lens, Vector3 target)
        {
            Vector3 ray = target - lens;
            int count = Physics.SphereCastNonAlloc(lens, .12f, ray.normalized, mineCameraHits,
                ray.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!mineCameraHits[i].transform.IsChildOf(travelRoot)) return false;
            return true;
        }

        public void UpdateRailCamera()
        {
            if (!followElephant || !followCamera) return;
            if (Shop && Shop.UseMineBoardingCamera && rearCoaches.Count > 0)
            {
                FrameMineBoarding();
                return;
            }
            mineBoardingFramed = false;
            SetNormalRailCamera();
            if (Shop) Shop.FrameCamera(followCamera);
        }

        void SetNormalRailCamera()
        {
            if (normalFieldOfView > 0)
            {
                followCamera.fieldOfView = normalFieldOfView;
                followCamera.nearClipPlane = normalNearClip;
            }
            Vector3 anchor = railCameraHead ? railCameraHead.position : travelRoot.position;
            if ((CollectionCamera || !railCameraFacesRiders) && rearCoaches.Count > 0)
            {
                FollowLastCoach();
                return;
            }
            if (railCameraFacesRiders)
            {
                // Use rail coordinates so the view stays in front through banks and inversions.
                Vector3 rowTwo = rearCoaches.Count > 0 && rearCoaches[0].pivot
                    ? rearCoaches[0].pivot.position : anchor - 2f * travelRoot.forward;
                Vector3 target = Vector3.Lerp(anchor, rowTwo + 1.35f * travelRoot.up, .45f);
                Vector3 frontOffset = new Vector3(2.4f, 1.35f, 5.6f);
                if (bossStations && railTrack.stationEnd > 0)
                {
                    // Inside the villa, keep the lens below the landing and inside the doorway.
                    float outside = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(
                        railTrack.stationEnd, railTrack.stationEnd + 8f, railDistance));
                    frontOffset = Vector3.Lerp(new Vector3(.65f, -.4f, 3.4f), frontOffset, outside);
                }
                Vector3 front = anchor + travelRoot.rotation * frontOffset;
                followCamera.transform.SetPositionAndRotation(front,
                    Quaternion.LookRotation(target - front, travelRoot.up));
                return;
            }
            Vector3 position = anchor + travelRoot.rotation * railCameraOffset;
            if (railCameraRearAnchor)
            {
                Vector3 rear = railCameraRearAnchor.position;
                // Use the rear of the car for framing while retaining the head-relative height.
                position = rear + Vector3.Project(position - rear, travelRoot.up)
                    - travelRoot.forward * railCameraRearDistance;
            }
            Quaternion rotation = travelRoot.rotation * Quaternion.Euler(railCameraDownAngle, 0, 0);
            followCamera.transform.SetPositionAndRotation(position, rotation);
        }

        readonly List<(Transform pivot, float offset, Quaternion orientation, Vector3 localPosition, Quaternion localRotation)> rearCoaches = new();
        bool rearCoachesResolved;

#if UNITY_EDITOR
        internal void ParkForShopPractice(float station)
        {
            railDistance = station;
            PlaceOnRail();
            UpdateRailCamera();
        }
#endif
        float? parkedForestDistance;
        internal void ParkForestCoaches(float? distance)
        {
            parkedForestDistance = distance;
            PlaceOnRail();
        }

        void PlaceOnRail()
        {
            float trainDistance = parkedForestDistance ?? railDistance;
            railTrack.Evaluate(trainDistance, out Vector3 center, out Quaternion heading);
            travelRoot.SetPositionAndRotation(center + heading * Vector3.up * railClearance, heading);
            if (!rearCoachesResolved)
            {
                rearCoachesResolved = true;
                Transform train = travelRoot.Find("Winter Circus Train");
                if (train)
                {
                    for (int row = 2; row <= 4; row++)
                    {
                        Transform pivot = train.Find($"Coach {row} Track Pivot");
                        if (pivot)
                            rearCoaches.Add((pivot, Vector3.Dot(pivot.position - travelRoot.position, heading * Vector3.forward),
                                Quaternion.Inverse(heading) * pivot.rotation, pivot.localPosition, pivot.localRotation));
                    }
                }
            }

            foreach (var (pivot, offset, orientation, _, _) in rearCoaches)
            {
                if (!pivot) continue;
                float requested = trainDistance + offset;
                float sample = railTrack.ConstrainDistance(requested);
                railTrack.Evaluate(sample, out Vector3 coachCenter, out Quaternion coachHeading);
                float remainder = railTrack.closedLoop ? 0 : requested - sample;
                pivot.SetPositionAndRotation(
                    coachCenter + coachHeading * new Vector3(0, railClearance, remainder), coachHeading * orientation);
            }
        }
        public void ResetPosition()
        {
            parkedForestDistance = null;
            if (Boarding || !Initialise()) return;
            StopMotion();
            HasDeparted = false;
            RailPoseVersion++;
            if (UsesRail)
            {
                if (Rhythm) Rhythm.StopRound();
                if (bossStations)
                {
                    bossStations.ResetAll(departure && departure.Complete ? departure.Passenger : null);
                    GetComponent<ShowcaseRoadDiamonds>()?.Clear();
                    DiamondCollection.ResetAll();
                }
                railDistance = railTrack.ConstrainDistance(railStartDistance);
                if (Shop) Shop.ResetStops(railDistance);
                if (bossStations) bossStations.ReportTrainS(railDistance, 0);
                PlaceOnRail();
                UpdateRailCamera();
            }
            else
            {
                travelRoot.SetPositionAndRotation(startPosition, startRotation);
                if (followCamera) followCamera.transform.position = cameraStart;
            }
            controller.InvalidateCalibration();
        }
        public void StopAnimation()
        {
            if (!graph.IsValid()) return;
            graph.Destroy();
            if (elephantAnimator)
            {
                elephantAnimator.runtimeAnimatorController = previousController;
                elephantAnimator.applyRootMotion = previousRootMotion;
                elephantAnimator.cullingMode = previousCulling;
                elephantAnimator.enabled = previousAnimatorEnabled;
            }
            foreach (var pair in restPose)
                if (pair.Key) { pair.Key.localPosition = pair.Value.position; pair.Key.localRotation = pair.Value.rotation; }
            StopMotion();
        }
        void OnDisable()
        {
            if (Rhythm) Rhythm.StopRound();
            StopAnimation();
            if (initialised)
            {
                if (travelRoot) travelRoot.SetPositionAndRotation(startPosition, startRotation);
                if (followCamera)
                {
                    followCamera.transform.SetPositionAndRotation(cameraStart, cameraStartRotation);
                    followCamera.fieldOfView = normalFieldOfView;
                    followCamera.nearClipPlane = normalNearClip;
                }
            }
            foreach (var coach in rearCoaches)
            {
                if (coach.pivot)
                    coach.pivot.SetLocalPositionAndRotation(coach.localPosition, coach.localRotation);
            }
            rearCoaches.Clear();
            rearCoachesResolved = false;
            HasDeparted = false;
            RailPoseVersion++;
            initialised = false;
            restPose.Clear();
        }
        public void DrawControls(float width)
        {
            var label = new GUIStyle(GUI.skin.label) { wordWrap = true };
            bool selected = GUILayout.Toggle(enableLocomotion, "Enable locomotion");
            if (selected != enableLocomotion) { enableLocomotion = selected; StopMotion(); }
            if (!enableLocomotion) return;
            GUILayout.Label(CurrentAction + " | " + Mathf.Abs(CurrentSpeed).ToString("0.0") + " units/s", label, GUILayout.Width(width));
            if (controller.inputMode == InputMode.TestSliders)
            {
                GUILayout.Label("Travel: backward / stop / forward", label, GUILayout.Width(width));
                testForward = GUILayout.HorizontalSlider(testForward, -1, 1);
                if (!UsesRail)
                {
                    GUILayout.Label("Turn: left / straight / right", label, GUILayout.Width(width));
                    testSteering = GUILayout.HorizontalSlider(testSteering, -1, 1);
                }
                if (GUILayout.Button("Stop moving")) RequestRailStop();
            }
            else GUILayout.Label(UsesRail ? "Forward and reverse use the movement mapping in the Inspector."
                : "Speed and steering use the movement mappings in the Inspector.", label, GUILayout.Width(width));
            if (GUILayout.Button("Return to starting position")) ResetPosition();
            GUILayout.Space(8);
        }
    }
}
