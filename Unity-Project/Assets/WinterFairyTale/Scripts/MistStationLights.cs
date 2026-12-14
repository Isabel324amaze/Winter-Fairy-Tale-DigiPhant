using UnityEngine;

namespace WinterFairyTale
{
    [DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
    public sealed class MistStationLights : MonoBehaviour
    {
        const int RoofSlot = 2, BulbsSlot = 4;
        const float SensorLead = 12f, DepartureClearance = 10f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color UnlitGlass = new Color(.11f, .085f, .073f);
        public const int LampCount = 3;
        public static float LampOffset(int index, float halfLength) => (index - 1) * .77f * halfLength;

        readonly Light[] ceilingLights = new Light[LampCount];
        BossDirector trains;
        Renderer platform;
        MaterialPropertyBlock bulbs;
        Color litGlass;
        float approach, clear, fade;

        void Awake()
        {
            var track = GetComponentInParent<CoasterTrack>();
            trains = track ? track.GetComponent<BossDirector>() : null;
            if (!trains) { enabled = false; return; }
            var station = track.sections.Find(s => s.label == "Station_MistDrop");
            if (station.end <= station.start) { enabled = false; return; }
            approach = station.start - SensorLead;
            clear = station.end + DepartureClearance;
            platform = GetComponent<MeshRenderer>();
            bulbs = new MaterialPropertyBlock();
            litGlass = platform.sharedMaterials[BulbsSlot].GetColor(BaseColor);

            // Roof and fittings share the station mesh. Use its crown and the same
            // spacing as the model so each light sits immediately below its glass.
            var mesh = GetComponent<MeshFilter>().sharedMesh;
            var roof = mesh.GetSubMesh(RoofSlot).bounds;
            track.Evaluate((station.start + station.end) * .5f, out _, out var frame);
            var along = transform.InverseTransformDirection(frame * Vector3.forward);
            along = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
            float halfLength = 0f;
            var vertices = mesh.vertices;
            foreach (int index in mesh.GetTriangles(RoofSlot))
            {
                var v = vertices[index];
                if (Mathf.Abs(v.y - roof.max.y) < .005f)
                    halfLength = Mathf.Max(halfLength, Mathf.Abs(Vector3.Dot(v - roof.center, along)));
            }
            var lens = new Vector3(roof.center.x, roof.max.y - 1.15f, roof.center.z);
            for (int i = 0; i < ceilingLights.Length; i++)
            {
                var lamp = new GameObject("Vault pendant " + (i + 1)).AddComponent<Light>();
                lamp.transform.SetParent(transform, false);
                lamp.transform.localPosition = lens + along * LampOffset(i, halfLength);
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, .83f, .65f);
                lamp.range = 9f;
                lamp.renderMode = LightRenderMode.ForcePixel;
                ceilingLights[i] = lamp;
            }
            Apply(0f);
        }

        void LateUpdate()
        {
            bool occupied = trains.TrainS >= approach && trains.TrainS <= clear;
            float next = Mathf.MoveTowards(fade, occupied ? 1f : 0f,
                Time.deltaTime / (occupied ? 1.35f : 2.2f));
            if (next == fade) return;
            fade = next;
            Apply(Mathf.SmoothStep(0f, 1f, fade));
        }

        void Apply(float t)
        {
            // The pendants, entrance star and festoon bulbs share this slot. Other
            // stations and path lights use the same material, so override it locally.
            platform.GetPropertyBlock(bulbs, BulbsSlot);
            bulbs.SetColor(BaseColor, Color.Lerp(UnlitGlass, litGlass, t));
            platform.SetPropertyBlock(bulbs, BulbsSlot);
            foreach (var lamp in ceilingLights)
            {
                lamp.intensity = 12f * t;
                lamp.enabled = t > 0f;
            }
        }

        void OnDisable()
        {
            if (!platform) return;
            fade = 0f;
            Apply(0f);
        }
    }
}
