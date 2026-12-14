using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DigiPhant
{
    // TDF frame budget: a steady, high frame rate on an M4 Max / M5 Pro MacBook, with CPU and GPU time left over for the
    // camera tracking (bridge.py runs MediaPipe on the same machine). Added at Play time; no scene, asset or locked
    // gesture file is edited, and everything is put back when Play stops.
    //  * Frame pacing: at most 100 frames a second, on purpose a little below a 120 Hz ProMotion screen so the
    //    tracking always has spare time. A 60 Hz projector or TV is synced to (VSync). Before, the game ran uncapped
    //    with VSync off: the GPU sat at 100 %, frames arrived unevenly and the machine heated up and throttled,
    //    which also slowed the tracking.
    //  * Render size: on a Max / Ultra chip the 3D world is drawn at full screen resolution with an 8192 sun shadow map
    //    (twice as crisp as the project's 4096). On other chips it is drawn at no more than about 2880 x 1800 and
    //    upscaled with FSR (80 % on a 16-inch Retina panel). The HUD, the fight picture and the camera preview are
    //    always drawn at full screen resolution.
    //  * Fights: the boss fight covers the whole screen, so while it shows, the world camera behind it skips the scene
    //    and its post-processing. It used to draw the whole world, sun shadows and SSAO every frame underneath.
    // F8 in Play mode switches the budget off and on for comparison.
    [DefaultExecutionOrder(-30000)]
    internal sealed class FrameBudget : MonoBehaviour
    {
        // Max / Ultra chips (M4 Max ...) have the GPU for the full Retina picture and a sharper sun shadow map.
        // Other chips (M5 Pro ...) draw the world at up to about 2880 x 1800 and upscale it.
        const int SmallGpuPixelBudget = 2880 * 1800;
        const int BigGpuShadowMap = 8192;
        const float MinScale = .75f;
        const int MaxFps = 100;
        internal static bool Enabled = true;
        bool bigGpu;
        int savedShadowMap;

        UniversalRenderPipelineAsset asset;
        float savedScale;
        UpscalingFilterSelection savedFilter;
        int savedVSync, savedTarget;
        (bool, int, int, float, int, int)? reported;
        Camera[] cameras = new Camera[32];
        readonly List<(Camera cam, int mask, UniversalAdditionalCameraData data, bool post)> hidden = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            // Capture and recording runs (batch mode, or started with -executeMethod such as TDF_Tools.CaptureRun)
            // keep their full-quality, unpaced frames.
            if (Application.isBatchMode || FindAnyObjectByType<FrameBudget>()) return;
            foreach (string arg in System.Environment.GetCommandLineArgs())
                if (string.Equals(arg, "-executeMethod", System.StringComparison.OrdinalIgnoreCase)) return;
            Enabled = true;   // F8 from an earlier Play session does not carry over
            var go = new GameObject("TDF Frame Budget");
            DontDestroyOnLoad(go);
            go.AddComponent<FrameBudget>();
        }

        void OnEnable()
        {
            string gpu = SystemInfo.graphicsDeviceName;
            bigGpu = gpu.Contains("Max") || gpu.Contains("Ultra");
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset)
            {
                savedScale = asset.renderScale;
                savedFilter = asset.upscalingFilter;
                savedShadowMap = asset.mainLightShadowmapResolution;
            }
            savedVSync = QualitySettings.vSyncCount;
            savedTarget = Application.targetFrameRate;
            RenderPipelineManager.beginContextRendering += BeforeRender;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginContextRendering -= BeforeRender;
            Cover(false);
            // The pipeline asset is shared with the project; put its values back so nothing is saved by accident.
            if (asset)
            {
                asset.renderScale = savedScale;
                asset.upscalingFilter = savedFilter;
                asset.mainLightShadowmapResolution = savedShadowMap;
            }
            QualitySettings.vSyncCount = savedVSync;
            Application.targetFrameRate = savedTarget;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                Enabled = !Enabled;
                reported = null;
            }
            Pace();
            Scale();
            Cover(Enabled && FightCoversScreen);
        }

        // Also checked right before each frame is drawn, so a fight that ends never leaves a black world for a frame.
        void BeforeRender(ScriptableRenderContext context, List<Camera> list) => Cover(Enabled && FightCoversScreen);

        static bool FightCoversScreen => BossBattle.Active && BossBattle.Active.CoversScreen;

        void Pace()
        {
            int fps = savedTarget, vSync = savedVSync;
            if (Enabled)
            {
                double hz = Screen.currentResolution.refreshRateRatio.value;
                int display = hz >= 30 ? Mathf.RoundToInt((float)hz) : 60;
                fps = Mathf.Min(MaxFps, display);
                // A build on a display at or below the cap syncs to it. A faster display, and the editor's Game view
                // (which ignores VSync), are held at the cap instead.
                if (!Application.isEditor && display <= MaxFps)
                {
                    vSync = 1;
                    fps = -1;
                }
                else vSync = 0;
            }
            if (QualitySettings.vSyncCount != vSync) QualitySettings.vSyncCount = vSync;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        void Scale()
        {
            if (!asset) return;
            float scale = savedScale;
            long pixels = (long)Screen.width * Screen.height;
            if (Enabled && !bigGpu && pixels > SmallGpuPixelBudget)
                scale = Mathf.Max(MinScale, Mathf.Floor(Mathf.Sqrt(SmallGpuPixelBudget / (float)pixels) * 20) / 20f);
            var filter = Enabled && scale < .999f ? UpscalingFilterSelection.FSR : savedFilter;
            if (!Mathf.Approximately(asset.renderScale, scale)) asset.renderScale = scale;
            if (asset.upscalingFilter != filter) asset.upscalingFilter = filter;
            // 8192 sun shadow map: each of the 4 cascades gets 4096, so shadows under the characters are twice as crisp.
            int shadowMap = Enabled && bigGpu ? Mathf.Min(BigGpuShadowMap, SystemInfo.maxTextureSize) : savedShadowMap;
            // From the forest follow camera only a few metres of contact shadow are visible.
            // An 8K cascade atlas spends most of its pixels on branches hidden by mist.
            if (Enabled && BossBattle.Active && BossBattle.Active.IsForestWalk)
                shadowMap = Mathf.Min(shadowMap, 2048);
            if (asset.mainLightShadowmapResolution != shadowMap) asset.mainLightShadowmapResolution = shadowMap;

            // Log only when something changes, so there is no per-frame string garbage.
            var state = (Enabled, Screen.width, Screen.height, scale, Application.targetFrameRate, shadowMap);
            if (state == reported) return;
            reported = state;
            Debug.Log("[TDF Frame Budget] " + (!Enabled ? "off (F8)" :
                $"{(QualitySettings.vSyncCount > 0 ? "VSync to display" : Application.targetFrameRate + " fps cap")}, world drawn at " +
                $"{Mathf.RoundToInt(Screen.width * scale)} x {Mathf.RoundToInt(Screen.height * scale)} for {Screen.width} x {Screen.height}, " +
                $"sun shadow map {shadowMap}, {SystemInfo.graphicsDeviceName}"));
        }

        void Cover(bool on)
        {
            if (!on)
            {
                if (hidden.Count == 0) return;
                foreach (var h in hidden)
                {
                    if (!h.cam) continue;
                    // Leave a value someone else set during the fight.
                    if (h.cam.cullingMask == 0) h.cam.cullingMask = h.mask;
                    if (h.data && !h.data.renderPostProcessing) h.data.renderPostProcessing = h.post;
                }
                hidden.Clear();
                return;
            }
            if (cameras.Length < Camera.allCamerasCount) cameras = new Camera[Camera.allCamerasCount * 2];
            int count = Camera.GetAllCameras(cameras);
            for (int i = 0; i < count; i++)
            {
                var c = cameras[i];
                // The fight camera draws into its own texture; only cameras drawing to the screen are behind the fight.
                if (!c || c.targetTexture || c.cullingMask == 0) continue;
                int known = -1;
                for (int k = 0; k < hidden.Count; k++)
                    if (hidden[k].cam == c) known = k;
                var data = c.GetUniversalAdditionalCameraData();
                if (known >= 0) hidden[known] = (c, c.cullingMask, hidden[known].data, hidden[known].post);
                else hidden.Add((c, c.cullingMask, data, data.renderPostProcessing));
                c.cullingMask = 0;
                data.renderPostProcessing = false;
            }
        }
    }

    internal sealed partial class BossBattle
    {
        // OnGUI paints the whole screen black and draws the fight picture over it whenever the fight camera exists.
        // WFT: a challenge played in the real scene (PlaysInWorld) is the game camera's own picture and covers nothing.
        internal bool CoversScreen => cam && !PlaysInWorld;
    }
}
