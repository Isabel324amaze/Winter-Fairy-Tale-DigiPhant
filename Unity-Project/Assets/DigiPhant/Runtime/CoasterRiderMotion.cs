using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
    // Samples the passenger's seat, including its rotation and its offset on articulated cars.
    internal sealed class CoasterRiderMotion
    {
        Vector3 previousPosition, previousVelocity, filteredAcceleration;
        Quaternion previousRotation;
        bool hasPose, hasVelocity;
        int poseVersion = -1;
        float gestureWeight;
        readonly List<int> sectionChoices = new();
        IdleShuffle rideShuffle;
        int shuffleSeed;

        int ShuffledGesture(int section, int seed)
        {
            if (rideShuffle == null || seed != shuffleSeed)
            {
                shuffleSeed = seed;
                sectionChoices.Clear();
                rideShuffle = new IdleShuffle(GestureCombinations.Length);
            }
            // Cache by distance so reversing or seeking back replays the same section.
            while (sectionChoices.Count <= section)
                sectionChoices.Add(rideShuffle.Next(seed == 0 ? 1 : seed));
            return sectionChoices[section];
        }

        static readonly Vector4[] GestureCombinations =
        {
            new(1f, .65f, 0f, 0f), new(.4f, 1f, .7f, 0f),
            new(0f, .7f, 1f, .8f), new(.8f, 0f, .5f, 1f),
            new(.55f, .5f, .65f, .5f)
        };

        // The same seed and track position select the same gesture, independent of frame rate.
        public Vector4 SampleGesture(DigiPhantLocomotion ride, int riderSeed, float dt, bool shuffleGestures = false)
        {
            float moving = ride.HasDeparted ? Mathf.InverseLerp(.12f, .65f, Mathf.Abs(ride.CurrentSpeed)) : 0f;
            gestureWeight = Mathf.MoveTowards(gestureWeight, moving, dt * 5f);
            if (gestureWeight == 0f) return Vector4.zero;

            const float sectionLength = 32f;
            float distance = ride.RailDistance;
            int section = Mathf.FloorToInt(distance / sectionLength);
            uint hash = unchecked((uint)(ride.railGestureSeed * 73856093 ^ riderSeed * 19349663 ^ section * 83492791));
            hash = unchecked((hash ^ (hash >> 16)) * 0x7feb352du);
            hash = unchecked((hash ^ (hash >> 15)) * 0x846ca68bu);
            hash ^= hash >> 16;

            int choice = shuffleGestures
                ? ShuffledGesture(Mathf.Max(0, section), unchecked(ride.railGestureSeed * 397 ^ riderSeed))
                : (int)(hash % 7);
            if (choice >= GestureCombinations.Length) return Vector4.zero;
            float start = (hash >> 8 & 255) / 255f * .32f;
            float phase = (distance / sectionLength - section - start) / .64f;
            float side = (hash & 0x80) == 0 ? -1f : 1f;
            Vector4 pulses = new(
                Pulse(phase, 0f, .64f, true),
                Pulse(phase, .16f, .76f, true),
                Pulse(phase, .30f, .90f, false),
                Pulse(phase, .42f, 1f, false));
            return Vector4.Scale(pulses, GestureCombinations[choice]) * (side * gestureWeight);
        }

        static float Pulse(float phase, float start, float end, bool oscillate)
        {
            float t = (phase - start) / (end - start);
            if (t <= 0f || t >= 1f) return 0f;
            float envelope = Mathf.Sin(t * Mathf.PI);
            return envelope * envelope * (oscillate ? Mathf.Sin(t * 2f * Mathf.PI) : 1f);
        }

        public Vector3 Sample(Transform seat, Vector3 localAnchor, Quaternion localAxes, DigiPhantLocomotion ride, float dt)
        {
            if (!seat || !ride || !ride.UsesRail || dt <= 0f || dt > .12f)
            {
                hasPose = hasVelocity = false;
                filteredAcceleration = Vector3.zero;
                return Vector3.zero;
            }

            Vector3 position = seat.TransformPoint(localAnchor);
            Quaternion rotation = seat.rotation * localAxes;
            if (!hasPose || poseVersion != ride.RailPoseVersion)
            {
                poseVersion = ride.RailPoseVersion;
                hasPose = true;
                hasVelocity = false;
                previousPosition = position;
                previousRotation = rotation;
                filteredAcceleration = Vector3.zero;
                return Vector3.zero;
            }

            Vector3 velocity = (position - previousPosition) / dt;
            Vector3 acceleration = hasVelocity ? (velocity - previousVelocity) / dt : Vector3.zero;
            filteredAcceleration = Vector3.Lerp(filteredAcceleration, Vector3.ClampMagnitude(acceleration, 38f),
                1f - Mathf.Exp(-10f * dt));

            Quaternion delta = Quaternion.Inverse(previousRotation) * rotation;
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            Vector3 angularRate = axis * Mathf.DeltaAngle(0f, angle) / dt;
            previousPosition = position;
            previousVelocity = velocity;
            previousRotation = rotation;
            hasVelocity = true;

            if (!ride.HasDeparted) return Vector3.zero;

            Quaternion worldToSeat = Quaternion.Inverse(rotation);
            Vector3 gravity = worldToSeat * Physics.gravity;
            Vector3 inertia = -(worldToSeat * filteredAcceleration);
            Vector3 rotationLag = -Vector3.ClampMagnitude(angularRate, 250f) * .055f;

            // Keep the slope readable even when the coaster motor or brakes briefly oppose it.
            float pitch = Mathf.Clamp(gravity.z / 6f, -1f, 1f) * 29f
                + Mathf.Clamp(inertia.z * 1.05f + rotationLag.x, -12f, 12f);
            float roll = -(gravity.x + inertia.x) * 2.05f + rotationLag.z;
            return new Vector3(Mathf.Clamp(pitch, -38f, 38f),
                Mathf.Clamp(rotationLag.y, -13f, 13f), Mathf.Clamp(roll, -35f, 35f));
        }

        internal struct JointResponse
        {
            Vector3 velocity;
            public Vector3 Angle { get; private set; }

            public void Step(Vector3 target, float seconds, float dt)
            {
                if (dt <= 0f) return;
                Angle = Vector3.SmoothDamp(Angle, target, ref velocity, seconds, 180f, dt);
            }
        }
    }
}
