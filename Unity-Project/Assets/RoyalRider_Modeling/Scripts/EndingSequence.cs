using System.Collections.Generic;
using DigiPhant;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using WinterFairyTale;

namespace RoyalRiderModeling
{
    // Ending (settlement) cutscene in the castle party hall - prototype.
    //  1  the train has stopped at the castle; the four candle flames on the cake light up one by one
    //     (coal coral -> candle gold -> giant ice cyan -> ghost purple)
    //  2  the camera sweeps around the train front; the four boss friends cheer in their seats, hop off onto the
    //     platforms and tell the elephant "It's your birthday today. We remembered all along!"
    //  3  the surprised elephant stands up (rigged standing elephant replaces the seated rider) and leaps off,
    //     everyone gathers on the open floor in front of the cake: "Happy Birthday!", then they circle hand in hand
    //  4  diamonds roll up to the real score, the title "Phanny's Surprise Party" (Phanny = our elephant) and "Play Again"
    // All on-screen text is English. Camera: CutsceneCameraHandoff (DigiPhant files untouched) + Cinemachine shots.
    // Every character pose is a pure function of the cutscene clock (Evaluate(t)), so tests can sample any moment.
    public partial class EndingSequence : MonoBehaviour
    {
        [Header("Characters")]
        [Tooltip("Rigged standing elephant (Assets/RoyalRider_Modeling/Characters/StandingElephant.fbx)")]
        public GameObject standingElephantPrefab;
        [Tooltip("World scale that matches the riding elephant (measured from the leg bones)")]
        public float elephantScale = 0.55f;
        [Header("Stage (castle party hall)")]
        [Tooltip("Centre of the hand-in-hand ring on the open floor in front of the cake")]
        public Vector3 ringCentre = new Vector3(0f, 29.89f, 175.2f);
        [Tooltip("Ring half-axes (equal = circle). The free floor is only ~2.2 m deep, so the south part of the ring runs over the top step.")]
        public float ringHalfX = 0.92f, ringHalfZ = 0.92f;
        [Tooltip("Floor height under the ring every degree (filled by ending-plan); characters hop where it changes")]
        public float[] ringFloor = new float[0];
        [System.Serializable] public class PathData { public Vector3[] points = new Vector3[0]; }
        [Tooltip("Walking paths of the four friends from their platform spot to their ring slot (filled by ending-plan, A* on the hall floor)")]
        public PathData[] friendPaths = new PathData[0];
        public float platformY = 29.38f, walkwayY = 28.70f;
        public float[] stepFrontZ = { 173.45f, 173.95f, 174.45f };
        public float[] stepY = { 29.09f, 29.48f, 29.89f };
        public Vector3 elephantLanding = new Vector3(0f, 29.89f, 175.5f);
        public Vector3 candleFocus = new Vector3(0f, 37.3f, 183.4f);
        [Tooltip("Mesh asset of Castle_PartyCandleFlame (split into four flames at run time)")]
        public Mesh flameMesh;
        [Header("Baked animation (Blender)")]
        [Tooltip("Animation/EndingAnim.json from RoyalRider_Modeling_Blender/export_ending_unity.py. When set, the characters and the camera play the Blender animation exactly (EndingSequence.Baked.cs); the procedural version below is only the fallback.")]
        public TextAsset bakedAnimation;
        [Header("Flow")]
        public bool autoStart = true;
        [Tooltip("Turn off when a results presenter owns the final overlay and replay button.")]
        public bool showBuiltInResults = true;
        [Tooltip("Preview: make every boss a friend in the train even if it was not beaten")]
        public bool forceCompanions;
        [Tooltip("Cutscene speed (1 = real time)")]
        public float speed = 1f;

        public bool IsRunning { get; private set; }
        public float Clock { get; private set; }
        public static float Duration = 26.5f;

        // ------------------------------------------------------------------------------------------ timing (s)
        // event times; with a baked animation they come from the Blender markers
        static float T_Flame0 = 0.4f, T_FlameStep = 0.5f, T_Cheer = 2.9f, T_HopOff = 5.8f, T_HopStagger = 0.25f, T_HopDur = 0.8f;
        static float T_Speech0 = 7.3f, T_Speech1 = 10.2f, T_Surprise = 10.3f, T_Leap = 11.2f, T_LeapDur = 1.1f;
        static float T_Walk = 12.6f, T_Birthday = 17.6f, T_BirthdayEnd = 19.4f, T_Dance = 19.4f, T_DanceEnd = 24.2f, T_Final = 24.0f;

        // ------------------------------------------------------------------------------------------ runtime state
        CutsceneCameraHandoff handoff;
        CastleGiftShop giftShop;
        DigiPhantLocomotion ride;
        readonly List<Actor> actors = new List<Actor>();
        Actor elephant;
        GameObject seatedRider;
        Transform standingRoot;
        ElephantRig rig;
        readonly List<Transform> flames = new List<Transform>();
        Renderer flameSource, flameAura;
        Vector3 auraScale;
        readonly List<CinemachineCamera> shotCams = new List<CinemachineCamera>();
        int activeShot = -1;
        float endCheckTimer;
        int scoreShown;
        GUIStyle bubbleStyle, titleStyle, scoreStyle, buttonStyle, narrationStyle;
        Texture2D roundTex;

        // ------------------------------------------------------------------------------------------ actors
        enum Kind { Hold, Seat, Jump, Path, Ring }
        struct Seg
        {
            public Kind kind; public float t0, t1;
            public Vector3 a, b; public float yawA, yawB, apex;      // Hold / Jump
            public List<Vector3> path;                                // Path (y from the stage floors)
            public float angA, angB;                                  // Ring (degrees)
            public Transform seat;
        }

        class Actor
        {
            public string name;
            public Transform t;
            public float footOffset;          // world height from the transform origin down to the feet
            public bool isElephant;
            public readonly List<Seg> segs = new List<Seg>();
            public Vector3 pos; public float yaw, yawVel, gaitPhase, speed, lastT = -1;
            public Vector3 lastPos;
            public float ringSlot;            // degrees around the ring centre (0 = +x, counter-clockwise)
        }

        void Update()
        {
            if (!IsRunning)
            {
                if (autoStart && RideFinished(Time.deltaTime)) Play();
                return;
            }
            if (giftShop && (giftShop.IsOpen || giftShop.IsPresenting))
            {
                ContinueFriendsAtCounter();
                return;
            }
            if (UpdateBirthdayCandles()) return;
            float previousClock = Clock;
            float nextClock = Clock + Time.deltaTime * speed;
            if (previousClock < T_Final && nextClock >= T_Final && giftShop)
            {
                giftShop.PresentGifts();
                if (giftShop.IsPresenting) return;
            }
            Clock = nextClock;
            Evaluate(Clock);
            if (previousClock < T_Final && Clock >= T_Final)
                ShowcaseLeaderboard.Finish(DiamondCollection.RouteTotal);
        }

