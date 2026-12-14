using System;
using UnityEngine;

namespace DigiPhant
{
    // One batch is five finished teams. Only the batch counter wraps; scores stay in Isabel's store.
    internal static class BirthdayShowcase
    {
        public const int BatchSize = 5;
        public static int Round { get; private set; } = 1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Round = 1;
        public static void Advance() => Round = Round % BatchSize + 1;

        public static readonly Color Paper = new(.99f, .93f, .82f);
        public static readonly Color Rose = new(.95f, .73f, .77f);
        public static readonly Color Mint = new(.73f, .88f, .84f);
        public static Matrix4x4 Canvas()
        {
            float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 580f);
            return Matrix4x4.TRS(new Vector3((Screen.width - 1000 * scale) / 2, (Screen.height - 580 * scale) / 2),
                Quaternion.identity, new Vector3(scale, scale, 1));
        }
        public static void Words(Rect r, string value, int size, bool bold = false) =>
            FeltUI.Text(r, value, size, Color.black, bold: bold);
        public static bool Button(Rect r, string value, Color fill)
        {
            FeltUI.Panel(r, fill, 14, false);
            Words(r, value, 21, true);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
    }

    public sealed class BirthdayTeamEntry : MonoBehaviour
    {
        string team = "";
        Action beginBinding;
        bool focus;
        DigiPhantCameraPreview cameraPreview;
        DigiPhantController cameraInput;
        int firstPacket = -1;
        float firstLiveTime;
        bool reportedLive;

        internal void MonitorCamera(DigiPhantCameraPreview preview, DigiPhantController input)
        {
            cameraPreview = preview;
            cameraInput = input;
        }

        void Update()
        {
            if (!cameraPreview || !cameraInput || reportedLive) return;
            if (!cameraPreview.HasLiveFrame) { firstPacket = -1; return; }
            if (firstPacket < 0) { firstPacket = cameraInput.ReceivedFrames; firstLiveTime = Time.realtimeSinceStartup; }
            int received = cameraInput.ReceivedFrames - firstPacket;
            if (received < 5 || Time.realtimeSinceStartup - firstLiveTime < 3f) return;
            reportedLive = true;
            Debug.Log("Desktop webcam ready: " + cameraPreview.Status + ", " + received +
                " tracking packets, " + cameraInput.CameraResolution);
        }
        internal void Open(Action onSubmit)
        {
            beginBinding = onSubmit;
            focus = true;
            PrepareCover();
            ShowcaseLeaderboard.TeamNameRequested += Register;
        }
        void Register() => ShowcaseLeaderboard.SubmitTeamName(team);
        Texture backdrop;
        Texture2D paperWash;
        GUIStyle titleStyle, labelStyle, fieldStyle, buttonStyle;
        RideWaitingMusic entryMusic;
        static readonly Color Paper = new(.98f, .96f, .94f);
        static readonly Color Ink = new(.16f, .12f, .20f);
        static readonly Color Brass = new(.56f, .41f, .26f);

