using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace DigiPhant
{
    public enum Movement { LeftHandHeight, RightHandHeight, LeftFootLift, RightFootLift, Lean, ArmSpread }
    public enum InputMode { TestSliders, Camera }

    [Serializable] public class PerformerFrame
    {
        public int slot;
        public float[] values;
        public float[] confidence;
    }
    [Serializable] public class GiraffePalm { public int slot; public float x, y; }
    [Serializable] public class PoseFrame
    {
        public int version;
        public int performerCount;
        public bool upperBodyOnly;
        public int roleSession, boundRoles, bindAck, soloRole, captureWidth, captureHeight, visiblePeople, waveProgress;
        public bool waveWristVisible, waveConflict;
        public string handStage;
        public int rawHands;
        public GiraffePalm[] giraffePalms;
        public int bossFists, bossVisible;
        public int bossPoses = -1;
        public int rhythmMask, okRoles, gestureHandsVisible;
        public int[] shelfDigits;
        public float[] claimProgress;
        public bool rhythmHandVisible;
        public PerformerFrame[] people;
    }
    [Serializable] public class BoneControl
    {
        public string label;
        [Range(1, DigiPhantController.MaxPlayers)] public int performer = 1;
        public Movement movement;
        public Transform[] bones;
        [Tooltip("Rotation axis in each bone's local coordinates.")]
        public Vector3 localAxis = Vector3.forward;
        [Tooltip("Maximum rotation per bone for an input of 1. Negative values invert direction.")]
        public float degrees = 20;
        [Range(0, 3)] public float sensitivity = 1;
        [Range(0, 20)] public float smoothing = 8;
        [Range(-1, 1)] public float testValue;
        [Tooltip("How much of this gesture is added over locomotion animation. Zero lets the animation own this joint.")]
        [Range(0, 1)] public float locomotionWeight = 1;
        [NonSerialized] public float current;
    }

    public class DigiPhantController : MonoBehaviour
    {
        public const int MaxPlayers = 3;
        public InputMode inputMode = InputMode.TestSliders;
        [HideInInspector] public int performerCount = 3;
        public bool upperBodyOnly;
        public BoneControl[] controls = Array.Empty<BoneControl>();
        [Tooltip("Local camera bridge port. Change outside Play mode.")]
        public int port = 5055;
        [Range(0, 1)] public float minimumConfidence = .5f;
        [Min(.1f)] public float trackingTimeout = .5f;
        [SerializeField] GiraffeSeatedIdle giraffeIdle;
        [SerializeField] GiraffeSeatedIdle shortFaceIdle;
        public bool showControls = true;
        public bool showCameraPreview = true;
        public bool mirrorPreview = true;
        public string Status { get; private set; } = "Test sliders ready";
        public int ReceivedFrames { get; private set; }
        public bool IsCalibrated { get; private set; }
        float calibrationDeadline = -1;
        public bool CalibrationPending => calibrationDeadline >= 0;
        readonly float[,] values = new float[MaxPlayers, 6];
        readonly float[,] confidence = new float[MaxPlayers, 6];
        readonly float[,] neutral = new float[MaxPlayers, 6];
        readonly float[] lastSeen = { -1000, -1000, -1000 };
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        UdpClient socket;
        internal GiraffeDiamondRide DiamondRide { get; private set; }
        internal bool Boarding => GetComponent<DigiPhantLocomotion>() is { Boarding: true };
        internal bool AtWaterStation => GetComponent<DigiPhantLocomotion>() is { Shop: { HandlingStop: true } };
        internal bool Collecting => DiamondRide && DiamondRide.Playing;
        readonly Vector2[] palmDirections = new Vector2[2];
        readonly float[] lastPalmAt = { float.NegativeInfinity, float.NegativeInfinity };
        internal Vector2 Palm(int slot) => Time.realtimeSinceStartup - lastPalmAt[slot] <= .40f
            ? palmDirections[slot] : Vector2.zero;
        internal bool FreshPalm(int slot) => Time.realtimeSinceStartup - lastPalmAt[slot] <= .35f;
        int roleSession, bindRole, bindRequest, boundRoles;
        InputMode beforeSetup;
        internal bool RolesActive => roleSession != 0;
        int soloRole;
        bool automaticTrio, pendingTrioStart;
        int playGroup = 1;
        int duoGiraffe = 2;
        static readonly string[] GroupNames = { "Solo", "Duo", "Trio" };
        static readonly string[] GiraffeSides = { "Right giraffe", "Left giraffe" };
        int RequiredRoles => playGroup == 1 ? 1 : playGroup == 2 ? 1 | duoGiraffe : 7;
        bool beforeSoloFrontView;
        internal bool GiraffeOnlyTest => soloRole == 2 || soloRole == 3;
        static readonly string[] RoleNames = { "P1 Elephant", "P2 Right giraffe", "P3 Left giraffe" };
        internal int BoundGiraffes => automaticTrio ? 6 : soloRole != 0 ? (1 << (soloRole-1)) & 6 : boundRoles & RequiredRoles & 6;

        void SelectSoloRole(int role)
        {
            if (role == soloRole) return;
            if (Collecting) DiamondRide.EndRide();
            var ride = GetComponent<DigiPhantLocomotion>();
            if (soloRole == 0) beforeSoloFrontView = ride.railCameraFacesRiders;
            ride.railCameraFacesRiders = role == 0 && beforeSoloFrontView;
            ride.UpdateRailCamera();
            soloRole = role;
            bindRole = 0;
            elephantNeutral = false;
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            if (role != 0) BeginDiamondRide();
        }

        void BeginDiamondRide()
        {
            if (Boarding) return;
            if (!DiamondRide) DiamondRide = gameObject.AddComponent<GiraffeDiamondRide>();
            DiamondRide.Begin(this, GetComponent<DigiPhantLocomotion>(), giraffeIdle, shortFaceIdle);
            nextCountRequest = 0;
        }
        bool elephantNeutral;
        void Start()
        {
            var ride = GetComponent<DigiPhantLocomotion>();
            if (giraffeIdle && shortFaceIdle && ride && ride.UsesRail && ride.bossStations)
            {
                automaticTrio=pendingTrioStart=true;
                playGroup=3;
                if(performerCount!=3)SetPerformerCount(3);
                OpenRoleSetup();
            }
        }

        bool registeredTrio;
        int gestureHandsVisible, guideOk, bossFists, visiblePeople, assignedPeople, waveProgress;
        bool waveWristVisible, waveConflict;
        int[] observedShelfDigits;
        float gestureSampleAt = float.NegativeInfinity;
        string handStage;
        int rawHands;
#if UNITY_EDITOR
        float nextHandLogAt;
        string loggedHandStage;
#endif
        internal int RegistrationRole => registeredTrio ? bindRole : 0;
        internal int BoundRoles => boundRoles;
        float[] seatProgress = new float[3];
        /// <summary>TDF: how far each player (P1..P3) is into holding both arms up to lock their seat, 0..1.</summary>
        internal float SeatProgress(int role) => role >= 1 && role <= 3 && seatProgress != null ? seatProgress[role - 1] : 0;
        /// <summary>Someone is in view who has no seat yet, so a smaller group should not start without them.</summary>
        internal bool UnclaimedInView => Time.realtimeSinceStartup - gestureSampleAt <= 1f && visiblePeople > BoundCount;
        int BoundCount => (boundRoles & 1) + ((boundRoles >> 1) & 1) + ((boundRoles >> 2) & 1);
        /// <summary>TDF: bind players by where they sit (elephant in the middle, giraffes either side of the preview).
        /// The tracker fixes the seats once all three have settled; a new call starts over.</summary>
        internal void BeginSeatBinding()
        {
            OpenRoleSetup();
            registeredTrio=false;
            automaticTrio=true;
            roleSession=UnityEngine.Random.Range(1,int.MaxValue);
            boundRoles=bindRole=0;
            nextCountRequest=0;
        }
        /// <summary>TDF: the players a shared confirmation waits for: bound and in view, or lost only a moment ago.
        /// One or two players can start, turn pages and shop without a third.</summary>
        internal int PresentPlayers(float now)
        {
            int present = 0;
            for (int r = 0; r < 3; r++)
                if ((!RolesActive || (boundRoles & (1 << r)) != 0) && now - lastSeen[r] <= 2f) present |= 1 << r;
            return present;
        }
        internal string CameraResolution { get; private set; }
        internal void BeginRegistration()
        {
            OpenRoleSetup();
            registeredTrio=true;
            roleSession=UnityEngine.Random.Range(1,int.MaxValue);
            boundRoles=0;
            bindRole=1;
            bindRequest++;
            nextCountRequest=0;
        }
        void RequestWaveBinding(int role)
        {
            bindRole = role;
            bindRequest++;
            nextCountRequest = 0;
            if (role == 1) elephantNeutral = false;
            GestureGuide.ResetPlayer(role - 1);
            GetComponent<DigiPhantLocomotion>()?.Shop?.ResetConfirmation(role - 1);
        }

        internal void AdoptRegistration(DigiPhantController menu)
        {
            // TDF: keep the menu's session, so the seats fixed on the title screen stay fixed for the ride.
            if (!menu.RolesActive) return;
            SetInputMode(InputMode.Camera);
            roleSession=menu.roleSession;
            registeredTrio=menu.registeredTrio;
            boundRoles=menu.boundRoles;
            bindRole=menu.registeredTrio && menu.boundRoles!=7 ? menu.bindRole : 0;
            bindRequest=menu.bindRequest;
            nextCountRequest=0;
        }
        void OpenRoleSetup()
        {
            if (RolesActive) return;
            beforeSetup = inputMode;
            SetInputMode(InputMode.Camera);
            roleSession = UnityEngine.Random.Range(1, int.MaxValue);
            bindRole = bindRequest = boundRoles = 0;
            elephantNeutral = false;
            nextCountRequest = 0;
        }
        internal void CloseRoleSetup()
        {
            registeredTrio=false;
            automaticTrio=pendingTrioStart=false;
            roleSession = boundRoles = bindRole = 0;
            SetInputMode(beforeSetup);
            nextCountRequest = 0;
        }
        int rhythmMask;
        readonly float[] rhythmLastSeen = new float[7];
        bool rhythmHandVisible;
        float rhythmReceivedAt = -1000f;
        Vector2 scroll;
        float nextCountRequest;
        int sentHandModes = -1;
        int previousCount;
        InputMode previousMode;
        bool previousUpperBodyOnly;

        void OnEnable()
        {
            if (Application.isPlaying && !Application.isBatchMode && showCameraPreview && GetComponent<DigiPhantCameraPreview>() == null)
                gameObject.AddComponent<DigiPhantCameraPreview>();
            if (Application.isPlaying && !Application.isBatchMode && GetComponent<DigiPhantRecording>() == null)
                gameObject.AddComponent<DigiPhantRecording>();
            performerCount = previousCount = Mathf.Clamp(performerCount, 1, MaxPlayers);
            previousUpperBodyOnly = upperBodyOnly;
            ClearTracking();
            nextCountRequest = 0;
            ReceivedFrames = 0;
            Status = "Test sliders ready";
            CaptureRestPose();
            previousMode = inputMode;
            if (inputMode == InputMode.Camera) StartReceiver();
        }
        public void SetPerformerCount(int count)
        {
            performerCount = previousCount = Mathf.Clamp(count, 1, MaxPlayers);
            foreach (var c in controls)
            {
                switch (c.label)
                {
                    case "Front left leg": case "Front right leg": c.performer = 1; break;
                    case "Rear left leg": case "Rear right leg": case "Tail sway":
                        c.performer = Mathf.Min(2, performerCount); break;
                    case "Head turn": case "Left ear": case "Right ear":
                        c.performer = Mathf.Min(3, performerCount); break;
                    case "Trunk curl": c.performer = performerCount; break;
                    default: c.performer = Mathf.Clamp(c.performer, 1, performerCount); break;
                }
            }
            GetComponent<DigiPhantLocomotion>()?.ClampPerformers(performerCount);
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            Status = "Group size changed. Set neutral pose again in Camera mode.";
        }
        public void SetUpperBodyOnly(bool enabled)
        {
            upperBodyOnly = previousUpperBodyOnly = enabled;
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            Status = "Movement mode changed. Wait for camera, then set neutral pose.";
        }
        public void CaptureRestPose()
        {
            rest.Clear();
            foreach (var c in controls)
                if (c.bones != null)
                    foreach (var bone in c.bones)
                        if (bone != null && !rest.ContainsKey(bone)) rest.Add(bone, bone.localRotation);
        }
        void StartReceiver()
        {
            StopReceiver();
            try
            {
                socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                socket.Client.Blocking = false;
                Status = "Waiting for local camera bridge";
            }
            catch (Exception e) when (e is SocketException || e is ArgumentOutOfRangeException)
            { StopReceiver(); Status = "Cannot open camera port: " + e.Message; }
        }
        void StopReceiver() { socket?.Close(); socket = null; rhythmMask = 0; rhythmHandVisible = false; }
        public void SetInputMode(InputMode mode)
        {
            inputMode = previousMode = mode;
            ClearTracking();
            if (mode == InputMode.Camera) StartReceiver();
            else { StopReceiver(); Status = "Test sliders ready"; }
        }
        void ClearTracking()
        {
            calibrationDeadline = -1;
            Array.Clear(palmDirections, 0, 2);
            lastPalmAt[0] = lastPalmAt[1] = float.NegativeInfinity;
            rhythmMask = 0;
            Array.Fill(rhythmLastSeen,float.NegativeInfinity);
            rhythmHandVisible = false;
            GetComponent<DigiPhantLocomotion>()?.StopMotion();
            IsCalibrated = false;
            Array.Clear(confidence, 0, confidence.Length);
            Array.Clear(neutral, 0, neutral.Length);
            for (int i = 0; i < lastSeen.Length; i++) lastSeen[i] = -1000;
        }
        public bool AcceptPacket(string json, float now)
        {
            PoseFrame frame;
            try { frame = JsonUtility.FromJson<PoseFrame>(json); }
            catch (ArgumentException) { return false; }
            if (frame == null || frame.version != 1 || frame.people == null || frame.people.Length > MaxPlayers) return false;
            if (frame.roleSession != roleSession || frame.soloRole != soloRole) return false;
            if (frame.performerCount != 0 && frame.performerCount != (RolesActive ? 3 : performerCount))
            {
                Array.Clear(confidence, 0, confidence.Length);
                Status = "Updating camera group size...";
                return false;
            }
            if (frame.upperBodyOnly != (RolesActive || upperBodyOnly))
            {
                Array.Clear(confidence, 0, confidence.Length);
                Status = "Updating camera movement mode...";
                return false;
            }
            var slots = new HashSet<int>();
            foreach (var p in frame.people)
            {
                if (p == null || (soloRole != 0 && p.slot != soloRole) || p.slot < 1 || p.slot > MaxPlayers || !slots.Add(p.slot) ||
                    p.values == null || p.confidence == null || p.values.Length != 6 || p.confidence.Length != 6) return false;
                for (int k = 0; k < 6; k++)
                    if (!Finite(p.values[k]) || !Finite(p.confidence[k]) || p.confidence[k] < 0 || p.confidence[k] > 1) return false;
            }
            Array.Clear(confidence, 0, confidence.Length);
            foreach (var p in frame.people)
            {
                int i = p.slot - 1;
                lastSeen[i] = now;
                for (int k = 0; k < 6; k++)
                { values[i, k] = Mathf.Clamp(p.values[k], -3, 3); confidence[i, k] = p.confidence[k]; }
            }
            if (BossBattle.Active)
            {
                // TDF: bossPoses carries three pose bits per rider (fist, open palm, V); older bridges send only fists.
                int poses = frame.bossPoses;
                if (poses < 0)
                {
                    poses = 0;
                    for (int r = 0; r < 3; r++) if ((frame.bossFists & (1 << r)) != 0) poses |= 1 << (3 * r);
                }
                BossBattle.Active.Observe(poses, frame.bossVisible, frame.bossPoses >= 0);
            }
            int trio = (slots.Contains(1) ? 1 : 0) | (slots.Contains(2) ? 2 : 0) | (slots.Contains(3) ? 4 : 0);
            if (frame.captureWidth>0 && frame.captureHeight>0)
                CameraResolution=$"{frame.captureWidth} × {frame.captureHeight}";
            visiblePeople = Mathf.Max(frame.visiblePeople, slots.Count);
            assignedPeople = slots.Count;
            waveProgress = frame.waveProgress;
            waveWristVisible = frame.waveWristVisible;
            waveConflict = frame.waveConflict;
            gestureHandsVisible = (frame.gestureHandsVisible | frame.bossVisible) & trio;
            if (frame.rhythmHandVisible && (trio & 1) != 0) gestureHandsVisible |= 1;
            bossFists = frame.bossFists & trio;
            guideOk = frame.okRoles & trio;
            observedShelfDigits = frame.shelfDigits;
            if (frame.claimProgress != null && frame.claimProgress.Length == 3) seatProgress = frame.claimProgress;
            handStage = frame.handStage;
            rawHands = frame.rawHands;
            gestureSampleAt = now;
            // OK signs count as soon as someone is bound (or when no wave registration is running).
            bool okReady = !registeredTrio || (boundRoles != 0 && frame.boundRoles != 0);
            int present = PresentPlayers(now);
            if (GestureGuide.Active && okReady) GestureGuide.Observe(guideOk, now, trio, present);
            if (StoryCard.Active && okReady) StoryCard.Observe(guideOk, now, present);

            bool driverVisible = frame.rhythmHandVisible && (slots.Contains(1) || (!RolesActive && performerCount == 1));
            var shop = GetComponent<DigiPhantLocomotion>()?.Shop;
            if (shop && shop.AcceptsNumber)
                shop.ObserveNumbers(frame.shelfDigits, trio, present, now);
            if (driverVisible)
            {
                rhythmHandVisible = true;
                rhythmReceivedAt = now;
                rhythmMask = frame.rhythmMask & 127;
                for (int i=0;i<rhythmLastSeen.Length;i++)
                    if ((rhythmMask & (1 << i))!=0) rhythmLastSeen[i]=now;
            }
            else if (now - rhythmReceivedAt > .30f)
            {
                rhythmMask = 0;
                rhythmHandVisible = false;
            }
            if (RolesActive)
            {
                boundRoles = frame.boundRoles;
                if (registeredTrio && boundRoles!=7)
                {
                    int next=(boundRoles&1)==0 ? 1 : (boundRoles&2)==0 ? 2 : 3;
                    if(next!=bindRole){bindRole=next;bindRequest++;nextCountRequest=0;}
                }
                else if (bindRole != 0 && bindRequest == frame.bindAck)
                {
                    bindRole = 0;
                    nextCountRequest = 0;
                }
                if (!elephantNeutral && slots.Contains(1) && bindRole != 1 && (Collecting || soloRole == 1))
                {
                    for (int k=0; k<6; k++) neutral[0,k] = values[0,k];
                    elephantNeutral = true;
                }
            }
            if (Collecting && frame.giraffePalms != null)
                foreach (var palm in frame.giraffePalms)
                    if (palm != null && palm.slot >= 2 && palm.slot <= 3 && slots.Contains(palm.slot) && Finite(palm.x) && Finite(palm.y))
                    {
                        int index = palm.slot - 2;
                        Vector2 next = Vector2.ClampMagnitude(new Vector2(palm.x, palm.y), 1);
                        if ((next-palmDirections[index]).sqrMagnitude > .0036f ||
                            now-lastPalmAt[index] > .4f)
                            palmDirections[index] = next;
                        lastPalmAt[index] = now;
                    }
#if UNITY_EDITOR
            if (!Application.isBatchMode && !string.IsNullOrEmpty(handStage) &&
                handStage != "idle" && (handStage != loggedHandStage || now >= nextHandLogAt))
            {
                string digits = observedShelfDigits?.Length == 3 ? string.Join(",", observedShelfDigits) : "-";
                int palms = (FreshPalm(0) ? 2 : 0) | (FreshPalm(1) ? 4 : 0);
                Debug.Log($"[DigiPhant Hands] {handStage} bodies={visiblePeople} roles={trio} hands={rawHands} owned={gestureHandsVisible} OK={guideOk} shelves={digits} rhythm={rhythmMask} giraffes={palms} fists={bossFists}");
                loggedHandStage = handStage;
                nextHandLogAt = now + 3;
            }
#endif
            ReceivedFrames++;
            return true;
        }
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        public void PollCamera(float now)
        {
            if (socket == null) return;
            try
            {
                var ride = GetComponent<DigiPhantLocomotion>();
                bool guideHands = GestureGuide.Active || StoryCard.Active;
                bool giraffeHands = Collecting && BoundGiraffes != 0;
                bool bossHands = BossBattle.Active;
                bool shopHands = ride && ride.Shop && ride.Shop.AcceptsNumber;
                bool rhythmHands = ride && ride.Rhythm && !ride.Rhythm.Keyboard &&
                    (ride.Rhythm.Playing || (RolesActive && !Collecting && soloRole == 0));
                int handModes = (guideHands ? 1 : 0) | (giraffeHands ? 2 : 0) | (bossHands ? 4 : 0) |
                    (shopHands ? 8 : 0) | (rhythmHands ? 16 : 0);
                if (now >= nextCountRequest || sentHandModes != handModes)
                {
                    var request = Encoding.UTF8.GetBytes("{\"version\":1,\"performerCount\":" + (RolesActive ? 3 : performerCount)
                        + ",\"mirrorPreview\":" + (mirrorPreview ? "true" : "false")
                        + ",\"soloRole\":" + soloRole + ",\"roleSession\":" + roleSession + ",\"bindRole\":" + bindRole + ",\"bindRequest\":" + bindRequest
                        + ",\"upperBodyOnly\":" + ((RolesActive || upperBodyOnly) ? "true" : "false")
                        + ",\"autoTrio\":" + (automaticTrio && !registeredTrio ? "true" : "false")
                        + ",\"openingRegistration\":" + (registeredTrio ? "true" : "false")
                        + ",\"guideHands\":" + (guideHands ? "true" : "false")
                        + ",\"giraffeHands\":" + (giraffeHands ? "true" : "false")
                        + ",\"bossHands\":" + (bossHands ? "true" : "false")
                        + ",\"shopHands\":" + (shopHands ? "true" : "false")
                        + ",\"rhythmHands\":" + (rhythmHands ? "true" : "false") + "}");
                    socket.Send(request, request.Length, new IPEndPoint(IPAddress.Loopback, port + 1));
                    sentHandModes = handModes;
                    nextCountRequest = now + .5f;
                }
                // Bound per-frame work; use the newest datagram from this batch.
                byte[] latest = null, previous = null;
                IPEndPoint sender = new IPEndPoint(IPAddress.Loopback, 0);
                for (int i = 0; i < 64 && socket.Available > 0; i++)
                {
                    previous=latest;
                    latest=socket.Receive(ref sender);
                }
                if (previous!=null && previous.Length<16000) AcceptPacket(Encoding.UTF8.GetString(previous),now);
                if (latest != null && latest.Length < 16000 && !AcceptPacket(Encoding.UTF8.GetString(latest), now))
                    Status = "Ignored invalid camera packet";
            }
            catch (SocketException e) { Status = "Camera connection: " + e.Message; }
        }
        internal bool HasFreshRhythmInput(float now) =>
            inputMode == InputMode.Camera && rhythmHandVisible
            && now - rhythmReceivedAt <= Mathf.Min(trackingTimeout, .35f);

        internal int DetectedRhythmActions(float now) => HasFreshRhythmInput(now) ? rhythmMask : 0;

        internal bool HasRhythmAction(int action, float now, float observedAfter) =>
            HasFreshRhythmInput(now) && action>=1 && action<=rhythmLastSeen.Length &&
            rhythmLastSeen[action-1] > observedAfter &&
            ((rhythmMask & (1 << (action-1)))!=0 || now-rhythmLastSeen[action-1]<=.30f);

        public bool IsTracked(int slot, float now)
        {
            int i = slot - 1;
            if (i < 0 || i >= lastSeen.Length || now - lastSeen[i] > trackingTimeout) return false;
            for (int k = 0; k < 6; k++) if (confidence[i, k] >= minimumConfidence) return true;
            return false;
        }
        public void ReassignPeople()
        {
            ClearTracking();
            if (socket == null) return;
            try
            {
                var request = Encoding.UTF8.GetBytes("{\"version\":1,\"performerCount\":" + performerCount + ",\"upperBodyOnly\":" + (upperBodyOnly ? "true" : "false") + ",\"reset\":true}");
                socket.Send(request, request.Length, new IPEndPoint(IPAddress.Loopback, port + 1));
                Status = "Reassigning people. Set neutral pose when visible.";
            }
            catch (SocketException e) { Status = e.Message; }
        }
        public void InvalidateCalibration()
        {
            calibrationDeadline = -1;
            IsCalibrated = false;
            GetComponent<DigiPhantLocomotion>()?.StopMotion();
        }
        public bool IsMovementVisible(int performer, Movement movement, float now)
        {
            int i = performer - 1, k = (int)movement;
            return i >= 0 && i < performerCount && k >= 0 && k < 6 &&
                IsTracked(performer, now) && confidence[i, k] >= minimumConfidence;
        }
        public bool TryReadMovement(int performer, Movement movement, float now, out float value)
        {
            value = 0;
            if (!IsCalibrated || !IsMovementVisible(performer, movement, now)) return false;
            value = values[performer - 1, (int)movement] - neutral[performer - 1, (int)movement];
            return true;
        }
        public void BeginCalibrationCountdown(float now)
        {
            if (inputMode != InputMode.Camera) return;
            InvalidateCalibration();
            ResetControls();
            calibrationDeadline = now + 10;
            Status = "Get into your neutral pose and hold still.";
        }
        public void CancelCalibrationCountdown()
        {
            calibrationDeadline = -1;
            Status = "Calibration cancelled. Set neutral pose when ready.";
        }
        public void UpdateCalibrationCountdown(float now)
        {
            if (!CalibrationPending || now < calibrationDeadline) return;
            calibrationDeadline = -1;
            CalibrateAt(now);
        }
        public void Calibrate() => CalibrateAt(Time.realtimeSinceStartup);
        public bool CalibrateAt(float now)
        {
            calibrationDeadline = -1;
            // Require every mapped input, so occluded landmarks cannot silently become neutral.
            foreach (var c in controls)
            {
                int i = c.performer - 1, k = (int)c.movement;
                if (i < 0 || i >= performerCount || k < 0 || k >= 6 ||
                    !IsTracked(c.performer, now) || confidence[i, k] < minimumConfidence)
                { Status = "Calibration needs all assigned movements visible"; return false; }
            }
            var locomotion = GetComponent<DigiPhantLocomotion>();
            if (locomotion != null && locomotion.isActiveAndEnabled && !locomotion.InputsVisible(now))
            { Status = locomotion.UsesRail ? "Calibration needs the speed input visible" : "Calibration needs speed and steering inputs visible"; return false; }
            Array.Copy(values, neutral, values.Length);
            IsCalibrated = true;
            Status = "Neutral pose saved";
            return true;
        }
        public void ResetControls()
        {
            foreach (var c in controls) { c.testValue = 0; c.current = 0; }
            foreach (var pair in rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
        }
        public void ApplyControls(float now, float dt)
        {
            foreach (var pair in rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
            var locomotion = GetComponent<DigiPhantLocomotion>();
            bool animated = locomotion != null && locomotion.isActiveAndEnabled && locomotion.Evaluate(now, dt);
            var ride = animated ? locomotion.coasterRide : null;
            bool seated = ride && ride.isActiveAndEnabled;
            foreach (var c in controls)
            {
                float target = 0;
                int i = RolesActive ? 0 : c.performer - 1, k = (int)c.movement;
                if (i >= 0 && i < performerCount && k >= 0 && k < 6)
                {
                    if (inputMode == InputMode.TestSliders) target = c.testValue;
                    else if ((RolesActive ? elephantNeutral : IsCalibrated) && IsTracked(i+1, now) && confidence[i, k] >= minimumConfidence)
                        target = values[i, k] - neutral[i, k];
                }
                target = Mathf.Clamp(target * c.sensitivity, -1, 1);
                c.current = c.smoothing <= 0 ? target : Mathf.Lerp(c.current, target, 1 - Mathf.Exp(-c.smoothing * dt));
                if (c.bones == null || c.localAxis.sqrMagnitude < .0001f) continue;
                foreach (var bone in c.bones)
                    if (bone != null && rest.ContainsKey(bone) &&
                        (!seated || !ride.IsPlantedRearLeg(bone)))
                    {
                        float weight = animated && !seated ? c.locomotionWeight : 1;
                        bone.localRotation *= Quaternion.AngleAxis(c.current * c.degrees * weight, c.localAxis.normalized);
                    }
            }
        }
        static bool panelOpen = true;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPanelVisibility() => panelOpen = true;

        internal bool ControlsVisible => showControls && panelOpen;
        // TDF: on the title screen the panel opens wide, so the camera picture is big enough for three players to find themselves.
        static float PanelWidth => GestureGuide.OnTitle ? Mathf.Min(960, Screen.width * .48f) : Mathf.Min(350, Screen.width * .32f);
        internal float SidebarWidth => ControlsVisible ? PanelWidth + 20 : 0;
        // TDF: full-screen felt layouts (title, story card, battle HUD) fit beside whichever panel is on screen.
        static DigiPhantController sidebarOwner;
        internal static float VisibleSidebar => sidebarOwner && sidebarOwner.isActiveAndEnabled ? sidebarOwner.SidebarWidth : 0;
        internal void ToggleRidePanel() => panelOpen = !panelOpen;

        void LateUpdate()
        {
            if(pendingTrioStart && !Boarding && !GestureGuide.Active){
                BeginDiamondRide();
                pendingTrioStart=!Collecting;
            }
            if (showControls && Input.GetKeyDown(KeyCode.Tab)) ToggleRidePanel();
            if (previousUpperBodyOnly != upperBodyOnly) SetUpperBodyOnly(upperBodyOnly);
            if (previousCount != performerCount) SetPerformerCount(performerCount);
            if (previousMode != inputMode) SetInputMode(inputMode);
            if (inputMode == InputMode.Camera) PollCamera(Time.realtimeSinceStartup);
            UpdateCalibrationCountdown(Time.realtimeSinceStartup);
            ApplyControls(Time.realtimeSinceStartup, Time.deltaTime);
            var stageCamera = Camera.main;
            if (stageCamera != null)
            {
                float left = SidebarWidth / Mathf.Max(1, Screen.width);
                stageCamera.rect = new Rect(left, 0, 1 - left, 1);
            }
        }
        void OnDisable() { calibrationDeadline = -1; StopReceiver(); GetComponent<DigiPhantLocomotion>()?.StopAnimation(); ResetControls(); }
        void PrepareRhythmCamera()
        {
            if (!upperBodyOnly) SetUpperBodyOnly(true);
            if (inputMode != InputMode.Camera) SetInputMode(InputMode.Camera);
            nextCountRequest = 0f;
        }

        string GestureStatus(int player, float now, int confirmed, bool guide)
        {
            int bit = 1 << player;
            if (confirmed != 0) return guide ? "  ·  Arm up confirmed" : $"  ·  Shelf {confirmed} confirmed";
            if (now - gestureSampleAt > .35f || (gestureHandsVisible & bit) == 0)
                return "  ·  Arms not seen";
            if (guide) return (guideOk & bit) != 0 ? "  ·  Arm up seen" : "  ·  Raise an arm";
            int digit = observedShelfDigits?.Length == 3 ? observedShelfDigits[player] : 0;
            return digit != 0 ? $"  ·  Shelf {digit} seen" : "  ·  Raise an arm or lean right";
        }

        static readonly string[] RhythmGestureNames = { "Both arms", "", "Left arm", "Right arm", "Fist", "Open" };

        string LiveGestureStatus(int player, float now, BossBattle battle)
        {
            if (battle && battle.RecentlyHit(player + 1)) return "  ·  Hit confirmed";
            int bit = 1 << player;
            if (now - gestureSampleAt > .35f || (gestureHandsVisible & bit) == 0)
                return "  ·  Arms not seen";
            if (battle) return (bossFists & bit) != 0 ? "  ·  Arm up seen" : "  ·  Arms down";
            if (player != 0)
            {
                if (!FreshPalm(player - 1)) return "  ·  Upright";
                return Palm(player - 1).x > 0 ? "  ·  Lean right seen" : "  ·  Lean left seen";
            }
            int mask = DetectedRhythmActions(now);
            for (int action = 0; action < RhythmGestureNames.Length; action++)
                if ((mask & (1 << action)) != 0) return $"  ·  {RhythmGestureNames[action]} seen";
            return "  ·  Arms down";
        }

        void OnGUI()
        {
            if (!ControlsVisible) return;
            sidebarOwner = this;
            bool trackingPanel = automaticTrio || registeredTrio || GestureGuide.Active || Boarding || AtWaterStation;
            int previousDepth = GUI.depth;
            if (trackingPanel) GUI.depth = -31100;
            float width = PanelWidth;
            GUI.DrawTexture(new Rect(0, 0, width + 20, Screen.height), Texture2D.blackTexture, ScaleMode.StretchToFill, false);
            var labelStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            void Label(string text) => GUILayout.Label(text, labelStyle, GUILayout.Width(width - 32));
            GUILayout.BeginArea(new Rect(10, 10, width, Screen.height - 20), GUI.skin.box);
            if (trackingPanel)
            {
                Label("PLAYER TRACKING   ·   Tab to hide");
                GetComponent<DigiPhantCameraPreview>()?.DrawInline(width - 20);
                Label(CameraResolution ?? "Waiting for camera resolution");
                var shop = GetComponent<DigiPhantLocomotion>()?.Shop;
                float now = Time.realtimeSinceStartup;
                bool cameraFresh = now - gestureSampleAt <= 1.15f;
                Label(cameraFresh ? $"Bodies in view: {visiblePeople}   ·   Tracked: {assignedPeople}" : "Waiting for tracking");
                Label(cameraFresh && handStage != "binding" ? $"Hands detected: {rawHands}" : "");
                for (int r = 1; r <= 3; r++)
                {
                    bool bound = (boundRoles & (1 << (r - 1))) != 0;
                    string waveStatus = !cameraFresh ? "Waiting for camera" : waveConflict ? "Only one player should wave" :
                        !waveWristVisible ? "Show your hand and shoulders" : $"Wave side to side ({waveProgress}/2)";
                    float claiming = SeatProgress(r);
                    string state = r == bindRole ? waveStatus :
                        !bound && claiming > 0 ? $"Locking {Mathf.RoundToInt(claiming * 100)}%" :
                        !bound ? "Raise both arms and hold to lock" :
                        now - lastSeen[r - 1] <= 1.15f ? "Tracking" :
                        !cameraFresh ? "Waiting for camera" :
                        visiblePeople > assignedPeople ? "Identity not matched" : "Body out of view";
                    string gesture = "";
                    if (GestureGuide.Active && bindRole == 0)
                        gesture = GestureStatus(r - 1, now, GestureGuide.Confirmed(r - 1, now) ? 1 : 0, true);
                    else if (shop && shop.AcceptsNumber)
                        gesture = GestureStatus(r - 1, now, shop.ConfirmedNumber(r - 1, now), false);
                    else if (BossBattle.Active || (Collecting && !Boarding && !AtWaterStation))
                        gesture = LiveGestureStatus(r - 1, now, BossBattle.Active);
                    Label(RoleNames[r - 1] + "   ·   " + state + gesture);
                    Rect recovery = GUILayoutUtility.GetRect(width - 32, 21);
                    if (registeredTrio && bound && bindRole == 0 && now - lastSeen[r - 1] > 1.15f &&
                        GUI.Button(recovery, $"Recover P{r} by waving"))
                        RequestWaveBinding(r);
                }
                GUILayout.EndArea();
                GUI.depth = previousDepth;
                return;
            }
            if (inputMode == InputMode.Camera)
            {
                bool mirror = GUILayout.Toggle(mirrorPreview, "Mirror camera and left/right gestures");
                if (mirror != mirrorPreview) { mirrorPreview = mirror; nextCountRequest = 0; }
            }
            var locomotion = GetComponent<DigiPhantLocomotion>();
            if (locomotion && locomotion.coasterRide && locomotion.coasterRide.isActiveAndEnabled)
            {
                if (locomotion.UsesRail)
                {
                    var rhythm = locomotion.Rhythm;
                    if (!RolesActive && giraffeIdle && shortFaceIdle && locomotion.bossStations &&
                        GUILayout.Button("Giraffe diamonds - player setup"))
                    {
                        rhythm?.StopRound();
                        OpenRoleSetup();
                    }
                    if (RolesActive)
                    {
                        if (!Collecting || soloRole != 0)
                        {
                            Label("Single-player test");
                            GUILayout.BeginHorizontal();
                            for (int r=1; r<=3; r++)
                                if (GUILayout.Button("Test P" + r)) SelectSoloRole(r);
                            GUILayout.EndHorizontal();
                        }
                        if (soloRole != 0)
                        {
                            Label(RoleNames[soloRole-1] + " | " +
                                (Time.realtimeSinceStartup - lastSeen[soloRole-1] < trackingTimeout ? "Tracking" : "Waiting for one person"));
                            Label(soloRole == 1 ? "P1 drives: make each shown gesture once."
                                : "Open your palm and point toward your side to collect diamonds.");
                            if (soloRole == 1 && GUILayout.Button("Set resting pose again")) elephantNeutral = false;
                            if (GUILayout.Button("Back to player setup")) SelectSoloRole(0);
                        }
                        else if (!Collecting)
                        {
                            Label("Choose a play mode");
                            playGroup = 1 + GUILayout.Toolbar(playGroup - 1, GroupNames);
                            if (playGroup == 2)
                                duoGiraffe = 2 << GUILayout.Toolbar(duoGiraffe == 2 ? 0 : 1, GiraffeSides);
                            if (bindRole != 0 && (RequiredRoles & (1 << (bindRole-1))) == 0)
                            {
                                bindRole = 0;
                                nextCountRequest = 0;
                            }
                            Label("Bind each person: choose a role, then only that player waves one hand side to side.");
                            for (int r=1; r<=3; r++)
                            {
                                int bit = 1 << (r-1);
                                if ((RequiredRoles & bit) == 0) continue;
                                bool bound = (boundRoles & bit) != 0;
                                if (GUILayout.Button(RoleNames[r-1] + (bindRole==r ? " - wave" : bound ? " - bound / rebind" : " - bind")))
                                {
                                    RequestWaveBinding(r);
                                }
                            }
                            GUI.enabled = (boundRoles & RequiredRoles) == RequiredRoles && bindRole == 0;
                            if (GUILayout.Button("Start ride - P1 drives"))
                            {
                                BeginDiamondRide();
                            }
                            GUI.enabled = true;
                        }
                        if (soloRole == 0 && GUILayout.Button(Collecting ? "End ride / change players" : "Exit setup"))
                        {
                            if (Collecting) DiamondRide.BrakeAndEnd();
                            else CloseRoleSetup();
                        }
                    }
                    else if (rhythm)
                    {
                        int group = GUILayout.Toolbar(performerCount == 3 ? 1 : 0,
                            new[] { "Solo", "3 players" }) == 1 ? 3 : 1;
                        if (group != performerCount)
                        {
                            SetPerformerCount(group);
                            if (rhythm.Playing && !rhythm.Keyboard) PrepareRhythmCamera();
                        }
                        bool keyboard = GUILayout.Toolbar(rhythm.Keyboard ? 1 : 0,
                            new[] { "Camera gestures", "Keyboard test" }) == 1;
                        if (!keyboard && group == 3) Label("P1 is the elephant driver. Stand left in the camera preview.");
                        if (keyboard != rhythm.Keyboard)
                        {
                            rhythm.SetKeyboard(keyboard);
                            locomotion.StopMotion();
                            if (!keyboard && rhythm.Playing) PrepareRhythmCamera();
                        }
                        if (!rhythm.Playing && GUILayout.Button("Start Christmas Rap"))
                        {
                            locomotion.ResetPosition();
                            if (!rhythm.Keyboard) PrepareRhythmCamera();
                            rhythm.StartRound();
                        }
                        else if (rhythm.Playing && GUILayout.Button("Stop music ride"))
                        {
                            rhythm.StopRound();
                            locomotion.RequestRailStop();
                        }
                        if (GUILayout.Button(locomotion.ManualRailDrive ? "Stop manual drive" : "Manual drive"))
                        {
                            if (locomotion.ManualRailDrive) locomotion.RequestRailStop();
                            else locomotion.StartManualRailDrive();
                        }
                    }
                    else
                    {
                        Label("Tap ↑ to ride to the end, ↓ to reverse, Space to stop");
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button("Start ride")) locomotion.StartRailTrip();
                        if (GUILayout.Button("Stop ride")) locomotion.RequestRailStop();
                        GUILayout.EndHorizontal();
                    }
                    if (!RolesActive && GUILayout.Button(locomotion.railCameraFacesRiders ? "Camera: front" : "Camera: rear"))
                    {
                        locomotion.railCameraFacesRiders = !locomotion.railCameraFacesRiders;
                        locomotion.UpdateRailCamera();
                    }
                }
                else Label("Arrow keys: ↑ / ↓ drive, ← / → steer");
                if (!RolesActive && GUILayout.Button("Reset coaster position")) locomotion.ResetPosition();
            }
            GetComponent<DigiPhantCameraPreview>()?.DrawInline(width - 20);
            if (RolesActive)
            {
                GUILayout.EndArea();
                return;
            }
            GetComponent<DigiPhantRecording>()?.DrawControls(width - 32);
            scroll = GUILayout.BeginScrollView(scroll);
            if (giraffeIdle && giraffeIdle.isActiveAndEnabled) giraffeIdle.DrawControls();
            if (shortFaceIdle && shortFaceIdle.isActiveAndEnabled) shortFaceIdle.DrawControls();
            Label("DIGIPHANT | collective digital twin");
            if (!locomotion || !locomotion.Rhythm)
            {
                Label("Choose your group size");
                int count = GUILayout.Toolbar(performerCount - 1, new[] { "1", "2", "3" }) + 1;
                if (count != performerCount) SetPerformerCount(count);
            }
            bool upper = GUILayout.Toolbar(upperBodyOnly ? 1 : 0, new[] { "Full body", "Seated / upper body" }) == 1;
            if (upper != upperBodyOnly) SetUpperBodyOnly(upper);
            if (upperBodyOnly) Label("Keep shoulders and hands visible. Raise hands for legs; tilt shoulders for steering, head and tail. Solo: left hand also drives travel; right hand curls trunk.");
            int mode = GUILayout.Toolbar((int)inputMode, new[] { "Test sliders", "Camera" });
            if (mode != (int)inputMode) SetInputMode((InputMode)mode);
            Label(Status);
            locomotion?.DrawControls(width - 32);
            if (inputMode == InputMode.Camera)
            {
                for (int i = 1; i <= performerCount; i++)
                    Label("Performer " + i + (IsTracked(i, Time.realtimeSinceStartup) ? " · visible" : " · waiting / lost"));
                if (locomotion && locomotion.Rhythm && locomotion.Rhythm.Playing)
                    Label(performerCount == 1 ? "Keep one hand in the camera frame."
                        : "Keep P1 and their hand in the camera frame.");
                else if (!IsCalibrated) Label("Set neutral pose to begin controlling the elephant.");
                if (CalibrationPending)
                {
                    int seconds = Mathf.Max(0, Mathf.CeilToInt(calibrationDeadline - Time.realtimeSinceStartup));
                    Label("Setting neutral pose in " + seconds + " seconds — hold your resting pose.");
                    if (GUILayout.Button("Cancel countdown")) CancelCalibrationCountdown();
                }
                else if (GUILayout.Button("Set neutral pose (10 seconds)"))
                    BeginCalibrationCountdown(Time.realtimeSinceStartup);
                if (GUILayout.Button("Reassign people")) ReassignPeople();
                Label("Hold a comfortable pose, then set neutral.");
            }
            else
            {
                Label("Move a slider to test its elephant part.");
                foreach (var c in controls)
                {
                    Label(c.label + "  · P" + c.performer);
                    c.testValue = GUILayout.HorizontalSlider(c.testValue, -1, 1);
                }
                if (GUILayout.Button("Reset body sliders")) ResetControls();
            }
            GUILayout.Space(8);
            Label("To adapt: stop Play, select DigiPhant Controls,\nthen edit Controls in the Inspector.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