        bool RideFinished(float dt)
        {
            if (ride == null) ride = FindAnyObjectByType<DigiPhantLocomotion>();
            if (ride == null || ride.railTrack == null || !ride.HasDeparted) return false;
            ride.railTrack.Evaluate(ride.railTrack.length - 0.05f, out var end, out _);
            var root = ride.travelRoot != null ? ride.travelRoot : ride.transform;
            bool atEnd = Vector3.Distance(root.position, end) < 3f && Mathf.Abs(ride.CurrentSpeed) < 0.05f;
            endCheckTimer = atEnd ? endCheckTimer + dt : 0f;
            return endCheckTimer > 1.0f;
        }

        /// <summary>Start the ending now (the train should be standing at the castle station).</summary>
        public void Play()
        {
            if (IsRunning) return;
            if (ride == null) ride = FindAnyObjectByType<DigiPhantLocomotion>();
            giftShop = GetComponent<CastleGiftShop>();
            if (giftShop)
            {
                if (!birthdayCandles) birthdayCandles = FindAnyObjectByType<CakeCandles>(FindObjectsInactive.Include);
                if (birthdayCandles) birthdayCandles.ResetAll();
                if (candleInterval <= 0f) candleInterval = .9f;
                GetComponent<CastleBirthdayParty>()?.UpdateMachinePrices();
            }
            handoff = GetComponent<CutsceneCameraHandoff>();
            if (handoff == null) handoff = gameObject.AddComponent<CutsceneCameraHandoff>();
            handoff.returnCameraOnEnd = false;
            handoff.Begin();
            baked = null;
            if (bakedAnimation != null && LoadBaked())
            {
                SetupFlames();
                SetupBakedActors();
                SetupBakedCamera();
            }
            else
            {
                BuildRing();
                SetupFlames();
                SetupActors();
                SetupShots();
            }
            IsRunning = true;
            Clock = 0f;
            Evaluate(0f);
        }

        CakeCandles birthdayCandles;
        float candleInterval, candleClock;
        bool candleShot;
        public bool StartedFromDance { get; private set; }
        public void PlayFromDance(CakeCandles afterGifts = null, float interval = .9f)
        {
            if (IsRunning) return;
            birthdayCandles = afterGifts;
            candleInterval = Mathf.Max(.3f, interval);
            candleClock = 0;
            candleShot = false;
            Play();
            friendsExtraAngle=0;
            StartedFromDance = true;
            Clock = T_Dance;
            Evaluate(Clock);
        }

        bool UpdateBirthdayCandles()
        {
            if (!birthdayCandles || birthdayCandles.flames.Length == 0) return false;
            if (giftShop && (!giftShop.VisitFinished || Clock < T_Dance + LapSeconds)) return false;
            if (!candleShot) { BeginGiftShot(); candleShot = true; }
            candleClock += Time.deltaTime;
            float end = birthdayCandles.flames.Length * candleInterval + 1.5f;
            Vector3 centre = Vector3.zero;
            int count = 0;
            foreach (var flame in birthdayCandles.flames)
                if (flame) { centre += flame.position; count++; }
            if (count > 0)
            {
                centre /= count;
                float blend = Mathf.SmoothStep(0, 1, Mathf.Min(candleClock, end-candleClock)/.65f);
                GiftShot(centre + new Vector3(0, 2.1f, -5.2f), centre, 47, blend);
            }
            if (!birthdayCandles.AllLit && candleClock >= (birthdayCandles.LitCount+1)*candleInterval)
                birthdayCandles.LightNext();
            if (candleClock < end || !birthdayCandles.AllLit) return true;
            EndGiftShot();
            birthdayCandles = null;
            return false;
        }
        public static float DanceTime => T_Dance;

        // ------------------------------------------------------------------------------------------ flames
        static readonly Color[] FlameOrder =
        {
            new Color(1.00f, 0.50f, 0.38f),   // coal: coral ember
            new Color(1.00f, 0.80f, 0.35f),   // candle: gold
            new Color(0.45f, 0.92f, 1.00f),   // giant: ice cyan
            new Color(0.75f, 0.45f, 1.00f),   // ghost: purple
        };

        void SetupFlames()
        {
            flames.Clear();
            var go = GameObject.Find("Castle_PartyCandleFlame");
            var aura = GameObject.Find("Castle_PartyFlameAura");
            if (aura != null) { flameAura = aura.GetComponent<Renderer>(); auraScale = aura.transform.localScale; }
            if (go == null || flameMesh == null || !flameMesh.isReadable) return;
            flameSource = go.GetComponent<Renderer>();
            var mat = flameSource.sharedMaterial;
            var v = flameMesh.vertices; var c = flameMesh.colors; var tri = flameMesh.triangles;
            var uv = flameMesh.uv; var uv2 = new List<Vector2>(); flameMesh.GetUVs(1, uv2);
            var n = flameMesh.normals;
            // cluster the triangles into four flames by position (k-means on the triangle centres, x/z)
            int triCount = tri.Length / 3;
            var centre = new Vector2[triCount];
            for (int i = 0; i < triCount; i++)
            {
                var p = (v[tri[i * 3]] + v[tri[i * 3 + 1]] + v[tri[i * 3 + 2]]) / 3f;
                centre[i] = new Vector2(p.x, p.z);
            }
            var seeds = new Vector2[4];
            seeds[0] = centre[0];
            for (int k = 1; k < 4; k++)
            {
                float best = -1; int bi = 0;
                for (int i = 0; i < triCount; i++)
                {
                    float d = float.MaxValue;
                    for (int s = 0; s < k; s++) d = Mathf.Min(d, (centre[i] - seeds[s]).sqrMagnitude);
                    if (d > best) { best = d; bi = i; }
                }
                seeds[k] = centre[bi];
            }
            var label = new int[triCount];
            for (int iter = 0; iter < 12; iter++)
            {
                var sum = new Vector2[4]; var cnt = new int[4];
                for (int i = 0; i < triCount; i++)
                {
                    int bk = 0; float bd = float.MaxValue;
                    for (int k = 0; k < 4; k++) { float d = (centre[i] - seeds[k]).sqrMagnitude; if (d < bd) { bd = d; bk = k; } }
                    label[i] = bk; sum[bk] += centre[i]; cnt[bk]++;
                }
                for (int k = 0; k < 4; k++) if (cnt[k] > 0) seeds[k] = sum[k] / cnt[k];
            }
            // which cluster is which fire: closest average vertex colour
            var avg = new Color[4]; var avgN = new int[4];
            for (int i = 0; i < triCount; i++)
                for (int j = 0; j < 3; j++) if (c.Length == v.Length) { avg[label[i]] += c[tri[i * 3 + j]]; avgN[label[i]]++; }
            var order = new int[4]; var used = new bool[4];
            for (int f = 0; f < 4; f++)
            {
                float bd = float.MaxValue; int bk = 0;
                for (int k = 0; k < 4; k++)
                {
                    if (used[k]) continue;
                    var a = avgN[k] > 0 ? avg[k] / avgN[k] : Color.white;
                    float d = (a.r - FlameOrder[f].r) * (a.r - FlameOrder[f].r) + (a.g - FlameOrder[f].g) * (a.g - FlameOrder[f].g) + (a.b - FlameOrder[f].b) * (a.b - FlameOrder[f].b);
                    if (d < bd) { bd = d; bk = k; }
                }
                used[bk] = true; order[f] = bk;
            }
            for (int f = 0; f < 4; f++)
            {
                int k = order[f];
                var map = new Dictionary<int, int>();
                var nv = new List<Vector3>(); var nc = new List<Color>(); var nuv = new List<Vector2>(); var nuv2 = new List<Vector2>(); var nn = new List<Vector3>(); var nt = new List<int>();
                Vector3 pivot = new Vector3(seeds[k].x, float.MaxValue, seeds[k].y);
                for (int i = 0; i < triCount; i++)
                {
                    if (label[i] != k) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int vi = tri[i * 3 + j];
                        if (!map.TryGetValue(vi, out int ni))
                        {
                            ni = nv.Count; map[vi] = ni;
                            nv.Add(v[vi]); pivot.y = Mathf.Min(pivot.y, v[vi].y);
                            if (c.Length == v.Length) nc.Add(c[vi]);
                            if (uv.Length == v.Length) nuv.Add(uv[vi]);
                            if (uv2.Count == v.Length) nuv2.Add(uv2[vi]);
                            if (n.Length == v.Length) nn.Add(n[vi]);
                        }
                        nt.Add(ni);
                    }
                }
                for (int i = 0; i < nv.Count; i++) nv[i] -= pivot;     // pivot at the flame root so it can grow from the wick
                var m = new Mesh { name = "EndingFlame_" + f };
                m.SetVertices(nv); if (nc.Count == nv.Count) m.SetColors(nc); if (nuv.Count == nv.Count) m.SetUVs(0, nuv);
                if (nuv2.Count == nv.Count) m.SetUVs(1, nuv2); if (nn.Count == nv.Count) m.SetNormals(nn);
                m.SetTriangles(nt, 0); m.RecalculateBounds();
                var fgo = new GameObject("EndingFlame_" + f);
                fgo.transform.SetParent(go.transform, false);
                fgo.transform.localPosition = pivot;
                fgo.AddComponent<MeshFilter>().sharedMesh = m;
                var r = fgo.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fgo.transform.localScale = Vector3.zero;
                flames.Add(fgo.transform);
            }
            flameSource.enabled = false;
            if (flameAura != null) flameAura.transform.localScale = Vector3.zero;
        }

