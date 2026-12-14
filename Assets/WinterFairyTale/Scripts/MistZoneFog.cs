// Winter Fairy Tale - L2 v3: the misty forest's own fog. The scene's haze is almost clear (exp2 0.0016), so a camera
// inside the misty forest (the mist stop's seats, the campfire maze, the forest pickup) gets a thick lilac fog that
// grows as it goes in: the fog settings are changed right before each camera renders, from that camera's position, and
// put back right after it (scene view, preview captures, the ride camera and the in-world maze all see the same mist).
// The zone is a box (XZ) with a soft edge; inside the "deep" box the fog is at its thickest.
using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale
{
    [ExecuteAlways]
    public class MistZoneFog : MonoBehaviour
    {
        [Tooltip("XZ box (min x, min z, max x, max z) where the mist starts")] public Vector4 zone = new Vector4(58f, -58f, 130f, -4f);
        [Tooltip("XZ box where the mist is thickest")] public Vector4 deep = new Vector4(84f, -54f, 126f, -8f);
        [Tooltip("Metres over which the fog grows at the zone's edge")] public float edge = 10f;
        public Color fogColor = new Color(0.62f, 0.56f, 0.70f);
        [Tooltip("Exp2 density at the zone's edge (inside) and deep inside")] public float edgeDensity = 0.022f, deepDensity = 0.040f;
        [Tooltip("Cameras higher than this above the zone see less of it (overview shots)")] public float topY = 30f;

        [Tooltip("Optional approach corridor (XZ), where the canopy progressively cuts the daylight")]
        public Vector4 approach;
        public Light daylight;
        [Tooltip("Approach samples in world XZ; Y is canopy closure along the track.")]
        public Vector3[] canopyPath;
        static readonly int GiantCanopy = Shader.PropertyToID("_WFTGiantCanopy");
        [Tooltip("Baked skylight obstruction, canopy height, mist reach and ground elevation.")]
        public Texture2D skylightMap;
        public Vector4 skylightRect;
        static readonly int MapId = Shader.PropertyToID("_WFTForestSkylight");
        static readonly int RectId = Shader.PropertyToID("_WFTForestRect");
        float savedCanopy;
        float savedIntensity;
        Color savedAmbientSky, savedAmbientEquator, savedAmbientGround;
        Color savedDaylightColor;
        bool daylightChanged;
        bool changed;
        bool savedFog;
        FogMode savedMode;
        Color savedColor;
        float savedDensity;

        void OnEnable()
        {
            if (skylightMap)
            {
                Shader.SetGlobalTexture(MapId,skylightMap);
                Shader.SetGlobalVector(RectId,skylightRect);
            }
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            Restore();
            if (skylightMap && Shader.GetGlobalTexture(MapId)==skylightMap)
                Shader.SetGlobalVector(RectId,Vector4.zero);
        }

        static float Inside(Vector4 box, Vector3 p, float soft)
        {
            float d = Mathf.Min(Mathf.Min(p.x - box.x, box.z - p.x), Mathf.Min(p.z - box.y, box.w - p.z));
            return Mathf.Clamp01(d / Mathf.Max(0.01f, soft));
        }

        /// <summary>0 outside the misty forest, 1 deep inside (for a camera at p).</summary>
        public float Amount(Vector3 p)
        {
            float a = Inside(zone, p, edge);
            if (a <= 0f) return 0f;
            float high = Mathf.Clamp01(1f - (p.y - topY) / 25f);
            return a * high;
        }

        float OldGrowth(Vector3 eye)
        {
            if (canopyPath == null || canopyPath.Length < 2) return 0f;
            var p = new Vector2(eye.x, eye.z);
            float best = float.PositiveInfinity, closure = 0;
            for (int i = 1; i < canopyPath.Length; i++)
            {
                Vector3 a = canopyPath[i-1], b = canopyPath[i];
                var from = new Vector2(a.x, a.z);
                var span = new Vector2(b.x-a.x, b.z-a.z);
                float t = Mathf.Clamp01(Vector2.Dot(p-from, span) / Mathf.Max(.001f,span.sqrMagnitude));
                float distance = (p-from-span*t).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closure = Mathf.Lerp(a.y,b.y,t);
            }
            float fringe = 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,31,Mathf.Sqrt(best)));
            return closure * fringe * (1f - Mathf.InverseLerp(topY,topY+24,eye.y));
        }

        static readonly int HorizonHaze = Shader.PropertyToID("_WFTForestHorizonHaze");
        float savedHorizon;

        void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            if (!cam || !isActiveAndEnabled) return;
            var p=cam.transform.position;

            savedHorizon=Shader.GetGlobalFloat(HorizonHaze);
            if (!skylightMap || skylightRect.z<=0f)
            {
                ApplyLegacy(p);
                return;
            }

            float u=(p.x-skylightRect.x)/skylightRect.z, v=(p.z-skylightRect.y)/skylightRect.w;
            float wet=0f;
            if (u>=0 && u<=1 && v>=0 && v<=1)
            {
                var cell=skylightMap.GetPixelBilinear(u,v);
                float eyeHeight=p.y-(cell.a*64f-12f);
                float weather=cell.b*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-4f,-.7f,eyeHeight))*
                    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(18,48,eyeHeight)));
                wet=Mathf.SmoothStep(0,1,weather);
            }
            if (wet<.001f) return;
            var baseColor=RenderSettings.fogColor;
            var baseDensity=RenderSettings.fog && RenderSettings.fogMode==FogMode.ExponentialSquared ? RenderSettings.fogDensity : 0;
            var surfaceColor=Color.Lerp(baseColor,new Color(.225f,.285f,.34f),wet);
            float surfaceDensity=Mathf.Lerp(baseDensity,.049f,wet);

            // Direct light uses the trees' cast shadows. The material samples crown
            // obstruction at each surface; the camera only contributes distance haze.
            savedFog=RenderSettings.fog; savedMode=RenderSettings.fogMode;
            savedColor=RenderSettings.fogColor; savedDensity=RenderSettings.fogDensity;
            savedCanopy=Shader.GetGlobalFloat(GiantCanopy);
            changed=true;
            Shader.SetGlobalFloat(HorizonHaze,wet);
            RenderSettings.fogColor=surfaceColor;
            RenderSettings.fogDensity=surfaceDensity;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fog=true;
        }

        void ApplyLegacy(Vector3 p)
        {
            float a = Amount(p);
            float corridor = Inside(approach, p, 12f);
            float north = Mathf.InverseLerp(approach.y + 6f, -47f, p.z);
            float east = Mathf.InverseLerp(approach.x + 6f, 70f, p.x);
            float depth = Mathf.SmoothStep(0f, 1f, 0.56f * north + 0.44f * east);
            float canopy = corridor * depth * Mathf.Clamp01(1f - (p.y - topY) / 25f);
            a = Mathf.Max(Mathf.SmoothStep(0f, 1f, a), canopy);
            float oldGrowth = OldGrowth(p);
            if (canopyPath != null && canopyPath.Length > 1)
                oldGrowth = Mathf.Max(oldGrowth, Amount(p));
            a = Mathf.Max(a, oldGrowth);
            if (a <= 0.001f) return;
            savedCanopy = Shader.GetGlobalFloat(GiantCanopy);
            Shader.SetGlobalFloat(GiantCanopy, oldGrowth);
            if (daylight && approach.z > approach.x)
            {
                daylightChanged = true;
                savedIntensity = daylight.intensity;
                savedDaylightColor = daylight.color;
                savedAmbientSky = RenderSettings.ambientSkyColor;
                savedAmbientEquator = RenderSettings.ambientEquatorColor;
                savedAmbientGround = RenderSettings.ambientGroundColor;
                RenderSettings.ambientSkyColor = Color.Lerp(savedAmbientSky, new Color(0.29f, 0.35f, 0.53f), a);
                RenderSettings.ambientEquatorColor = Color.Lerp(savedAmbientEquator, new Color(0.32f, 0.35f, 0.52f), a);
                RenderSettings.ambientGroundColor = Color.Lerp(savedAmbientGround, new Color(0.28f, 0.32f, 0.48f), a);
                daylight.intensity *= Mathf.Lerp(1f, 0.25f, a);
                daylight.color = Color.Lerp(savedDaylightColor, new Color(0.58f, 0.65f, 0.91f), a);
            }
            if (daylightChanged && oldGrowth > 0f)
            {
                daylight.intensity = Mathf.Lerp(daylight.intensity, savedIntensity*.115f, oldGrowth);
                daylight.color = Color.Lerp(daylight.color, new Color(.53f,.67f,.87f), oldGrowth);
                RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, new Color(.14f,.21f,.31f), oldGrowth);
                RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, new Color(.12f,.16f,.23f), oldGrowth);
                RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, new Color(.13f,.16f,.21f), oldGrowth);
            }
            float d = Inside(deep, p, edge * 0.6f);
            savedFog = RenderSettings.fog; savedMode = RenderSettings.fogMode; savedColor = RenderSettings.fogColor; savedDensity = RenderSettings.fogDensity;
            changed = true;
            float target = Mathf.Lerp(edgeDensity, deepDensity, Mathf.Max(d, canopy * 0.32f));
            float baseD = savedFog && savedMode == FogMode.ExponentialSquared ? savedDensity : 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = Mathf.Max(baseD, Mathf.Lerp(baseD, target, a));
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity,.047f,oldGrowth*oldGrowth);
            var mist = Color.Lerp(fogColor, new Color(.13f,.19f,.27f), oldGrowth);
            RenderSettings.fogColor = Color.Lerp(savedFog ? savedColor : fogColor, mist, a);
        }

        void End(ScriptableRenderContext ctx, Camera cam) => Restore();

        void Restore()
        {
            if (daylightChanged)
            {
                daylightChanged = false;
                RenderSettings.ambientSkyColor = savedAmbientSky;
                RenderSettings.ambientEquatorColor = savedAmbientEquator;
                RenderSettings.ambientGroundColor = savedAmbientGround;
                if (daylight)
                {
                    daylight.intensity = savedIntensity;
                    daylight.color = savedDaylightColor;
                }
            }
            if (!changed) return;
            changed = false;
            Shader.SetGlobalFloat(GiantCanopy, savedCanopy);
            Shader.SetGlobalFloat(HorizonHaze, savedHorizon);
            RenderSettings.fog = savedFog; RenderSettings.fogMode = savedMode; RenderSettings.fogColor = savedColor; RenderSettings.fogDensity = savedDensity;
        }
    }
}
