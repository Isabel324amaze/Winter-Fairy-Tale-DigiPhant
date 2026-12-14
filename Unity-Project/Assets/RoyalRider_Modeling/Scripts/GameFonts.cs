using UnityEngine;

namespace RoyalRiderModeling
{
    // The game's two fonts, chosen by what the text is for (not by its size):
    //   Title - Silkscreen (pixel, Y2K): game name, menu title, chapter / scene / page titles, win / lose result titles
    //   Body  - Cormorant Garamond (fairy-tale serif): dialogue, narration, body text, control hints, task text,
    //           buttons, settings. Medium for running text, Bold for small sizes, buttons and text on busy backgrounds.
    // Neither font has Chinese glyphs. All on-screen text is English today; in case Chinese ever appears, each font
    // falls back to Noto Serif SC Medium (GB2312 subset) through its importer's font references (set up by the
    // editor request "fonts-setup"), so Latin letters and digits still come from the fonts above.
    // Files: Resources/RRM_Fonts (OFL licences beside them); FontSources/make_fonts.py (project root) cuts the static weights.
    public static class GameFonts
    {
        public const string Folder = "RRM_Fonts/";
        public const string TitleFile = "Silkscreen-Regular";
        public const string BodyFile = "CormorantGaramond-Medium";
        public const string BodyBoldFile = "CormorantGaramond-Bold";
        public const string ChineseFile = "NotoSerifSC-Medium-GB2312";

        static Font title, body, bodyBold;
        public static Font Title => title != null ? title : title = Resources.Load<Font>(Folder + TitleFile);
        public static Font Body => body != null ? body : body = Resources.Load<Font>(Folder + BodyFile);
        public static Font BodyBold => bodyBold != null ? bodyBold : bodyBold = Resources.Load<Font>(Folder + BodyBoldFile);

        // Cormorant has a small x-height: at the same pixel size it reads about 15 % smaller than the default UI font,
        // so body sizes are scaled up and never go below 15 px. Silkscreen is drawn on an 8 px grid; whole multiples
        // of 8 keep its pixels square.
        public const float BodyScale = 1.15f;
        public const int MinBody = 15;
        public static int BodySize(int size) => Mathf.Max(MinBody, Mathf.RoundToInt(size * BodyScale));
        public static int TitleSize(int size) => Mathf.Max(16, Mathf.RoundToInt(size / 8f) * 8);

        /// <summary>A title-type style (Silkscreen) built on <paramref name="from"/>.</summary>
        public static GUIStyle TitleStyle(GUIStyle from, int size)
        {
            var s = new GUIStyle(from) { font = Title, fontSize = TitleSize(size), fontStyle = FontStyle.Normal };
            return s;
        }

        /// <summary>A text style (Cormorant Garamond) built on <paramref name="from"/>; bold for buttons, bubbles and small text.</summary>
        public static GUIStyle BodyStyle(GUIStyle from, int size, bool bold)
        {
            var s = new GUIStyle(from) { font = bold ? BodyBold : Body, fontSize = BodySize(size), fontStyle = FontStyle.Normal };
            // The book draws its illustrations separately. Tint its IMGUI lettering
            // here so all pages share the same ink, including the timed footer.
            if (DigiPhant.GestureGuide.Active && Event.current != null && from == GUI.skin.label)
            {
                GUI.contentColor = Color.black;
                if (bold && size == 24) s.normal.background = Texture2D.whiteTexture;
            }
            return s;
        }

        /// <summary>True when all three fonts load (they live in a Resources folder).</summary>
        public static bool Ready => Title != null && Body != null && BodyBold != null;
    }
}
