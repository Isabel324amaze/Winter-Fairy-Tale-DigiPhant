using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale
{
    // A soft footprint also grounds the walkers on the castle's unlit painted floor.
    [DefaultExecutionOrder(900)]
    internal sealed class CastleContactShadow : MonoBehaviour
    {
        static Mesh disc;
        static Material ink;
        Transform source;
        float floor, radius;
        bool followHeight;

        internal static void Attach(Transform actor, Transform foot, float floorHeight, float width, bool useFootHeight = false)
        {
            if (!actor || !foot) return;
            if (!disc)
            {
                const int count = 40;
                var points = new Vector3[count + 1];
                var colors = new Color[count + 1];
                var triangles = new int[count * 3];
                colors[0] = new Color(1, 1, 1, .48f);
                for (int i = 0; i < count; i++)
                {
                    float angle = 2 * Mathf.PI * i / count;
                    points[i + 1] = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    triangles[3 * i + 1] = 1 + (i + 1) % count;
                    triangles[3 * i + 2] = i + 1;
                }
                disc = new Mesh {name = "Castle contact shadow", vertices = points, colors = colors, triangles = triangles};
                ink = new Material(Resources.Load<Shader>("BossBattle/CakeHallShadow"));
            }
            var go = new GameObject("Contact shadow") {layer = actor.gameObject.layer};
            go.transform.SetParent(actor, false);
            go.AddComponent<MeshFilter>().sharedMesh = disc;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var shadow = go.AddComponent<CastleContactShadow>();
            shadow.source = foot;
            shadow.floor = floorHeight;
            shadow.radius = width;
            shadow.followHeight = useFootHeight;
            shadow.LateUpdate();
        }

        void LateUpdate()
        {
            Vector3 p = source.position;
            transform.SetPositionAndRotation(new Vector3(p.x, (followHeight ? p.y : floor) + .018f, p.z), Quaternion.identity);
            float scale = Mathf.Max(.001f, transform.parent.lossyScale.x);
            transform.localScale = new Vector3(radius, 1, radius * .75f) / scale;
        }
    }
}