        // ------------------------------------------------------------------------------------------ actors
        void SetupActors()
        {
            actors.Clear();
            var director = FindAnyObjectByType<BossDirector>();
            var friends = new List<BossActor>();
            if (director != null)
            {
                var bosses = new List<BossActor>(director.bosses);
                bosses.Sort((a, b) => a.order.CompareTo(b.order));
                for (int i = 0; i < bosses.Count; i++)
                {
                    var b = bosses[i];
                    if (b == null || b.cuteForm == null) continue;
                    if (!b.IsDefeated && forceCompanions) { b.Defeat(); if (i < director.seats.Count) b.SeatCute(director.seats[i]); }
                    if (b.IsDefeated) { b.cuteForm.gameObject.SetActive(true); friends.Add(b); }
                }
            }
            // seated rider -> standing elephant (hidden until it stands up)
            seatedRider = GameObject.Find("Elephant Travel/Circus Elephant");
            Vector3 seatPos = seatedRider != null ? seatedRider.transform.position : ringCentre;
            Quaternion seatRot = seatedRider != null ? seatedRider.transform.rotation : Quaternion.identity;
            float seatTop = seatPos.y;
            // the standing elephant is wider than the seat (ears 1.4 m): it appears at the launch with its feet just
            // above the coach top, so it never stands inside the coach
            var train = GameObject.Find("Elephant Travel/Winter Circus Train");
            if (train != null)
                foreach (var r in train.GetComponentsInChildren<Renderer>())
                    if (r.transform.parent == train.transform && Vector3.Distance(r.bounds.center, seatPos) < 1.2f) seatTop = Mathf.Max(seatTop, r.bounds.max.y);
            seatTop += 0.06f;
            if (standingElephantPrefab != null)
            {
                standingRoot = Instantiate(standingElephantPrefab).transform;
                standingRoot.name = "Ending Standing Elephant";
                standingRoot.localScale = Vector3.one * elephantScale;
                standingRoot.gameObject.SetActive(false);
                rig = new ElephantRig(standingRoot);
            }
            Vector3 fwd = seatRot * Vector3.forward; fwd.y = 0; fwd.Normalize();
            float trainYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;

            // the elephant: seated (rider) until T_Surprise, then the standing rig on the seat cushion
            if (standingRoot != null)
            {
                elephant = new Actor { name = "Elephant", t = standingRoot, isElephant = true, footOffset = rig.FootOffset * elephantScale };
                var seatStand = new Vector3(seatPos.x, seatTop, seatPos.z);
                elephant.segs.Add(new Seg { kind = Kind.Hold, t0 = 0, t1 = T_Leap, a = seatStand, yawA = trainYaw, yawB = trainYaw });
                // leap over the buffer onto the hall floor (apex clears the coach front and the buffer block)
                elephant.segs.Add(new Seg { kind = Kind.Jump, t0 = T_Leap, t1 = T_Leap + T_LeapDur, a = seatStand, b = elephantLanding, yawA = trainYaw, yawB = trainYaw, apex = 1.25f });
                float elephantSlot = RingS(90f);              // north side of the ring, facing the doorway (and the camera)
                elephant.ringSlot = elephantSlot;
                var slotPos = RingPoint(elephantSlot); slotPos.y = RingFootY(elephantSlot);
                float faceIn = YawTo(slotPos, ringCentre);
                elephant.segs.Add(new Seg { kind = Kind.Hold, t0 = T_Leap + T_LeapDur, t1 = T_Walk + 0.4f, a = elephantLanding, yawA = trainYaw, yawB = trainYaw });
                elephant.segs.Add(new Seg { kind = Kind.Path, t0 = T_Walk + 0.4f, t1 = T_Walk + 1.6f, path = new List<Vector3> { elephantLanding, slotPos } });
                elephant.segs.Add(new Seg { kind = Kind.Hold, t0 = T_Walk + 1.6f, t1 = T_Dance, a = slotPos, yawA = trainYaw, yawB = faceIn });
                elephant.segs.Add(new Seg { kind = Kind.Ring, t0 = T_Dance, t1 = T_DanceEnd, angA = elephantSlot, angB = elephantSlot - RingLength });
                elephant.segs.Add(new Seg { kind = Kind.Hold, t0 = T_DanceEnd, t1 = 999f, a = slotPos, yawA = faceIn, yawB = faceIn + 180f });
                actors.Add(elephant);
            }

            // friends: hop onto the platforms on both sides of the elephant, face it, then walk into the hall
            Vector3 right = seatRot * Vector3.right; right.y = 0; right.Normalize();
            // ring slots evenly spaced after the elephant's: k = 1 west, 2 south-west, 3 south-east, 4 east.
            // Friends on the right platform (x > 0) take the east side, the first to arrive takes the farther slot.
            float L = RingLength, se = RingS(90f);
            float[] slots = { se + 4 * L / 5, se + 1 * L / 5, se + 3 * L / 5, se + 2 * L / 5 };
            for (int i = 0; i < friends.Count && i < 4; i++)
            {
                var b = friends[i];
                var a = new Actor { name = b.bossId, t = b.cuteForm, footOffset = CuteFootOffset(b.cuteForm) };
                var seat = b.cuteForm.parent;
                float side = i % 2 == 0 ? 1f : -1f;
                float along = i < 2 ? 0.55f : -0.65f;
                var land = new Vector3(seatPos.x, platformY, seatPos.z) + right * (side * 1.85f) + fwd * along;
                float faceElephant = YawTo(land, new Vector3(seatPos.x, land.y, seatPos.z));
                float hop = T_HopOff + i * T_HopStagger;
                a.segs.Add(new Seg { kind = Kind.Seat, t0 = 0, t1 = hop, seat = seat });
                a.segs.Add(new Seg { kind = Kind.Jump, t0 = hop, t1 = hop + T_HopDur, a = Vector3.zero, b = land, yawA = trainYaw, yawB = faceElephant, apex = 0.75f, seat = seat });
                a.segs.Add(new Seg { kind = Kind.Hold, t0 = hop + T_HopDur, t1 = T_Walk + i * 0.35f, a = land, yawA = faceElephant, yawB = faceElephant });
                // walk: along the platform to its end, hop down to the walkway, up the three steps, to the ring slot
                float x = land.x;
                var slot = RingPoint(slots[i]); slot.y = RingFootY(slots[i]);
                var path = new List<Vector3>
                {
                    land,
                    new Vector3(x, platformY, 171.85f),
                    new Vector3(Mathf.Sign(x) * 1.05f, walkwayY, 172.75f),
                    new Vector3(Mathf.Sign(x) * 0.95f, stepY[0], stepFrontZ[0] + 0.25f),
                    new Vector3(Mathf.Sign(x) * 0.85f, stepY[1], stepFrontZ[1] + 0.25f),
                    new Vector3(Mathf.Sign(x) * 0.75f, stepY[2], stepFrontZ[2] + 0.30f),
                    slot
                };
                if (friendPaths != null && i < friendPaths.Length && friendPaths[i] != null && friendPaths[i].points.Length >= 2)
                {
                    path = new List<Vector3>(friendPaths[i].points);    // planned on the hall floor (A*, clearance for this friend)
                    path[0] = land; path[path.Count - 1] = slot;
                }
                a.segs.Add(new Seg { kind = Kind.Path, t0 = T_Walk + i * 0.35f, t1 = T_Birthday - 0.7f + i * 0.1f, path = path });
                a.segs.Add(new Seg { kind = Kind.Hold, t0 = T_Birthday - 0.7f + i * 0.1f, t1 = T_Dance, a = slot, yawA = YawTo(slot, ringCentre), yawB = YawTo(slot, ringCentre) });
                a.segs.Add(new Seg { kind = Kind.Ring, t0 = T_Dance, t1 = T_DanceEnd, angA = slots[i], angB = slots[i] - L });
                a.segs.Add(new Seg { kind = Kind.Hold, t0 = T_DanceEnd, t1 = 999f, a = slot, yawA = YawTo(slot, ringCentre), yawB = YawTo(slot, ringCentre) + 180f });
                a.ringSlot = slots[i];
                actors.Add(a);
            }
            foreach (var a in actors) { a.pos = a.t.position; a.yaw = a.t.eulerAngles.y; }
        }