        void PrepareCover()
        {
            backdrop = FeltUI.LinearArt(Resources.Load<Texture2D>("StartScreen/Backdrop"), "Winter castle cover");
            paperWash = new Texture2D(256, 1, TextureFormat.RGBA32, false, true) {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[256];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color tint = FeltUI.L(Paper);
                tint.a = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.26f, .65f, i / 255f));
                pixels[i] = tint;
            }
            paperWash.SetPixels(pixels);
            paperWash.Apply(false, true);
            entryMusic = RideWaitingMusic.ForScene(gameObject.scene);
            entryMusic.SetTeamEntry(true);
        }

        void OnDestroy()
        {
            ShowcaseLeaderboard.TeamNameRequested -= Register;
            if (entryMusic) entryMusic.SetTeamEntry(false);
            if (backdrop is RenderTexture converted) Destroy(converted);
            if (paperWash) Destroy(paperWash);
        }

        static GUIStyle Lettering(Font font, int size, Color color, TextAnchor alignment)
        {
            var style = new GUIStyle(GUIStyle.none) {
                font = font, fontSize = size, alignment = alignment, clipping = TextClipping.Clip,
                richText = false
            };
            style.normal.textColor = style.focused.textColor = style.hover.textColor =
                style.active.textColor = FeltUI.L(color);
            return style;
        }

        void OnGUI()
        {
            if (beginBinding == null) return;
            GUI.depth = -100;
            var matrix = GUI.matrix;
            var tint = GUI.color;
            var content = GUI.contentColor;
            GUI.color = GUI.contentColor = Color.white;
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            FeltUI.Box(screen, Paper);
            if (backdrop)
                GUI.DrawTexture(new Rect(screen.width * .18f, 0, screen.width * .90f, screen.height),
                    backdrop, ScaleMode.ScaleAndCrop);
            GUI.DrawTexture(screen, paperWash);
            GUI.matrix = BirthdayShowcase.Canvas();

            titleStyle ??= Lettering(RoyalRiderModeling.GameFonts.Body, 80, Ink, TextAnchor.MiddleLeft);
            labelStyle ??= Lettering(RoyalRiderModeling.GameFonts.BodyBold, 22, Ink, TextAnchor.MiddleLeft);
            fieldStyle ??= Lettering(RoyalRiderModeling.GameFonts.Body, 26, Ink, TextAnchor.MiddleLeft);
            buttonStyle ??= Lettering(RoyalRiderModeling.GameFonts.BodyBold, 24, Color.white, TextAnchor.MiddleCenter);

            const float left = 65;
            GUI.Label(new Rect(left, 73, 360, 92), "Winter", titleStyle);
            GUI.Label(new Rect(left, 141, 390, 94), "Fairy Tale", titleStyle);
            FeltUI.Box(new Rect(left + 3, 250, 314, 1), Brass);
            GUI.Label(new Rect(left + 3, 278, 160, 36), "Team name", labelStyle);
            var count = new Rect(left + 168, 278, 149, 36);
            var roundStyle = FeltUI.Style(16, false, false, TextAnchor.MiddleRight, false);
            roundStyle.normal.textColor = FeltUI.L(Ink);
            GUI.Label(count, "Team " + BirthdayShowcase.Round + " of " + BirthdayShowcase.BatchSize, roundStyle);

            var box = new Rect(left, 320, 320, 48);
            FeltUI.Box(box, new Color(1, .995f, .98f), 8);
            FeltUI.Outline(box, GUI.GetNameOfFocusedControl() == "Birthday team" ? Brass : new Color(.70f,.63f,.65f), 1.5f, 8);
            bool enter = Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            GUI.SetNextControlName("Birthday team");
            team = GUI.TextField(new Rect(box.x + 13, box.y, box.width - 26, box.height), team, 32, fieldStyle);
            if (focus && Event.current.type == EventType.Repaint) { GUI.FocusControl("Birthday team"); focus = false; }

            var button = new Rect(left, 388, 320, 47);
            bool ready = !string.IsNullOrWhiteSpace(team);
            Color fill = !ready ? new Color(.40f,.37f,.44f) : button.Contains(Event.current.mousePosition)
                ? new Color(.32f,.19f,.33f) : new Color(.24f,.14f,.26f);
            FeltUI.Box(button, fill, 8);
            GUI.Label(button, "Start ride", buttonStyle);
            bool click = GUI.Button(button, GUIContent.none, GUIStyle.none);
            GUI.matrix = matrix;
            GUI.color = tint;
            GUI.contentColor = content;
            if ((click || enter) && ready)
            {
                if (enter && Event.current.type != EventType.Used) Event.current.Use();
                GUI.FocusControl(null);
                Submit();
            }
        }

        void Submit()
        {
            if (beginBinding == null || string.IsNullOrWhiteSpace(team)) return;
            team=team.Trim();
            var start=beginBinding;
            beginBinding=null;
            entryMusic.SetTeamEntry(false);
            entryMusic = null;
            start();
        }
    }
}
