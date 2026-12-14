// Winter Fairy Tale - a walk / slide / spray path for the Snow Ridge levels (built by WFT_Builder_Levels).
// World-space points; Evaluate(distance) gives a point on the polyline (smoothed with Catmull-Rom) and its heading.
// Used for: the walk from the kitchen to the train, the campfire leading everyone out of the maze, the candle sliding
// down the cake, the water spray arc, the walk around the cake. Characters walking in single file use
// Evaluate(distance - k * spacing). 'width' is the free corridor the path was checked for (m).
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class StagePath : MonoBehaviour
    {
        [Tooltip("1 kitchen, 2 forest, 3 mine, 4 castle, 5 party")] public int level;
        [TextArea(2, 6)] public string note;
        public bool closedLoop;
        [Tooltip("Free corridor width the builder checked along the path (m)")] public float width = 1.2f;
        [Tooltip("Suggested speed (m/s) for the animation that follows it")] public float speed = 1.2f;
        public List<Vector3> points = new List<Vector3>();

        float[] cum;
        List<Vector3> dense;

        /// <summary>Total length of the smoothed path (m).</summary>
        public float Length { get { Build(); return cum[cum.Length - 1]; } }

        /// <summary>Point and heading at a distance along the path (clamped, or wrapped on a loop).</summary>
        public Vector3 Evaluate(float distance, out Vector3 forward)
        {
            Build();
            float L = cum[cum.Length - 1];
            if (closedLoop && L > 0f) { distance %= L; if (distance < 0f) distance += L; }
            distance = Mathf.Clamp(distance, 0f, L);
            int i = 1;
            while (i < cum.Length - 1 && cum[i] < distance) i++;
            float seg = Mathf.Max(1e-5f, cum[i] - cum[i - 1]);
            float t = (distance - cum[i - 1]) / seg;
            forward = (dense[i] - dense[i - 1]).normalized;
            return Vector3.Lerp(dense[i - 1], dense[i], t);
        }

        public Vector3 Evaluate(float distance) { Vector3 f; return Evaluate(distance, out f); }

        /// <summary>Call after changing 'points' at run time.</summary>
        public void Rebuild() { cum = null; }

        void Build()
        {
            if (cum != null && dense != null) return;
            dense = new List<Vector3>();
            int n = points.Count;
            if (n < 2) { dense.Add(n == 1 ? points[0] : transform.position); dense.Add(dense[0]); }
            else
            {
                int segs = closedLoop ? n : n - 1;
                for (int s = 0; s < segs; s++)
                {
                    Vector3 p0 = points[closedLoop ? (s - 1 + n) % n : Mathf.Max(0, s - 1)], p1 = points[s];
                    Vector3 p2 = points[(s + 1) % n], p3 = points[closedLoop ? (s + 2) % n : Mathf.Min(n - 1, s + 2)];
                    for (int k = 0; k < 8; k++)
                    {
                        float t = k / 8f, t2 = t * t, t3 = t2 * t;
                        dense.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                    }
                }
                dense.Add(closedLoop ? points[0] : points[n - 1]);
            }
            cum = new float[dense.Count];
            for (int i = 1; i < dense.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(dense[i - 1], dense[i]);
        }

        void OnValidate() { cum = null; }

        void OnDrawGizmos()
        {
            if (points == null || points.Count < 2) return;
            cum = null; Build();
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.9f);
            for (int i = 1; i < dense.Count; i++) Gizmos.DrawLine(dense[i - 1], dense[i]);
            Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.9f);
            foreach (var p in points) Gizmos.DrawWireSphere(p, 0.12f);
        }
    }
}