        static float CuteFootOffset(Transform t)
        {
            var b = new Bounds(t.position, Vector3.zero); bool first = true;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return t.position.y - b.min.y;
        }

        // ring = ellipse, parameterised by arc length so neighbours stay evenly spaced while they circle
        float[] ringTheta; float ringLength;
        void BuildRing()
        {
            const int N = 720;
            var acc = new float[N + 1]; float prevX = ringHalfX, prevZ = 0f;
            for (int i = 1; i <= N; i++)
            {
                float th = i * Mathf.PI * 2f / N;
                float x = Mathf.Cos(th) * ringHalfX, z = Mathf.Sin(th) * ringHalfZ;
                acc[i] = acc[i - 1] + Mathf.Sqrt((x - prevX) * (x - prevX) + (z - prevZ) * (z - prevZ));
                prevX = x; prevZ = z;
            }
            ringLength = acc[N];
            ringTheta = new float[257];
            int j = 0;
            for (int k = 0; k <= 256; k++)
            {
                float target = ringLength * k / 256f;
                while (j < N && acc[j + 1] < target) j++;
                float w = (target - acc[j]) / Mathf.Max(1e-6f, acc[Mathf.Min(N, j + 1)] - acc[j]);
                ringTheta[k] = (j + w) * Mathf.PI * 2f / N;
            }
        }

        /// <summary>Point on the ring at arc length s (0 = +x side, counter-clockwise).</summary>
        public Vector3 RingPoint(float s)
        {
            if (ringTheta == null) BuildRing();
            float f = Mathf.Repeat(s, ringLength) / ringLength * 256f;
            int i = Mathf.Min(255, Mathf.FloorToInt(f));
            float th = Mathf.Lerp(ringTheta[i], ringTheta[i + 1], f - i);
            return ringCentre + new Vector3(Mathf.Cos(th) * ringHalfX, 0f, Mathf.Sin(th) * ringHalfZ);
        }

        float RingS(float thetaDeg)
        {
            if (ringTheta == null) BuildRing();
            float th = Mathf.Repeat(thetaDeg, 360f) * Mathf.Deg2Rad;
            for (int k = 0; k < 256; k++) if (ringTheta[k + 1] >= th) return ringLength * (k + Mathf.InverseLerp(ringTheta[k], ringTheta[k + 1], th)) / 256f;
            return 0f;
        }

        public float RingLength { get { if (ringTheta == null) BuildRing(); return ringLength; } }

        /// <summary>Feet height on the ring at arc length s: the floor, with a hop over every step it crosses.</summary>
        public float RingFootY(float s)
        {
            if (ringFloor == null || ringFloor.Length < 360) return ringCentre.y;
            if (ringTheta == null) BuildRing();
            float f = Mathf.Repeat(s, ringLength) / ringLength * 256f;
            int i = Mathf.Min(255, Mathf.FloorToInt(f));
            float deg = Mathf.Lerp(ringTheta[i], ringTheta[i + 1], f - i) * Mathf.Rad2Deg;
            float Floor(float d) => ringFloor[(Mathf.RoundToInt(d) % 360 + 360) % 360];
            float y = Floor(deg);
            const int W = 14;                                       // hop window (degrees) on each side of a step
            for (int k = -W; k < W; k++)
            {
                float a = Floor(deg + k), b = Floor(deg + k + 1);  // a step between deg+k and deg+k+1
                if (Mathf.Abs(a - b) < 0.05f) continue;
                float off = -(k + 0.5f);                            // where we are relative to that step (degrees)
                float w = Mathf.InverseLerp(-W, W, off);            // 0 = still on side a ... 1 = landed on side b
                float hop = Mathf.Lerp(a, b, Mathf.SmoothStep(0, 1, w)) + 4f * (Mathf.Abs(a - b) * 0.5f + 0.16f) * w * (1f - w);
                y = Mathf.Max(y, hop);
            }
            return y;
        }

