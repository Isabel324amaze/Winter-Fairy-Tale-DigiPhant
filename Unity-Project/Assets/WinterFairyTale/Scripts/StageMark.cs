// Winter Fairy Tale - a named spot the game side uses in the Snow Ridge levels (built by WFT_Builder_Levels).
// Where a character stands, where a head icon or a UI panel goes, a hiding place, a claw target, a gift slot ...
// The mark's transform is the spot (its +Z = the facing for characters and UI panels). Find one by name:
//   StageMark.Get("L1_Mark_Elephant").transform.position
// Gizmos only: nothing renders in the game. Every mark of a level sits under "Zone8_Levels/L<n>_.../Marks".
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class StageMark : MonoBehaviour
    {
        public enum Kind { Spot, Character, HeadIcon, UIPanel, Hide, Meet, Exit, Target, Obstacle, Slot, Landing }

        public Kind kind = Kind.Spot;
        [Tooltip("1 kitchen, 2 forest, 3 mine, 4 castle, 5 party")] public int level;
        [TextArea(2, 6)] public string note;
        [Tooltip("UI panel: width x height in metres, facing the mark's +Z toward the viewer")] public Vector2 size;
        [Tooltip("Free space around the spot (m): character footprint, target size, claw reach ...")] public float radius = 0.5f;

        static readonly Dictionary<string, StageMark> cache = new Dictionary<string, StageMark>();

        /// <summary>The mark with this name in the loaded scene (null when there is none).</summary>
        public static StageMark Get(string name)
        {
            StageMark m;
            if (cache.TryGetValue(name, out m) && m != null) return m;
            foreach (var x in FindObjectsByType<StageMark>(FindObjectsInactive.Include))
                if (x.name == name) { cache[name] = x; return x; }
            return null;
        }

        /// <summary>All marks of one level and kind, sorted by name.</summary>
        public static List<StageMark> All(int level, Kind kind)
        {
            var res = new List<StageMark>();
            foreach (var x in FindObjectsByType<StageMark>(FindObjectsInactive.Include)) if (x.level == level && x.kind == kind) res.Add(x);
            res.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return res;
        }

        static readonly Color[] kindColor =
        {
            new Color(1f, 1f, 1f), new Color(1f, 0.6f, 0.8f), new Color(1f, 0.9f, 0.3f), new Color(0.5f, 0.9f, 1f), new Color(0.7f, 0.5f, 1f),
            new Color(0.4f, 1f, 0.5f), new Color(1f, 0.5f, 0.2f), new Color(1f, 0.8f, 0.2f), new Color(0.5f, 0.5f, 0.55f), new Color(0.9f, 0.7f, 1f),
            new Color(1f, 0.75f, 0.4f),
        };

        void OnDrawGizmos()
        {
            Gizmos.color = kindColor[(int)kind];
            Vector3 p = transform.position;
            if (kind == Kind.UIPanel && size.x > 0f)
            {
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, size.y, 0.02f));
                Gizmos.DrawLine(Vector3.zero, Vector3.forward * -0.4f);
                Gizmos.matrix = Matrix4x4.identity;
                return;
            }
            Gizmos.DrawWireSphere(p, Mathf.Max(0.05f, radius));
            Gizmos.DrawLine(p, p + transform.forward * Mathf.Max(0.3f, radius * 1.5f));
        }
    }
}
