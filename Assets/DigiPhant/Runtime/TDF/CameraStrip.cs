using System;
using System.Reflection;
using UnityEngine;

namespace DigiPhant
{
    // TDF: a small three-player camera strip (P3 | P1 | P2) drawn over the game at the top right, so the tracking
    // panel can stay closed during play. Display only: it reads the preview picture the tracking bridge already
    // sends to DigiPhantCameraPreview and changes nothing about how gestures are recognised.
    // Title screen keeps the big panel for locking seats; the panel closes once the game moves on, and Tab still
    // opens it (the strip hides while it is open). At the water shop shelves it moves under the tank plate.
    public sealed class CameraStrip : MonoBehaviour
    {
        const float WidthOfScreen = .22f;
        const float TileShape = 1.3f;            // tile height / width; keeps raised arms, drops the legs
        const int Depth = -31050;                 // above the guide book (-31000), below the tracking panel (-31100)
        const float Pad = 5, Line = 1.5f, Radius = 14, TileRadius = 10;   // felt-canvas units (1672 x 941): a slim felt rim

        /// <summary>Capture runs have no webcam; they can show a still picture here instead.</summary>
        public static Texture2D TestPicture;
        /// <summary>What the strip drew last: picture source and size, where, and the camera status.</summary>
        public static string Report { get; private set; } = "not drawn yet";

        static readonly FieldInfo PreviewPicture =
            typeof(DigiPhantCameraPreview).GetField("texture", BindingFlags.Instance | BindingFlags.NonPublic);
        // How far the water shop's shelf panel has faded in (RideWaterShop draws it while this is above zero). Read only.
        static readonly FieldInfo ShelfPanelBlend =
            typeof(RideWaterShop).GetField("panelBlend", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>For checks: is the water shop's shelf panel on screen right now?</summary>
        public static bool ShelvesOnScreen() => ShelvesShowing(FindAnyObjectByType<DigiPhantLocomotion>() is { } ride ? ride.Shop : null);

        // True while the water shop's shelf panel is on screen (same conditions RideWaterShop.OnGUI uses).
        static bool ShelvesShowing(RideWaterShop shop)
        {
            if (!shop || !shop.HandlingStop || GestureGuide.Active || BossBattle.Active) return false;
            return ShelfPanelBlend == null || ShelfPanelBlend.GetValue(shop) is not float blend || blend > 0;
        }

        DigiPhantCameraPreview preview;
        DigiPhantController controller;      // the one holding the followed preview (title menu, then the ride)
        DigiPhantLocomotion locomotion;      // the ride, found on its own: the preview can live on the title menu object
        DigiPhantController rideController;
        DigiPhantRhythmRide rhythm;
        bool wasOnTitle, closedByStrip, cropUnavailable;
        float nextLook;
        Texture2D crop;

        // Domain reload is off in this project, so statics survive between Play sessions: start each one clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { TestPicture = null; Report = "not drawn yet"; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Application.isBatchMode || FindAnyObjectByType<CameraStrip>()) return;
            var host = new GameObject("TDF Camera Strip");
            DontDestroyOnLoad(host);
            host.AddComponent<CameraStrip>();
        }

        // Camera previews are added at runtime and can move between objects, so follow whichever one is in use.
        void Follow()
        {
            bool lost = preview && !preview.isActiveAndEnabled;
            if (!lost && Time.unscaledTime < nextLook) return;   // look again every half second, or at once if the preview went away
            nextLook = Time.unscaledTime + .5f;
            DigiPhantCameraPreview best = null;
            foreach (var p in FindObjectsByType<DigiPhantCameraPreview>())
                if (p.isActiveAndEnabled && (!best || (p.HasLiveFrame && !best.HasLiveFrame))) best = p;
            if (!rhythm) rhythm = FindAnyObjectByType<DigiPhantRhythmRide>();
            if (!locomotion) { locomotion = FindAnyObjectByType<DigiPhantLocomotion>(); rideController = locomotion ? locomotion.GetComponent<DigiPhantController>() : null; }
            if (best == preview) return;
            preview = best;
            controller = best ? best.GetComponent<DigiPhantController>() : null;
        }

        void Update()
        {
            Follow();
            // Close the big panel when the title screen (seat locking) gives way to the game, and open it again if a
            // new round comes back to the title. Same switch as the Tab key; the camera keeps running either way.
            if (!controller) return;             // decide once a preview is found again, so a title change is never missed
            bool onTitle = GestureGuide.OnTitle;
            if (wasOnTitle && !onTitle && controller.ControlsVisible) { controller.ToggleRidePanel(); closedByStrip = true; }
            else if (!wasOnTitle && onTitle && closedByStrip) { if (!controller.ControlsVisible) controller.ToggleRidePanel(); closedByStrip = false; }
            wasOnTitle = onTitle;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!preview || !preview.isActiveAndEnabled || !preview.showPreview) return;
            if (DigiPhantController.VisibleSidebar > 0 || (controller && controller.ControlsVisible)) { Report = "hidden: tracking panel open"; return; }

