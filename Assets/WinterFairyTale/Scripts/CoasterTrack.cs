// Winter Fairy Tale - roller coaster track data (runtime).
// Filled by the editor generator (WFT_Builder_Coaster) from a JSON track file.
// Holds the evenly spaced centre line and the track "up" vector at every sample, so a train
// can follow the track with Evaluate(s). SampledLength / ConstrainDistance / the smoothed tangent come from the
// DigiPhant team's copy of this file (same GUID), so their rider scripts (DigiPhantLocomotion) run on our track.
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class CoasterTrack : MonoBehaviour
    {
        [Tooltip("JSON file this track was generated from")] public string sourceFile;
        public bool closedLoop = true;
        [Tooltip("Distance between samples in metres")] public float spacing = 0.5f;
        [Tooltip("Total track length in metres")] public float length;
        [Tooltip("Track centre line (midpoint between the running rails), world space")]
        public List<Vector3> points = new List<Vector3>();
        [Tooltip("Track up vector (perpendicular to the rails plane) at each sample, world space")]
        public List<Vector3> ups = new List<Vector3>();
        [Tooltip("Estimated train speed at each sample (m/s), from the generator's energy model")]
        public List<float> speeds = new List<float>();

        [System.Serializable]
        public struct Section
        {
            [Tooltip("station / lift / launch / brake / stop")] public string kind;
            public string label;
            [Tooltip("id of the boss waiting at this station (coal / candle / ghost / giant), empty = none")] public string boss;
            [Tooltip("arc length in metres")] public float start, end;
            [Tooltip("where the boss stands: centre of the boss stage beside the track, or the floor spot of a stage-less station (zero if none)")] public Vector3 stagePosition;
        }

        [Header("Sections in ride order (stations, lifts, launches, brakes, boss stops)")]
        public List<Section> sections = new List<Section>();

        [Header("First section of each kind (arc length in metres)")]
        public float stationStart, stationEnd;
        public float liftStart, liftEnd;
        public float brakeStart, brakeEnd;

        /// <summary>Length of the sampled centre line in metres (the DigiPhant rider scripts use this).</summary>
        public float SampledLength => Mathf.Max(0, points.Count - (closedLoop ? 0 : 1)) * spacing;

        /// <summary>Wraps (closed loop) or clamps (one-way track) an arc length onto the track.</summary>
        public float ConstrainDistance(float distance)
        {
            float total = SampledLength;
            return closedLoop && total > 0 ? Mathf.Repeat(distance, total) : Mathf.Clamp(distance, 0, total);
        }

        /// <summary>Position and orientation (forward = direction of travel, up = track up) at arc length s.
        /// The forward vector blends the neighbouring segment tangents so the orientation turns smoothly
        /// instead of stepping every sample (the DigiPhant riders and cape react to the train's rotation).</summary>
        public void Evaluate(float s, out Vector3 position, out Quaternion rotation)
        {
            int n = points.Count;
            if (n < 2 || spacing <= 0) { position = transform.position; rotation = Quaternion.identity; return; }
            s = ConstrainDistance(s);
            float f = s / spacing;
            int i0 = Mathf.Min(Mathf.FloorToInt(f), closedLoop ? n - 1 : n - 2);
            int i1 = closedLoop ? (i0 + 1) % n : i0 + 1;
            float t = f - i0;
            position = Vector3.Lerp(points[i0], points[i1], t);
            int previous = closedLoop ? (i0 + n - 1) % n : Mathf.Max(0, i0 - 1);
            int following = closedLoop ? (i1 + 1) % n : Mathf.Min(n - 1, i1 + 1);
            Vector3 startTangent = (points[i1] - points[previous]).normalized;
            Vector3 endTangent = (points[following] - points[i0]).normalized;
            Vector3 fwd = Vector3.Slerp(startTangent, endTangent, t);
            Vector3 up = Vector3.Slerp(ups[i0], ups[i1], t);
            rotation = fwd.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(fwd, up) : Quaternion.identity;
        }

        /// <summary>Arc length of the track point nearest to a world position. Pass the previous result as 'hint' to
        /// search only around it (fast, and unambiguous where the track passes over itself); hint &lt; 0 searches everything.</summary>
        public float NearestS(Vector3 world, float hint = -1f)
        {
            int n = points.Count;
            if (n == 0) return 0f;
            int from = 0, to = n - 1;
            if (hint >= 0f)
            {
                int c = Mathf.Clamp(Mathf.RoundToInt(hint / spacing), 0, n - 1), w = Mathf.CeilToInt(40f / spacing);
                from = Mathf.Max(0, c - w); to = Mathf.Min(n - 1, c + w);
            }
            int best = from; float bd = float.MaxValue;
            for (int i = from; i <= to; i++)
            {
                float d = (points[i] - world).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            if (hint >= 0f && bd > 100f) return NearestS(world, -1f);   // more than 10 m off the hinted stretch: the train was teleported / reset
            return best * spacing;
        }

        public float SpeedAt(float s)
        {
            if (speeds.Count == 0) return 0f;
            int i = Mathf.Clamp(Mathf.RoundToInt((closedLoop ? Mathf.Repeat(s, speeds.Count * spacing) : s) / spacing), 0, speeds.Count - 1);
            return speeds[i];
        }

        void OnDrawGizmosSelected()
        {
            if (points == null || points.Count < 2) return;
            Gizmos.color = new Color(1f, 0.55f, 0.85f, 1f);
            int n = points.Count;
            for (int i = 0; i < n - 1; i += 2) Gizmos.DrawLine(points[i], points[Mathf.Min(i + 2, n - 1)]);
            if (closedLoop) Gizmos.DrawLine(points[n - 1], points[0]);
            Gizmos.color = new Color(1f, 0.35f, 0.45f, 1f);
            if (sections != null)
                foreach (var s in sections)
                    if (s.kind == "stop" && s.stagePosition != Vector3.zero) Gizmos.DrawWireSphere(s.stagePosition + Vector3.up, 1.5f);
            Gizmos.color = new Color(0.4f, 1f, 0.6f, 1f);
            if (ups != null && ups.Count == n)
                for (int i = 0; i < n; i += 20) Gizmos.DrawLine(points[i], points[i] + ups[i] * 2f);
        }
    }
}
