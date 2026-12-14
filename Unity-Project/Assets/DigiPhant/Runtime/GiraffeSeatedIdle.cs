using System;
using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
    [DefaultExecutionOrder(110), DisallowMultipleComponent]
    public sealed class GiraffeSeatedIdle : MonoBehaviour
    {
        [Serializable]
        sealed class Channel
        {
            [Tooltip("A nonzero seed replays the same shuffle. Seed changes take effect with the next bag.")]
            public int seed;
            [Range(0, 1.5f)] public float amplitude = 1f;
            [Range(-1, 1)] public float manualPose;
            [NonSerialized] IdleShuffle shuffle;
            [NonSerialized] int gesture;
            [NonSerialized] float time;

            public Channel(int seed) { this.seed = seed; }

            public Vector3 Sample(float dt, float period)
            {
                if (shuffle == null)
                {
                    shuffle = new IdleShuffle(5);
                    gesture = shuffle.Next(seed);
                }
                time += dt / period;
                while (time >= 1f)
                {
                    time -= 1f;
                    gesture = shuffle.Next(seed);
                }
                // Squared sine gives both zero displacement and zero velocity at each join.
                float phase = time * 2f * Mathf.PI;
                float pulse = .5f - .5f * Mathf.Cos(phase);
                float wave = pulse * Mathf.Sin(phase);
                float doubleBeat = pulse * Mathf.Sin(2f * phase);
                return gesture switch
                {
                    0 => new Vector3(pulse, .35f * wave, -.20f * wave),
                    1 => new Vector3(-.35f * wave, pulse, .30f * wave),
                    2 => new Vector3(-pulse, -.32f * wave, .55f * wave),
                    3 => new Vector3(.25f * pulse, -pulse, -.45f * wave),
                    _ => new Vector3(.55f * doubleBeat, .35f * wave, pulse)
                };
            }
        }

        internal struct Joint
        {
            public Transform bone;
            public Quaternion rest, axes, inverseAxes;

            public Joint(Transform bone, Quaternion rideAxes)
            {
                this.bone = bone;
                rest = bone.localRotation;
                axes = Quaternion.Inverse(bone.rotation) * rideAxes;
                inverseAxes = Quaternion.Inverse(axes);
            }

            public void Set(Vector3 degrees)
            {
                bone.localRotation = rest * axes * Quaternion.Euler(degrees) * inverseAxes;
            }
        }

        [SerializeField] DigiPhantLocomotion locomotion;
        [SerializeField] Channel ears = new(311), face = new(313), horns = new(317),
            shoulders = new(331), forelimbs = new(337);
        [SerializeField, Range(.25f, 2)] float tempo = 1f;
        [SerializeField, Range(0, 1), Tooltip("Limit right horn motion when enclosed by a hat.")]
        float rightHornTravel = .28f;
        [SerializeField] bool manual;
        [SerializeField] bool shuffleRideGestures;

        static readonly string[] Names = { "Ears", "Face", "Horns", "Shoulders", "Forelimbs" };
        static readonly float[] Periods = { 2.65f, 4.15f, 2.85f, 3.6f, 3.1f };
        static readonly string[] NeckNames = { "Neck Base", "Neck Base 2", "Neck Base 3",
            "Neck Mid", "Neck Mid 2", "Neck Mid 3", "Neck Upper", "Neck Upper 2", "Neck Upper 3" };
        readonly Joint[] neck = new Joint[9], ear = new Joint[2], horn = new Joint[2],
            shoulder = new Joint[2], arm = new Joint[2], hoof = new Joint[2];
        readonly Joint[] hindThigh = new Joint[2], hindHoof = new Joint[2];
        Joint body, head, jaw;
        readonly Vector3[] pose = new Vector3[5];
        Channel[] channels;
        float weight, breath, attentionWeight, attentionPhase, attentionSeed;
        bool bound, expanded;
        Vector3 mouthLocal;
        Vector2 lean, leanVelocity;
        Vector2 palmTarget;
        float palmUpdatedAt = float.NegativeInfinity;
        internal Vector2 PalmTarget
        {
            get => Time.realtimeSinceStartup-palmUpdatedAt < .4f ? palmTarget : Vector2.zero;
            set { palmTarget=value; palmUpdatedAt=Time.realtimeSinceStartup; }
        }
        internal Vector3 Mouth => jaw.bone.TransformPoint(mouthLocal);
        internal Vector3 SampleReach(float side)
        {
            var saved = lean;
            lean = Vector2.right * side;
            Apply(Vector4.zero);
            var position = Mouth;
            lean = saved;
            Apply(Vector4.zero);
            return position;
        }
        Transform seat;
        Vector3 seatAnchor;
        Quaternion seatAxes;
        CoasterRiderMotion rideMotion;
        CoasterRiderMotion.JointResponse torsoMotion, headMotion, earMotion, shoulderMotion, armMotion;

        void OnEnable()
        {
            channels = new[] { ears, face, horns, shoulders, forelimbs };
            var bones = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) bones.TryAdd(t.name, t);
            var required = new List<string>(NeckNames) { "Body", "Head", "Jaw" };
            foreach (var side in new[] { "L ", "R " })
                foreach (var joint in new[] { "Ear", "Horn", "Shoulder", "Forearm", "Fore hoof" })
                    required.Add(side + joint);
            foreach (var name in required)
            {
                if (bones.ContainsKey(name)) continue;
                Debug.LogError($"Missing seated giraffe joint '{name}' on {gameObject.name}.", this);
                return;
            }
            Vector3 up = (bones["Neck Base"].position - bones["Body"].position).normalized;
            Vector3 forward = (bones["L Fore hoof"].position + bones["R Fore hoof"].position) * .5f - bones["Body"].position;
            var axes = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up), up);
            seat = transform.parent;
            if (seat)
            {
                seatAnchor = seat.InverseTransformPoint(bones["Body"].position);
                seatAxes = Quaternion.Inverse(seat.rotation) * axes;
            }
            rideMotion = new CoasterRiderMotion();
            torsoMotion = headMotion = earMotion = shoulderMotion = armMotion = default;
            Joint Bind(string name) => new(bones[name], axes);
            for (int i = 0; i < neck.Length; i++) neck[i] = Bind(NeckNames[i]);
            body = Bind("Body");
            head = Bind("Head");
            jaw = Bind("Jaw");
            // Each FBX has a facial mesh centered at the mouth. Follow that point on the jaw.
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name == "Fine curved mouth opening" || r.name == "Mirrored felt nostrils and continuous smile")
                {
                    mouthLocal = jaw.bone.InverseTransformPoint(r.bounds.center);
                    break;
                }
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "L " : "R ";
                ear[i] = Bind(side + "Ear");
                horn[i] = Bind(side + "Horn");
                shoulder[i] = Bind(side + "Shoulder");
                arm[i] = Bind(side + "Forearm");
                hoof[i] = Bind(side + "Fore hoof");
                if (bones.TryGetValue(side + "Thigh", out var thigh)) hindThigh[i] = new Joint(thigh, axes);
                if (bones.TryGetValue(side + "Hind hoof", out var foot)) hindHoof[i] = new Joint(foot, axes);
            }
            bound = true;
        }

        void LateUpdate()
        {
            if (!bound) return;
            float dt = Time.deltaTime;
            bool atStation = locomotion && locomotion.UsesRail &&
                (Mathf.Abs(locomotion.CurrentSpeed)<.05f || WinterFairyTale.WFT_CutscenePlayer.Current);
            Vector2 targetLean = atStation ? Vector2.zero : PalmTarget;
            if (dt > 0) lean = Vector2.SmoothDamp(lean, targetLean, ref leanVelocity, .22f, 3.5f, dt);
            if (targetLean == Vector2.zero && lean.sqrMagnitude < .0001f)
                lean = leanVelocity = Vector2.zero;
            bool waiting = locomotion && locomotion.UsesRail && !locomotion.HasDeparted;
            float rideWeight = locomotion ? locomotion.PassengerMotionWeight : 1f;
            Vector3 load = rideMotion.Sample(seat, seatAnchor, seatAxes, locomotion, dt);
            // Side bends belong to the player. Keep ride sway small when that player releases.
            if (atStation) load = Vector3.zero;
            if (targetLean.sqrMagnitude < .01f)
            {
                load.x = Mathf.Clamp(load.x, -4f, 4f);
                load.z = Mathf.Clamp(load.z, -2f, 2f);
            }
            torsoMotion.Step(load * .16f, .16f, dt);
            headMotion.Step(load * 1.08f, .22f, dt);
            earMotion.Step(load * .94f, .28f, dt);
            shoulderMotion.Step(load * .31f, .14f, dt);
            armMotion.Step(load * .49f, .24f, dt);
            weight = Mathf.MoveTowards(weight, waiting ? 1f : Mathf.Lerp(.78f, .48f, rideWeight), dt / .20f);
            float step = dt * tempo;
            breath += step * 1.48f;
            float blend = 1f - Mathf.Exp(-dt * 16f);
            for (int i = 0; i < channels.Length; i++)
            {
                var c = channels[i];
                Vector3 autoPose = c.Sample(step, Periods[i]);
                Vector3 target = manual ? new Vector3(c.manualPose, c.manualPose, c.manualPose * .4f) : autoPose;
                pose[i] = Vector3.Lerp(pose[i], target * c.amplitude, blend);
            }
            Vector4 gesture = locomotion && locomotion.UsesRail
                ? rideMotion.SampleGesture(locomotion, ears.seed, dt, shuffleRideGestures) : Vector4.zero;
            bool onRail = locomotion && locomotion.UsesRail;
            float moving = onRail && locomotion.HasDeparted
                ? Mathf.InverseLerp(.15f, .85f, Mathf.Abs(locomotion.CurrentSpeed)) : 0f;
            attentionWeight = Mathf.MoveTowards(attentionWeight, moving, dt * 4f);
            if (onRail)
            {
                attentionPhase = locomotion.RailDistance * .037f;
                attentionSeed = ((uint)locomotion.railGestureSeed % 997u) * .13f
                    + ((uint)ears.seed % 251u) * .29f;
            }
            Apply(gesture * rideWeight, rideWeight);
        }

        float AttentionNoise(float channel, float phase) =>
            Mathf.Clamp01(Mathf.PerlinNoise(attentionSeed + channel, phase)) * 2f - 1f;

        Vector3 NeckAdjustment(int joint)
        {
            float phase = attentionPhase - joint * .027f;
            float tension = AttentionNoise(2f, phase);
            float lateral = AttentionNoise(8f, phase * .78f);
            float leverage = Mathf.Lerp(.42f, 1f, joint / (float)(neck.Length - 1));
            return new Vector3(tension * 1.15f, lateral * .48f, lateral * .95f)
                * (leverage * attentionWeight);
        }

        Vector3 EarAdjustment(int side)
        {
            float channel = 24f + side * 5.7f;
            float phase = attentionPhase * 1.48f;
            float swivel = AttentionNoise(channel, phase);
            float flick = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.12f, .58f, AttentionNoise(channel + 1.9f, phase * 1.34f)));
            float outward = side == 0 ? -1f : 1f;
            return new Vector3(3f * swivel - 4.5f * flick,
                outward * (6f * swivel + 7f * flick), outward * (2.5f * swivel - 4f * flick))
                * attentionWeight;
        }

        void Apply(Vector4 gesture, float strength = 1f)
        {
            float breathing = manual ? 0 : .32f * Mathf.Sin(breath) * face.amplitude;
            Vector3 look = Vector3.Scale(pose[1], new Vector3(3, 8, 3));
            // Diamonds are placed from the still, full-lean reach. While the rider leans out, hold the
            // neck steady against ride loads (loops pitch it up to ~30°) so the mouth stays on that line.
            float steady = 1f - .8f * Mathf.Clamp01(Mathf.Abs(lean.x) / .5f);
            body.Set(torsoMotion.Angle * (strength * steady) + Vector3.forward * (-8f * lean.x * strength));
            float phaseOffset = (face.seed % 37) * .27f;
            Vector3 headSway = manual ? Vector3.zero : new Vector3(
                1.8f * Mathf.Sin(breath * 1.12f + phaseOffset),
                2.4f * Mathf.Sin(breath * .83f + phaseOffset),
                .85f * Mathf.Sin(breath * .61f + phaseOffset));
            Vector3 idleLook = weight * (look + Vector3.right * breathing + headSway * face.amplitude);
            for (int j = 0; j < neck.Length; j++)
            {
                Vector3 adjustment = attentionWeight > 0f ? NeckAdjustment(j) : Vector3.zero;
                neck[j].Set(idleLook * (.018f + .007f * j)
                    + (strength * steady) * (headMotion.Angle * (.060f + .004f * j) + adjustment)
                    + strength * new Vector3(-lean.y * 4f, lean.x * 1.5f, -lean.x * (j == 0 ? 23f : 5.8f)));
            }

            Vector3 headAdjustment = Vector3.zero;
            if (attentionWeight > 0f)
            {
                // Let the head briefly steady itself as the neck flexes, then look aside.
                float nod = AttentionNoise(12f, attentionPhase * 1.13f);
                float glance = AttentionNoise(17f, attentionPhase * .84f);
                headAdjustment = new Vector3(3.2f * nod, 5.5f * glance, -1.8f * glance)
                    * attentionWeight - NeckAdjustment(neck.Length - 1) * 1.4f;
            }
            head.Set(idleLook + steady * (headMotion.Angle * (.22f * strength)
                + new Vector3(.55f, 3.8f, 1.1f) * gesture.x + headAdjustment * strength));
            jaw.Set(Vector3.right * (weight * 2.2f * pose[1].x));
            for (int i = 0; i < 2; i++)
            {
                float sign = i == 0 ? -1f : 1f;
                Vector3 e = pose[0], h = pose[2], s = pose[3], f = pose[4];
                Vector3 earAdjustment = attentionWeight > 0f ? EarAdjustment(i) : Vector3.zero;
                ear[i].Set(weight * new Vector3(3 * e.z, sign * (9 * e.x + 4 * e.y),
                    sign * (7 * e.y + 3 * e.z)) + strength * (earMotion.Angle * .62f + earAdjustment));
                horn[i].Set(weight * (i == 0 ? 1f : rightHornTravel) * new Vector3(3.4f * h.x, 1.6f * h.z, sign * 3.6f * h.y));
                Vector3 shrug = new(1.7f * s.x, sign * 1.8f * s.y, sign * 2.2f * s.z);
                float foreleg = Mathf.Max(0f, sign * gesture.z);
                float hindLeg = Mathf.Max(0f, sign * gesture.w);
                shoulder[i].Set(weight * shrug + shoulderMotion.Angle * strength +
                    new Vector3(1.45f, 0f, 1.15f) * (gesture.y * sign));
                Vector3 reach = new(1.8f * f.x, sign * 1.3f * f.y, sign * .85f * f.z);
                arm[i].Set(weight * (reach - .65f * shrug) + (armMotion.Angle - shoulderMotion.Angle) * strength + Vector3.right * (2.2f * foreleg));
                hoof[i].Set(weight * (-.55f * reach + Vector3.right * f.z) - armMotion.Angle * (.62f * strength) - Vector3.right * (1.3f * foreleg));
                if (hindThigh[i].bone) hindThigh[i].Set(Vector3.right * (.75f * hindLeg));
                if (hindHoof[i].bone) hindHoof[i].Set(-Vector3.right * (1.5f * hindLeg));
            }
        }

        void OnDisable()
        {
            if (!bound) return;
            PalmTarget = lean = leanVelocity = Vector2.zero;
            weight = attentionWeight = 0f;
            torsoMotion = headMotion = earMotion = shoulderMotion = armMotion = default;
            Apply(Vector4.zero);
            Array.Clear(pose, 0, pose.Length);
            bound = false;
        }

        public void DrawControls()
        {
            expanded = GUILayout.Toggle(expanded, gameObject.name.Replace("Circus ", "") + " | Seated idle", GUI.skin.button);
            if (!expanded) return;
            manual = GUILayout.Toggle(manual, "Manual pose");
            GUILayout.Label($"Idle speed  {tempo:F2}x");
            tempo = GUILayout.HorizontalSlider(tempo, .25f, 2f);
            for (int i = 0; i < channels.Length; i++)
            {
                var c = channels[i];
                GUILayout.Label($"{Names[i]}  {(manual ? c.manualPose : c.amplitude):F2}");
                if (manual) c.manualPose = GUILayout.HorizontalSlider(c.manualPose, -1f, 1f);
                else c.amplitude = GUILayout.HorizontalSlider(c.amplitude, 0, 1.5f);
            }
        }
    }
}
