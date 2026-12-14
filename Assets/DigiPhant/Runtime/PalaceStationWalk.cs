using System;
using UnityEngine;

namespace DigiPhant
{
    internal static class PalaceStation
    {
        internal const float Threshold = -125.19f;
        internal static float Edge(float x) => -122.28f - .357f * x;
        static float OriginalEdge(float x) => -117.64f - .357f * x;

        static float WalkwayScale(float x) => (Edge(x) - Threshold) / (OriginalEdge(x) - Threshold);

        internal static float Ground(Vector3 point)
        {
            float sourceZ = Threshold + (point.z - Threshold) / WalkwayScale(point.x);
            return 2.17f + .48f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-125.12f, -119.65f, sourceZ));
        }
    }

    internal sealed class PalaceStationWalk
    {
        readonly Vector3[] samples = new Vector3[65];
        readonly float[] lengths = new float[65];
        internal float Length => lengths[lengths.Length - 1];

        internal PalaceStationWalk(Vector3 start, Vector3 door, Vector3 end)
        {
            // Steer toward the middle of the doorway while there is still room inside to turn.
            Vector3 first = new Vector3(door.x - .3f, start.y, start.z + .16f);
            Vector3 second = door - Vector3.forward * 1.35f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)(samples.Length - 1);
                float reverse = 1f - t;
                Vector3 point = reverse * reverse * reverse * start + 3f * reverse * reverse * t * first
                              + 3f * reverse * t * t * second + t * t * t * end;
                point.y = PalaceStation.Ground(point);
                samples[i] = point;
                if (i > 0) lengths[i] = lengths[i - 1] + Vector3.Distance(samples[i - 1], point);
            }
        }

        internal Vector3 At(float distance)
        {
            float clamped = Mathf.Clamp(distance, 0, Length);
            int index = Array.BinarySearch(lengths, clamped);
            if (index >= 0) return samples[index];
            index = ~index;
            float weight = Mathf.InverseLerp(lengths[index - 1], lengths[index], clamped);
            return Vector3.Lerp(samples[index - 1], samples[index], weight);
        }

        internal Vector3 Direction(float distance) =>
            Vector3.ProjectOnPlane(At(distance + .08f) - At(distance - .08f), Vector3.up).normalized;
    }
}