        static float YawTo(Vector3 from, Vector3 to)
        {
            var d = to - from; d.y = 0;
            return d.sqrMagnitude < 1e-6f ? 0f : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        // ------------------------------------------------------------------------------------------ evaluate
        public void Evaluate(float t)
        {
            // flames: one by one with an overshoot "ignite", then the aura
            for (int f = 0; f < flames.Count; f++)
            {
                float k = Mathf.Clamp01((t - (T_Flame0 + f * T_FlameStep)) / 0.45f);
                float s = k <= 0 ? 0 : 1f + 0.35f * Mathf.Sin(k * Mathf.PI) * (1f - k);
                flames[f].localScale = Vector3.one * (k * s);
            }
            if (flameAura != null)
            {
                float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - (T_Flame0 + 4 * T_FlameStep)) / 0.8f));
                flameAura.transform.localScale = auraScale * k;
            }
            // the elephant stands up at T_Surprise
            bool standing = t >= T_Leap;
            if (seatedRider != null && seatedRider.activeSelf == standing) seatedRider.SetActive(!standing);
            if (standingRoot != null && standingRoot.gameObject.activeSelf != standing) standingRoot.gameObject.SetActive(standing);

            if (baked != null) { EvaluateBaked(t); return; }
            foreach (var a in actors) EvaluateActor(a, t);
            if (rig != null && standing) rig.Apply(t, elephant.speed, elephant.gaitPhase, Surprise(t), Cheer(t), Time.deltaTime > 0 ? Time.deltaTime : 0.02f);
            UpdateShots(t);
        }

        float Surprise(float t) => Mathf.Clamp01((t - T_Leap) / 0.15f) * (1f - Mathf.Clamp01((t - (T_Leap + T_LeapDur + 0.4f)) / 0.6f));
        float Cheer(float t) => (t >= T_Birthday && t < T_BirthdayEnd) || t >= T_Final + 1f ? 1f : 0f;

        void EvaluateActor(Actor a, float t)
        {
            Seg s = a.segs[a.segs.Count - 1];
            foreach (var g in a.segs) if (t >= g.t0 && t < g.t1) { s = g; break; }
            float u = s.t1 > s.t0 ? Mathf.Clamp01((t - s.t0) / (s.t1 - s.t0)) : 1f;
            Vector3 pos = a.pos; float yaw = a.yaw; float bounce = 0f; bool moving = false;
            switch (s.kind)
            {
                case Kind.Seat:
                    if (s.seat != null)
                    {
                        if (a.t.parent != s.seat) a.t.SetParent(s.seat, false);
                        a.t.localPosition = Vector3.zero; a.t.localRotation = Quaternion.identity;
                        // cheering in the seat: little hops
                        if (t >= T_Cheer)
                        {
                            float ph = (t - T_Cheer) * 9f + a.ringSlot * 1.3f;
                            a.t.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(ph)) * 0.10f);
                        }
                        a.pos = a.t.position; a.yaw = a.t.eulerAngles.y; a.lastPos = a.pos; a.lastT = t;
                        return;
                    }
                    break;
                case Kind.Hold:
                    pos = s.a + Vector3.up * a.footOffset;           // s.a is a feet position
                    yaw = Mathf.LerpAngle(s.yawA, s.yawB, Mathf.SmoothStep(0, 1, Mathf.Clamp01(u * 3f)));
                    if (Cheer(t) > 0) bounce = Mathf.Abs(Mathf.Sin((t - T_Birthday) * 8f + a.ringSlot * 1.3f)) * 0.12f;
                    break;
                case Kind.Jump:
                {
                    Vector3 from = s.seat != null ? s.seat.position : s.a;
                    if (s.seat != null && a.t.parent != null) a.t.SetParent(null, true);
                    // ballistic arc: crouch, launch, land (constant gravity between take-off and touch-down)
                    float e = u;
                    Vector3 p = Vector3.Lerp(from, s.b, e);
                    p.y = Mathf.Lerp(from.y, s.b.y, e) + 4f * s.apex * e * (1f - e);      // parabola: constant gravity
                    pos = p + Vector3.up * (s.seat != null ? CuteSeatToFoot(a, e) : a.footOffset);
                    yaw = Mathf.LerpAngle(s.yawA, s.yawB, Mathf.SmoothStep(0, 1, e));
                    moving = true;
                    break;
                }
                case Kind.Path:
                {
                    // arc-length along the path with ease in / ease out (accelerate, cruise, brake)
                    float total = 0; var len = new float[s.path.Count];
                    for (int i = 1; i < s.path.Count; i++) { total += Flat(s.path[i] - s.path[i - 1]); len[i] = total; }
                    float sx = EaseDistance(u) * total;
                    int k = 1; while (k < s.path.Count - 1 && len[k] < sx) k++;
                    float segLen = Mathf.Max(1e-4f, len[k] - len[k - 1]);
                    float w = Mathf.Clamp01((sx - len[k - 1]) / segLen);
                    Vector3 p0 = s.path[k - 1], p1 = s.path[k];
                    pos = Vector3.Lerp(p0, p1, w);
                    // a hop over every change of floor height (steps / platform edge)
                    float dy = p1.y - p0.y;
                    if (Mathf.Abs(dy) > 0.05f) pos.y = Mathf.Lerp(p0.y, p1.y, Mathf.SmoothStep(0, 1, w)) + 4f * (Mathf.Abs(dy) * 0.5f + 0.18f) * w * (1f - w);
                    pos += Vector3.up * a.footOffset;
                    var dir = p1 - p0; dir.y = 0;
                    if (dir.sqrMagnitude > 1e-6f) yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    moving = u < 1f;
                    break;
                }
                case Kind.Ring:
                {
                    float ang = Mathf.Lerp(s.angA, s.angB, EaseDistance(u));
                    var p = RingPoint(ang);
                    p.y = RingFootY(ang);
                    pos = p + Vector3.up * a.footOffset;
                    yaw = YawTo(p, ringCentre);                       // keep facing the centre (hand in hand)
                    moving = true;
                    break;
                }
            }
            // gait from the distance actually covered (no foot sliding: hops per metre are fixed)
            float dt = a.lastT >= 0 ? Mathf.Max(1e-4f, t - a.lastT) : 0.02f;
            float dist = Flat(pos - a.lastPos);
            a.speed = a.lastT >= 0 ? dist / dt : 0f;
            a.gaitPhase += dist * (a.isElephant ? 2.6f : 3.6f) * Mathf.PI;
            if (moving && !a.isElephant && s.kind != Kind.Jump) bounce = Mathf.Abs(Mathf.Sin(a.gaitPhase)) * Mathf.Clamp01(a.speed / 0.6f) * 0.10f;
            // turning: critically damped spring toward the wanted heading
            float target = a.yaw + Mathf.DeltaAngle(a.yaw, yaw);
            a.yaw = Mathf.SmoothDamp(a.yaw, target, ref a.yawVel, s.kind == Kind.Ring || s.kind == Kind.Jump ? 0.06f : 0.18f, Mathf.Infinity, dt);
            a.pos = pos;
            a.t.SetPositionAndRotation(pos + Vector3.up * bounce, Quaternion.Euler(0f, a.yaw, 0f));
            a.lastPos = pos; a.lastT = t;
        }

        // the friend's origin is its seat point; on the ground its feet go on the floor
        static float CuteSeatToFoot(Actor a, float e) => Mathf.Lerp(0f, a.footOffset, Mathf.SmoothStep(0, 1, e));

        static float Flat(Vector3 d) { d.y = 0; return d.magnitude; }

        // distance fraction for a move with smooth acceleration and braking (minimum-jerk profile)
        static float EaseDistance(float u) => u * u * u * (u * (u * 6f - 15f) + 10f);

        // ------------------------------------------------------------------------------------------ camera shots
        struct Shot { public float t0; public Vector3 posA, posB, lookA, lookB; public float fov; }
        Shot[] shots;

        void SetupShots()
        {
            Vector3 trainFront = seatedRider != null ? seatedRider.transform.position : new Vector3(0, 30.3f, 171.4f);
            shots = new[]
            {
                new Shot { t0 = 0f,          posA = new Vector3(0f, 34.4f, 177.6f),  posB = new Vector3(0f, 34.9f, 178.4f),  lookA = candleFocus + Vector3.down * 0.6f, lookB = candleFocus, fov = 38f },
                new Shot { t0 = T_Cheer - 0.3f, posA = new Vector3(-1.5f, 31.3f, 175.3f), posB = new Vector3(1.5f, 31.3f, 175.3f), lookA = trainFront + new Vector3(0, 0.2f, -1.6f), lookB = trainFront + new Vector3(0, 0.2f, -1.6f), fov = 55f },
                new Shot { t0 = T_HopOff + 0.9f, posA = new Vector3(0f, 31.2f, 174.9f), posB = new Vector3(0f, 31.0f, 174.4f), lookA = trainFront + new Vector3(0, 0.1f, -0.4f), lookB = trainFront + new Vector3(0, 0.15f, -0.2f), fov = 52f },
                new Shot { t0 = T_Surprise - 0.1f, posA = new Vector3(1.7f, 30.9f, 176.3f), posB = new Vector3(1.3f, 31.0f, 176.6f), lookA = trainFront + Vector3.up * 0.5f, lookB = elephantLanding + Vector3.up * 0.9f, fov = 50f },
                new Shot { t0 = T_Walk + 0.4f, posA = new Vector3(0f, 32.2f, 177.2f), posB = new Vector3(0f, 32.4f, 177.5f), lookA = new Vector3(0, 29.9f, 172.8f), lookB = ringCentre + Vector3.up * 0.4f, fov = 58f },
                new Shot { t0 = T_Birthday - 0.4f, posA = new Vector3(0f, 31.3f, 172.6f), posB = new Vector3(0f, 31.5f, 172.9f), lookA = ringCentre + Vector3.up * 0.9f, lookB = ringCentre + Vector3.up * 1.0f, fov = 50f },
                new Shot { t0 = T_Dance + 0.2f, posA = new Vector3(0f, 31.6f, 172.7f), posB = new Vector3(0f, 32.4f, 172.5f), lookA = ringCentre + Vector3.up * 0.6f, lookB = ringCentre + Vector3.up * 1.6f, fov = 52f },
                new Shot { t0 = T_Final + 0.6f, posA = new Vector3(0f, 32.4f, 172.5f), posB = new Vector3(0f, 32.8f, 172.3f), lookA = ringCentre + Vector3.up * 1.6f, lookB = new Vector3(0f, 33.6f, 181.0f), fov = 56f },
            };
            foreach (var c in shotCams) if (c != null) Destroy(c.gameObject);
            shotCams.Clear();
            for (int i = 0; i < shots.Length; i++)
            {
                var go = new GameObject("Ending Shot " + i);
                go.transform.SetParent(transform, false);
                var cm = go.AddComponent<CinemachineCamera>();
                cm.Lens.FieldOfView = shots[i].fov;
                cm.Lens.NearClipPlane = 0.05f;
                cm.Priority.Value = 0;
                shotCams.Add(cm);
            }
            var brain = handoff != null && handoff.GameCamera != null ? handoff.GameCamera.GetComponent<CinemachineBrain>() : null;
            if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.9f);
        }

        public int ShotAt(float t)
        {
            int idx = 0;
            for (int i = 0; i < shots.Length; i++) if (t >= shots[i].t0) idx = i;
            return idx;
        }

        public void ShotPose(int i, float t, out Vector3 pos, out Vector3 look, out float fov)
        {
            float t1 = i + 1 < shots.Length ? shots[i + 1].t0 + 1f : shots[i].t0 + 6f;
            float u = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - shots[i].t0) / Mathf.Max(0.1f, t1 - shots[i].t0)));
            pos = Vector3.Lerp(shots[i].posA, shots[i].posB, u);
            look = Vector3.Lerp(shots[i].lookA, shots[i].lookB, u);
            fov = shots[i].fov;
        }

        public int ShotCount => shots != null ? shots.Length : 0;

        void UpdateShots(float t)
        {
            if (shots == null) return;
            for (int i = 0; i < shots.Length; i++)
            {
                ShotPose(i, t, out var p, out var l, out _);
                shotCams[i].transform.SetPositionAndRotation(p, Quaternion.LookRotation(l - p, Vector3.up));
            }
            int s = ShotAt(t);
            if (s != activeShot)
            {
                for (int i = 0; i < shotCams.Count; i++) shotCams[i].Priority.Value = i == s ? 20 : 0;
                activeShot = s;
            }
        }

        // ------------------------------------------------------------------------------------------ read-only access for tests
        public int ActorCount => actors.Count;
        public void GetActor(int i, out string name, out Transform t, out float footOffset, out bool isElephant)
        {
            var a = actors[i]; name = a.name; t = a.t; footOffset = a.footOffset; isElephant = a.isElephant;
        }
        public static string PhaseAt(float t) =>
            t < T_Cheer - 0.3f ? "candles" : t < T_HopOff ? "cheer in seats" : t < T_HopOff + 4 * T_HopStagger + T_HopDur ? "friends hop off" :
            t < T_Surprise ? "birthday words" : t < T_Leap ? "surprise" : t < T_Leap + T_LeapDur ? "phanny steps out" : t < T_Birthday ? "walk to ring" :
            t < T_BirthdayEnd ? "happy birthday" : t < T_DanceEnd ? "ring dance" : "final";
        public bool IsSeatedPhase(int i, float t) => !actors[i].isElephant && t < T_HopOff + i * T_HopStagger;
        public bool IsStanding => Clock >= T_Leap;

        // ------------------------------------------------------------------------------------------ text (English only)
        public const string LineBirthday = "It's your birthday today.\nWe remembered all along!";
        public const string LineSurprise = "!!";
        public const string LineHappy = "Happy Birthday!";
        public const string Title = "Phanny's Surprise Party";   // our elephant is Phanny
        // the storybook's last line, over the ring dance just before the result (it answers the prologue's four little ones)
        public const string Narration = "And so six little friends gathered together, and Phanny had the warmest birthday ever!";
        static float T_Narration => T_Dance + 0.4f;
        public const string PlayAgain = "Play Again";

        void OnGUI()
        {
            if (!IsRunning || (candleShot && birthdayCandles) || (giftShop && (giftShop.IsOpen || giftShop.IsPresenting))) return;
            EnsureStyles();
            float t = Clock;
            var cam = handoff != null ? handoff.GameCamera : Camera.main;
            if (cam == null) return;
            // speech: the friends to the elephant
            if (t >= T_Speech0 && t < T_Speech1) Bubble(cam, GroupTop(false), LineBirthday, t - T_Speech0, T_Speech1 - t);
            if (t >= T_Surprise && t < T_Leap + 0.2f && seatedRider != null) Bubble(cam, seatedRider.transform.position + Vector3.up * 1.5f, LineSurprise, t - T_Surprise, T_Leap + 0.2f - t);
            if (t >= T_Birthday && t < T_BirthdayEnd) Bubble(cam, ringCentre + Vector3.up * 2.2f, LineHappy, t - T_Birthday, T_BirthdayEnd - t);
            float narrationEnd = Mathf.Min(T_Final, T_Narration + 4f);
            if (t >= T_Narration && t < narrationEnd && !(giftShop && giftShop.VisitFinished))
                NarrationCard(t - T_Narration, narrationEnd - t);
            if (t >= T_Final && showBuiltInResults)
            {
                float k = Mathf.Clamp01((t - T_Final) / 0.6f);
                int target = DiamondCollection.Collected;
                scoreShown = Mathf.RoundToInt(Mathf.Lerp(0, target, Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - T_Final - 0.3f) / 1.6f))));
                var c = GUI.color;
                GUI.color = new Color(1, 1, 1, k);
                float w = Screen.width, h = Screen.height;
                var title = new Rect(w * 0.08f, h * 0.10f, w * 0.84f, h * 0.16f);
                // pale pixel letters over the pastel hall: a one-pixel plum outline and a two-pixel drop shadow keep
                // the title readable on pink walls and balloons
                float px = Mathf.Max(2f, titleStyle.fontSize / 8f);          // one Silkscreen pixel
                GUI.Label(new Rect(title.x + 2 * px, title.y + 2 * px, title.width, title.height), Title, Shadowed(titleStyle));
                var outline = Outlined(titleStyle);
                for (int ox = -1; ox <= 1; ox++)
                    for (int oy = -1; oy <= 1; oy++)
                        if (ox != 0 || oy != 0) GUI.Label(new Rect(title.x + ox * px * 0.75f, title.y + oy * px * 0.75f, title.width, title.height), Title, outline);
                GUI.Label(title, Title, titleStyle);
                string counter = $"◆  Diamonds collected  {scoreShown} / {DiamondCollection.RouteTotal}";
                float width = Mathf.Min(w * .94f, Mathf.Max(w * .55f, scoreStyle.CalcSize(new GUIContent(counter)).x + 20));
                var box = new Rect((w - width) / 2, h * .70f, width, Mathf.Max(h * .10f, scoreStyle.CalcHeight(new GUIContent(counter), width)));
                GUI.Box(box, counter, scoreStyle);
                if (t >= T_Final + 1.6f && ShowcaseLeaderboard.LastResult == null)
                {
                    var btn = new Rect(w * 0.40f, h * 0.83f, w * 0.20f, h * 0.08f);
                    if (GUI.Button(btn, PlayAgain, buttonStyle)) PlayAgainNow();
                }
                GUI.color = c;
            }
        }

        // a wide storybook card near the bottom of the screen, fading in and out like the speech bubbles
        void NarrationCard(float since, float until)
        {
            float a = Mathf.Clamp01(since / 0.4f) * Mathf.Clamp01(until / 0.4f);
            float w = Screen.width, h = Screen.height;
            var box = new Rect(w * 0.14f, h * 0.74f, w * 0.72f, h * 0.17f);
            var c = GUI.color; GUI.color = new Color(1, 1, 1, a);
            narrationStyle.normal.textColor = Color.black;
            GUI.Box(box, Narration, narrationStyle);
            GUI.color = c;
        }

        Vector3 GroupTop(bool withElephant)
        {
            var p = Vector3.zero; int n = 0;
            foreach (var a in actors) if (!a.isElephant || withElephant) { p += a.t.position; n++; }
            return (n > 0 ? p / n : ringCentre) + Vector3.up * 1.6f;
        }

        void Bubble(Camera cam, Vector3 world, string text, float since, float until)
        {
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) return;
            float pop = Mathf.Clamp01(since / 0.25f) * Mathf.Clamp01(until / 0.25f);
            float s = Mathf.Lerp(0.6f, 1f, pop);
            var size = bubbleStyle.CalcSize(new GUIContent(text)) * s;
            float x = Mathf.Clamp(sp.x - size.x * 0.5f, 12, Screen.width - size.x - 12);
            float y = Mathf.Clamp(Screen.height - sp.y - size.y, 12, Screen.height - size.y - 12);
            var c = GUI.color; GUI.color = new Color(1, 1, 1, pop);
            var m = GUI.matrix;
            GUIUtility.ScaleAroundPivot(Vector2.one * s, new Vector2(x + size.x * 0.5f, y + size.y));
            GUI.Box(new Rect(x, y, size.x / s, size.y / s), text, bubbleStyle);
            GUI.matrix = m; GUI.color = c;
        }

        void EnsureStyles()
        {
            int fs = Mathf.Max(16, Mathf.RoundToInt(Screen.height / 26f));
            if (bubbleStyle != null && styleSize == fs) return;
            styleSize = fs;
            if (roundTex == null) roundTex = RoundedTexture(64, 22, new Color(1f, 0.97f, 1f, 0.94f), new Color(0.80f, 0.66f, 0.98f, 1f));
            var ink = new Color(0.36f, 0.24f, 0.52f);
            // fonts by purpose (GameFonts): the result title is Silkscreen; speech, score and the button are Cormorant
            // Garamond Bold - dark ink on the pale bubble keeps the serif readable over the bright party hall
            bubbleStyle = GameFonts.BodyStyle(GUI.skin.box, fs, true);
            bubbleStyle.alignment = TextAnchor.MiddleCenter; bubbleStyle.wordWrap = false;
            bubbleStyle.padding = new RectOffset(fs, fs, fs / 2, fs / 2); bubbleStyle.border = new RectOffset(24, 24, 24, 24);
            bubbleStyle.normal.background = roundTex; bubbleStyle.normal.textColor = ink;
            titleStyle = GameFonts.TitleStyle(GUI.skin.label, Mathf.RoundToInt(fs * 2.1f));
            titleStyle.alignment = TextAnchor.MiddleCenter; titleStyle.wordWrap = true;
            titleStyle.normal.textColor = new Color(1f, 0.93f, 0.98f);
            scoreStyle = new GUIStyle(bubbleStyle) { fontSize = GameFonts.BodySize(Mathf.RoundToInt(fs * 1.1f)) };
            buttonStyle = new GUIStyle(bubbleStyle) { fontSize = GameFonts.BodySize(fs) };
            narrationStyle = new GUIStyle(bubbleStyle) { wordWrap = true, fontSize = GameFonts.BodySize(Mathf.RoundToInt(fs * 1.05f)) };
            buttonStyle.hover.background = RoundedTexture(64, 22, new Color(1f, 0.86f, 0.94f, 0.98f), new Color(0.80f, 0.66f, 0.98f, 1f));
            buttonStyle.hover.textColor = ink;
            buttonStyle.active.background = buttonStyle.hover.background; buttonStyle.active.textColor = ink;
        }

        int styleSize;

        static GUIStyle Outlined(GUIStyle s)
        {
            var c = new GUIStyle(s);
            c.normal.textColor = new Color(0.40f, 0.24f, 0.58f, 1f);
            return c;
        }

        static GUIStyle Shadowed(GUIStyle s)
        {
            var c = new GUIStyle(s);
            c.normal.textColor = new Color(0.30f, 0.17f, 0.45f, 0.55f);
            return c;
        }

        static Texture2D RoundedTexture(int size, int radius, Color fill, Color edge)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x, x - (size - 1 - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y, y - (size - 1 - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius + 0.5f - d);
                    var col = d > radius - 3f ? edge : fill;
                    col.a *= a;
                    tex.SetPixel(x, y, col);
                }
            tex.Apply();
            return tex;
        }

        public void PlayAgainNow()
        {
            if (!IsRunning || Clock < T_Final) return;
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            if (scene.buildIndex < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene.buildIndex);
        }

        // ------------------------------------------------------------------------------------------ elephant rig
        // Procedural animation on the standing elephant's bones: two-legged walk / hop, arm swing, body bob,
        // surprise (trunk up, ears out) and cheering, with spring-damper follow-through on trunk, ears and tail.
        internal class ElephantRig
        {
            readonly Transform root;
            readonly Dictionary<string, Transform> b = new Dictionary<string, Transform>();
            readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
            public float FootOffset { get; }
            float trunkSpring, trunkVel, earSpring, earVel, lastSpeed;

            public ElephantRig(Transform root)
            {
                this.root = root;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("elephant_") && t.name.EndsWith("_bone")) { b[t.name.Substring(9, t.name.Length - 14)] = t; rest[t] = t.localRotation; }
                // feet height below the root at import scale (toe tips are the lowest points)
                float minY = 0f;
                foreach (var key in new[] { "l_Toe", "r_Toe" })
                    if (b.TryGetValue(key, out var toe)) minY = Mathf.Min(minY, root.InverseTransformPoint(toe.position).y);
                FootOffset = -minY;
            }

            void Rot(string name, Vector3 worldAxis, float degrees)
            {
                if (!b.TryGetValue(name, out var t)) return;
                var parent = t.parent;
                var axis = parent != null ? parent.InverseTransformDirection(worldAxis) : worldAxis;
                t.localRotation = Quaternion.AngleAxis(degrees, axis) * rest[t];
            }

            public void RaisePaws(float weight,float time)
            {
                if(weight<=0)return;
                foreach(string side in PawSides){
                    var shoulder=b[side+"Humerus"];
                    var paw=b[side+"Paw"];
                    float sign=Mathf.Sign(Vector3.Dot(shoulder.position-root.position,root.right));
                    Vector3 target=root.right*(sign*.88f)+root.up*(.75f+.17f*Mathf.Sin(time*7+sign*.4f))+root.forward*.64f;
                    var arc=Quaternion.FromToRotation(paw.position-shoulder.position,target);
                    shoulder.rotation=Quaternion.Slerp(Quaternion.identity,arc,weight)*shoulder.rotation;
                }
            }
            static readonly string[] PawSides={"l_","r_"};

            public void Apply(float time, float speed, float phase, float surprise, float cheer, float dt)
            {
                Vector3 right = root.right, fwd = root.forward;
                float walk = Mathf.Clamp01(speed / 0.8f);
                float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
                // legs: alternate swing, knee bends while the foot travels forward
                Rot("l_Femur", right, -22f * walk * s);
                Rot("r_Femur", right, 22f * walk * s);
                Rot("l_Tibia", right, 26f * walk * Mathf.Max(0, c));
                Rot("r_Tibia", right, 26f * walk * Mathf.Max(0, -c));
                // arms swing opposite to the legs; cheering = both arms up
                float armUp = Mathf.Max(cheer, surprise * 0.7f);
                Rot("l_Humerus", right, 18f * walk * s - 70f * armUp);
                Rot("r_Humerus", right, -18f * walk * s - 70f * armUp);
                // body: slight roll with the steps
                Rot("Spine1", fwd, 3f * walk * s);
                // follow-through: trunk lags the body's acceleration (spring-damper), plus the surprise lift
                float accel = (speed - lastSpeed) / Mathf.Max(1e-3f, dt);
                lastSpeed = speed;
                float k = 60f, d = 2f * Mathf.Sqrt(k) * 0.35f;              // under-damped: a little wobble
                trunkVel += (-k * trunkSpring - d * trunkVel - accel * 2.2f) * dt;
                trunkSpring += trunkVel * dt;
                float idle = Mathf.Sin(time * 1.7f) * 4f;
                float lift = -38f * surprise - 20f * cheer;
                for (int i = 1; i <= 7; i++)
                    Rot("Trunk" + i, right, (lift / 7f) * (i <= 3 ? 1.6f : 0.6f) + (trunkSpring * 1.5f + idle) * (i / 7f));
                // ears flap out on surprise / cheer, and bounce with the gait
                earVel += (-80f * earSpring - 6f * earVel + walk * 60f * s) * dt;
                earSpring += earVel * dt;
                float spread = 26f * Mathf.Max(surprise, cheer) + earSpring * 4f;
                Rot("l_Ear1", fwd, spread);
                Rot("r_Ear1", fwd, -spread);
                Rot("Tail1", root.up, Mathf.Sin(time * 4f) * (6f + 10f * cheer));
            }
        }
    }
}
