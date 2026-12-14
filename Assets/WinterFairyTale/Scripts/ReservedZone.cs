// Winter Fairy Tale - marks space reserved for later content (ride corridor, station, boss arena).
// Only draws gizmos in the Scene view; it has no runtime cost and renders nothing in game.
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class ReservedZone : MonoBehaviour
    {
        public enum Kind { Path, Circle }

        public Kind kind = Kind.Circle;
        [TextArea(2, 6)] public string note;
        public Color color = new Color(0.3f, 0.9f, 1f, 0.8f);
        [Tooltip("Path: total corridor width in metres")] public float width = 12f;
        [Tooltip("Circle: radius in metres")] public float radius = 10f;
        public bool closedLoop = true;
        [Tooltip("Path points in world space (centre line on the ground)")]
        public List<Vector3> points = new List<Vector3>();

        void OnDrawGizmos()
        {
            Gizmos.color = color;
            if (kind == Kind.Circle)
            {
                DrawCircle(transform.position, radius);
                DrawCircle(transform.position + Vector3.up * 0.2f, radius * 0.98f);
                return;
            }
            if (points == null || points.Count < 2) return;
            int n = points.Count;
            int segs = closedLoop ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                Vector3 a = points[i], b = points[(i + 1) % n];
                Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * (width * 0.5f);
                Gizmos.DrawLine(a + Vector3.up * 0.3f, b + Vector3.up * 0.3f);
                Gizmos.DrawLine(a + side, b + side);
                Gizmos.DrawLine(a - side, b - side);
            }
        }

        void DrawCircle(Vector3 c, float r)
        {
            Vector3 prev = c + new Vector3(r, 0, 0);
            for (int i = 1; i <= 64; i++)
            {
                float a = i * Mathf.PI * 2f / 64f;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
        }
    }
}
