using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DigiPhant
{
    // Finds the generated environment's own props (pines, mounds, lampposts...) in the loaded scene so TDF set
    // dressing and the 3D battle set reuse the exact same models and materials instead of shipping new assets.
    internal static class SceneKit
    {
        static readonly Dictionary<string, GameObject> templates = new();
        static Scene cachedScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { templates.Clear(); cachedScene = default; }

        static bool Matches(string name, string prefix)
        {
            if (!name.StartsWith(prefix)) return false;
            if (name.Length == prefix.Length) return true;
            if (name[prefix.Length] != '_' && name[prefix.Length] != ' ') return false;
            for (int i = prefix.Length + 1; i < name.Length; i++)
                if (!char.IsDigit(name[i]) && name[i] != '(' && name[i] != ')' && name[i] != ' ') return false;
            return true;
        }

        /// <summary>The first object in the active scene named <paramref name="prefix"/> (optionally with a number suffix).</summary>
        internal static GameObject Template(string prefix)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene != cachedScene) { templates.Clear(); cachedScene = scene; }
            if (templates.TryGetValue(prefix, out var found) && found) return found;
            found = null;
            var stack = new Stack<Transform>();
            foreach (var root in scene.GetRootGameObjects()) stack.Push(root.transform);
            while (stack.Count > 0 && !found)
            {
                var t = stack.Pop();
                if (Matches(t.name, prefix) && t.GetComponentInChildren<Renderer>(true)) { found = t.gameObject; break; }
                for (int i = 0; i < t.childCount; i++) stack.Push(t.GetChild(i));
            }
            templates[prefix] = found;
            return found;
        }

        internal static GameObject Clone(string prefix, Transform parent, Vector3 position, float yaw, float scale, int layer = -1)
        {
            var source = Template(prefix);
            if (!source) return null;
            var copy = Object.Instantiate(source, parent);
            copy.name = prefix;
            copy.SetActive(true);
            copy.transform.position = position;
            copy.transform.rotation = Quaternion.Euler(0, yaw, 0);
            copy.transform.localScale = source.transform.lossyScale * scale;
            foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.Destroy(behaviour);
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) Object.Destroy(collider);
            if (layer >= 0) SetLayer(copy, layer);
            return copy;
        }

        internal static void SetLayer(GameObject g, int layer)
        {
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>An unlit HDR glow material (bulbs, lanterns); bloom turns values above 1 into soft light.</summary>
        internal static Material Glow(Color c, float intensity)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(shader) { name = "TDF Glow" };
            var hdr = new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1);
            m.SetColor("_BaseColor", hdr);
            m.color = hdr;
            return m;
        }

        /// <summary>A lit material that borrows the scene's own snow look when the terrain is present.</summary>
        internal static Material Snow()
        {
            var terrain = Template("Terrain");
            var r = terrain ? terrain.GetComponentInChildren<Renderer>() : null;
            if (r && r.sharedMaterial) return r.sharedMaterial;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "TDF Snow" };
            m.SetColor("_BaseColor", new Color(.93f, .90f, 1f));
            m.SetFloat("_Smoothness", .25f);
            return m;
        }

        internal static float Hash(int n)
        {
            uint a = unchecked((uint)n * 747796405u + 2891336453u);
            a = ((a >> ((int)(a >> 28) + 4)) ^ a) * 277803737u;
            return ((a >> 22) ^ a) / 4294967296f;
        }
    }
}