            var picture = TestPicture ? TestPicture : preview.HasLiveFrame ? PreviewPicture?.GetValue(preview) as Texture2D : null;
            float W = Screen.width, H = Screen.height;
            // Drawn on the same 1672 x 941 canvas as the felt UI, so the panel, stitching and corners match the game.
            float s = Mathf.Min(W / 1672f, H / 941f);
            float width = W * WidthOfScreen / s;
            float tile = (width - 2 * Pad) / 3, tileHeight = tile * TileShape;
            var local = new Rect(0, 0, width, tileHeight + 2 * Pad);
            var box = new Rect(0, 0, local.width * s, local.height * s);
            float margin = Mathf.Round(W * .012f);

            var shop = locomotion ? locomotion.Shop : null;
            if (ShelvesShowing(shop))
            {
                // Water shop shelves (a stop can also hold a boss fight and its friend scene, which keep the top right):
                // the panel fills the right, so sit under its tank plate at the top left.
                box.x = (W - 1672 * s) * .5f + 25 * s;
                box.y = (H - 941 * s) * .5f + 162 * s;
            }
            else
            {
                // Top right; below the ride's beat bar while it is on screen (same conditions DigiPhantRhythmRide draws it).
                bool beatBar = rhythm && rhythm.Playing && rideController && !rideController.Boarding && !rideController.AtWaterStation
                               && !BossBattle.Active && !GestureGuide.Active;
                box.x = W - box.width - margin;
                box.y = Screen.height - Screen.safeArea.yMax + margin + (beatBar ? GestureBeatLane.Height : 0);
            }

            bool cropped = picture && Crop(picture);
            Report = $"{(TestPicture ? "test picture" : picture ? "live camera" : "no picture")} " +
                     $"{(picture ? picture.width + "x" + picture.height : "-")}{(picture && !cropped ? " (square corners)" : "")} " +
                     $"at {box.x:0},{box.y:0} {box.width:0}x{box.height:0} · {preview.Status}";

            int depth = GUI.depth; GUI.depth = Depth;
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(box.x, box.y, 0), Quaternion.identity, new Vector3(s, s, 1));
            FeltUI.Panel(local, FeltUI.Paper, Radius, stitch: false);
            var rim = Color.Lerp(FeltUI.Paper, FeltUI.Plum, .45f);
            // One picture with rounded corners, split into P3 | P1 | P2 by thin lines on the seat boundaries.
            var area = new Rect(Pad, Pad, width - 2 * Pad, tileHeight);
            FeltUI.Box(area, FeltUI.Plum, TileRadius);
            if (cropped)
                GUI.DrawTexture(area, crop, ScaleMode.ScaleAndCrop, false, 0, Color.white, 0, TileRadius);
            else if (picture && picture.width >= 3)
            {
                float tall = Mathf.Min(1, TileShape * (picture.width / 3f) / picture.height);
                GUI.DrawTextureWithTexCoords(area, picture, new Rect(0, 1 - tall, 1, tall));
            }
            for (int i = 1; i < 3; i++)
                FeltUI.Box(new Rect(area.x + area.width * i / 3f - Line * .5f, area.y, Line, area.height), FeltUI.Cream);
            FeltUI.Outline(area, rim, 1.5f, TileRadius);
            if (!picture)
                FeltUI.Text(new Rect(Pad + 8, Pad, width - 2 * Pad - 16, tileHeight), preview.Status, 15, FeltUI.Cream,
                            TextAnchor.MiddleCenter, false, true, false, true);
            GUI.matrix = matrix;
            GUI.depth = depth;
        }

        // Rounded corners need a texture of just the part shown: copy the top of the preview on the GPU every frame
        // (a 960 x 416 GPU copy is cheap, and it can never show a stale frame).
        bool Crop(Texture2D source)
        {
            if (cropUnavailable) return false;
            int w = source.width / 3 * 3, h = Mathf.Min(source.height, Mathf.RoundToInt(TileShape * source.width / 3f));
            if (w < 3 || h < 2) return false;
            try
            {
                if (SystemInfo.copyTextureSupport == UnityEngine.Rendering.CopyTextureSupport.None) throw new NotSupportedException("no GPU texture copy");
                if (!crop || crop.width != w || crop.height != h || crop.format != source.format)
                {
                    if (crop) Destroy(crop);
                    crop = new Texture2D(w, h, source.format, false) { wrapMode = TextureWrapMode.Clamp, name = "Camera strip" };
                }
                Graphics.CopyTexture(source, 0, 0, 0, source.height - h, w, h, crop, 0, 0, 0, 0);   // texture rows start at the bottom
            }
            catch (Exception e)
            {
                cropUnavailable = true;
                Debug.LogWarning("Camera strip: rounded corners unavailable, drawing square ones. " + e.Message);
                return false;
            }
            return true;
        }

        void OnDestroy()
        {
            if (crop) Destroy(crop);
        }
    }
}
