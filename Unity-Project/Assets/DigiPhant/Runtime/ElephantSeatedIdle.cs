using System;
using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
    internal sealed class ElephantSeatedIdle
    {
        const float ClipSeconds = 3f;
        const float DepartureFadeSeconds = .20f;

        readonly struct Profile
        {
            public readonly float Look, Nod, Sway, Curl, Flap, Paw, Toe, Tail;

            public Profile(float look, float nod, float sway, float curl, float flap, float paw, float toe, float tail)
            {
                (Look, Nod, Sway, Curl, Flap, Paw, Toe, Tail) = (look, nod, sway, curl, flap, paw, toe, tail);
            }
        }

        static readonly Profile[] Profiles =
        {
            new(1, .6f, 4.4f, 2.4f, 3.1f, .52f, .7f, 1.1f),
            new(9, 2.8f, 1.8f, 1.15f, 3.5f, .65f, .52f, 1.5f),
            new(2, .6f, 1, 1, 15.4f, .45f, .56f, 1),
            new(1.5f, .6f, .9f, .7f, 2.6f, 2.25f, 2.55f, 4.4f),
            new(5, 2, 3.2f, 2.1f, 9.5f, 1.15f, 1.35f, 2.7f)
        };

        readonly Transform rideSpace;
        readonly DigiPhantLocomotion locomotion;
        readonly Dictionary<string, Transform> bones = new();
        readonly List<(Transform bone, Quaternion rotation)> applied = new();
        readonly IdleShuffle shuffle = new(Profiles.Length);
        static readonly string[] Sides = { "l_", "r_" };
        readonly int seed;
        readonly CoasterRiderMotion rideMotion = new();
        CoasterRiderMotion.JointResponse torsoMotion, headMotion, earMotion, shoulderMotion, armMotion, trunkBaseMotion, trunkTipMotion;
        int clip = -1;
        float elapsed, clock, weight;

        public ElephantSeatedIdle(Transform model, Transform rideSpace, DigiPhantLocomotion locomotion, int seed)
        {
            this.rideSpace = rideSpace;
            this.locomotion = locomotion;
            this.seed = seed;
            const string prefix = "elephant_";
            const string suffix = "_bone";
            foreach (var bone in model.GetComponentsInChildren<Transform>(true))
                if (bone.name.StartsWith(prefix, StringComparison.Ordinal) && bone.name.EndsWith(suffix, StringComparison.Ordinal))
                    bones.TryAdd(bone.name.Substring(prefix.Length, bone.name.Length - prefix.Length - suffix.Length), bone);
        }

        public void Restore()
        {
            for (int i = applied.Count - 1; i >= 0; i--)
            {
                var (bone, rotation) = applied[i];
                if (bone) bone.localRotation = rotation;
            }
            applied.Clear();
        }

        public void Update(float dt)
        {
            if (!locomotion || !locomotion.UsesRail) return;
            bool departing = locomotion.HasDeparted;
            float activity = departing ? Mathf.Lerp(.76f, .52f, locomotion.PassengerMotionWeight) : 1f;
            weight = Mathf.MoveTowards(weight, activity, dt / DepartureFadeSeconds);
            Vector3 load = rideMotion.Sample(rideSpace, new Vector3(0f, .6f, 0f),
                Quaternion.identity, locomotion, dt);
            // The pelvis stays planted. Allow a little cloth and stuffing to lag behind the car.
            load *= .25f;
            torsoMotion.Step(load * .30f, .15f, dt);
            headMotion.Step(load * .78f, .20f, dt);
            earMotion.Step(load * 1.22f, .26f, dt);
            shoulderMotion.Step(load * .34f, .15f, dt);
            armMotion.Step(load * .47f, .23f, dt);
            Vector3 gravity = rideSpace.InverseTransformDirection(Physics.gravity);
            float droop = locomotion.HasDeparted ? Mathf.InverseLerp(0f, 9.81f, -gravity.y) * 1.5f : 0f;
            // The trunk hangs below its pivot, so it swings forward with the opposite pitch to the head.
            Vector3 trunkLoad = new Vector3(-load.x * .66f + droop, load.y * .42f, -load.z * .64f);
            trunkBaseMotion.Step(trunkLoad, .24f, dt);
            trunkTipMotion.Step(trunkLoad * 1.20f, .43f, dt);
            Vector4 gesture = rideMotion.SampleGesture(locomotion, seed == 0 ? 101 : seed, dt);
            if (clip < 0) clip = shuffle.Next(seed);
            clock += dt;
            elapsed += dt;
            while (elapsed >= ClipSeconds)
            {
                elapsed -= ClipSeconds;
                clip = shuffle.Next(seed);
            }
            Apply(clip, Profiles[clip], elapsed / ClipSeconds);
            ApplyRideMotion(gesture);
        }

        static float Pulse(float t, float start, float end, float cycles = 0f)
        {
            float u = (t - start) / (end - start);
            if (u <= 0f || u >= 1f) return 0f;
            float envelope = Mathf.Sin(Mathf.PI * u);
            return envelope * envelope * (cycles > 0f ? Mathf.Sin(2f * Mathf.PI * cycles * u) : 1f);
        }

        void Rotate(string name, float pitch = 0f, float roll = 0f, float yaw = 0f, float blend = -1f)
        {
            if (!bones.TryGetValue(name, out var bone)) return;
            applied.Add((bone, bone.localRotation));
            float amount = blend < 0f ? weight : blend * locomotion.PassengerMotionWeight;
            Quaternion delta = Quaternion.AngleAxis(yaw * amount, rideSpace.up)
                * Quaternion.AngleAxis(roll * amount, -rideSpace.forward)
                * Quaternion.AngleAxis(pitch * amount, rideSpace.right);
            bone.rotation = delta * bone.rotation;
        }

        void ApplyRideMotion(Vector4 gesture)
        {
            void Add(string bone, Vector3 angles) =>
                Rotate(bone, angles.x, -angles.z, angles.y, blend: 1f);

            Add("Spine1", torsoMotion.Angle * .24f);
            Add("Spine2", torsoMotion.Angle * .34f);
            Add("Spine3", torsoMotion.Angle * .42f);
            Vector3 headLag = headMotion.Angle - torsoMotion.Angle * .42f;
            Add("Neck", headLag * .32f);
            Add("Head", headLag * .68f + new Vector3(.7f, 3.5f, .9f) * gesture.x);
            for (int joint = 1; joint <= 7; joint++)
            {
                float along = (joint - 1f) / 6f;
                Vector3 swing = Vector3.Lerp(trunkBaseMotion.Angle, trunkTipMotion.Angle, along);
                Add($"Trunk{joint}", swing * Mathf.Lerp(.075f, .22f, along));
            }
            foreach (string side in Sides)
            {
                float sideSign = side == "l_" ? -1f : 1f;
                float foreleg = Mathf.Max(0f, sideSign * gesture.z);
                float hindLeg = Mathf.Max(0f, sideSign * gesture.w);
                Add(side + "Scapula", shoulderMotion.Angle + new Vector3(1.5f, 0f, 1.2f) * (gesture.y * sideSign));
                Add(side + "Humerus", armMotion.Angle - shoulderMotion.Angle + Vector3.right * (2.1f * foreleg));
                Add(side + "Radius", -armMotion.Angle * .45f - Vector3.right * (1.2f * foreleg));
                Add(side + "Paw", -armMotion.Angle * .30f);
                Add(side + "Tibia", Vector3.right * (.65f * hindLeg));
                Add(side + "Toe", -Vector3.right * (1.45f * hindLeg));
                for (int joint = 1; joint <= 4; joint++)
                    Add($"{side}Ear{joint}", earMotion.Angle * (joint == 1 ? .57f : .10f));
            }
        }

        void Apply(int clip, Profile profile, float t)
        {
            // The shared breathing phase continues through clip boundaries. Each gesture eases to neutral there.
            float breathing = Mathf.Sin(clock * (2f * Mathf.PI / 4.2f));
            float look = profile.Look * Pulse(t, .07f, .77f, 1.05f);
            float nod = profile.Nod * Pulse(t, .29f, .97f, 1.05f);
            float glance = 3.2f * Mathf.Sin(clock * 1.21f) + 1.1f * Mathf.Sin(clock * .63f);
            float smallNod = 2.3f * Mathf.Sin(clock * 1.67f + .4f);
            Rotate("Neck", .30f * breathing + smallNod * .3f, .12f * look, glance * .25f);
            Rotate("Head", nod + .42f * breathing + smallNod * .7f,
                .25f * look + .9f * breathing, look + glance * .75f);
            for (int j = 1; j <= 7; j++)
            {
                float delay = .014f * (j - 1);
                float swish = Pulse(t, .08f + delay, .86f + delay, 1.23f);
                float curl = Pulse(t, .40f + delay, .86f + delay);
                Rotate($"Trunk{j}", profile.Curl * curl * (.38f + j * .105f),
                    profile.Sway * swish * (.40f + j * .118f), .27f * swish);
            }
            ApplySide("l_", -1, clip, profile, t, breathing);
            ApplySide("r_", 1, clip, profile, t, breathing);
            if(locomotion.Shop && locomotion.Shop.HandlingStop)return;
            for (int j = 1; j <= 5; j++)
            {
                float delay = .016f * j;
                Rotate($"Tail{j}", yaw: profile.Tail * Pulse(t, .31f + delay, .83f + delay, 1.2f));
            }
        }

        static Vector2 ShoulderGesture(int clip, int side, float t)
        {
            float offset = side < 0 ? 0f : .27f;
            switch (clip)
            {
                case 0: // Let the shoulders follow the trunk's lateral sway.
                    float sway = side * Pulse(t, .13f, .82f, 1.15f);
                    return new Vector2(.45f * sway, 1.10f * sway);
                case 1: // Ease one shoulder forward as the head turns.
                    float turn = side * Pulse(t, .09f, .76f, 1.05f);
                    return new Vector2(1.65f * turn, -.60f * turn);
                case 2: // A small bilateral shrug on the first ear flap.
                    float shrug = Pulse(t, .19f, .48f) + .35f * Pulse(t, .52f, .78f);
                    return new Vector2(-.5f * shrug, 1.45f * shrug);
                case 3: // Shift weight over the front paws one side at a time.
                    float shift = Pulse(t, .12f + offset, .45f + offset);
                    return new Vector2(1.35f * shift, .75f * shift);
                default: // A compact shoulder roll, slightly staggered left to right.
                    float lag = side < 0 ? 0f : .09f;
                    return new Vector2(1.15f * Pulse(t, .26f + lag, .79f + lag, 1f),
                        1.05f * Pulse(t, .32f + lag, .77f + lag));
            }
        }

        void ApplySide(string side, int sign, int clip, Profile profile, float t, float breathing)
        {
            for (int j = 1; j <= 4; j++)
            {
                float lag = (sign > 0 ? .027f : 0f) + .012f * j;
                float flap = Pulse(t, .20f + lag, .43f + lag) + .61f * Pulse(t, .51f + lag, .73f + lag);
                float fold = sign * profile.Flap * flap * (j == 1 ? 1f : .39f);
                Rotate($"{side}Ear{j}", fold * .18f, fold * .24f, fold);
            }
            float when = sign < 0 ? .11f : .48f;
            float reach = profile.Paw * Pulse(t, when, when + .34f);
            Vector2 shoulder = ShoulderGesture(clip, sign, t);
            float lift = shoulder.y * sign;
            Rotate(side + "Scapula", .22f * breathing + shoulder.x, lift);
            // Counter-rotate the upper arm so most of the movement stays at the shoulder.
            Rotate(side + "Humerus", -.36f * reach - .78f * shoulder.x, .26f * sign * reach - .78f * lift);
            Rotate(side + "Radius", pitch: .16f * reach);
            Rotate(side + "Paw", -.16f * reach);
            if(locomotion.Shop && locomotion.Shop.HandlingStop)return;
            float toe = profile.Toe * Pulse(t, when + .04f, when + .37f);
            Rotate(side + "Femur", pitch: .35f * toe);
            Rotate(side + "Tibia", pitch: -.45f * toe);
            Rotate(side + "Toe", pitch: toe);
        }
    }
}
