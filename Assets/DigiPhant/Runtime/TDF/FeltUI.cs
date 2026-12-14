using System.Collections.Generic;
using RoyalRiderModeling;
using UnityEngine;

namespace DigiPhant
{
    // One look for every IMGUI screen in the game: berry felt panels with cream stitching, the same palette as the
    // boss notice ribbons and the gesture book. Titles use Silkscreen, everything else Cormorant Garamond (GameFonts).
    internal static class FeltUI
    {
        internal static readonly Color Berry = new(.55f, .21f, .31f), BerryDark = new(.38f, .14f, .24f),
            Plum = new(.22f, .11f, .19f), Cream = new(1f, .94f, .84f), Paper = new(.99f, .93f, .84f),
            Ink = new(.22f, .105f, .18f), Muted = new(.45f, .27f, .32f), Gold = new(1f, .80f, .44f),
            Mint = new(.62f, .82f, .78f), Water = new(.45f, .85f, 1f), Shade = new(.10f, .05f, .10f, .38f);

        static readonly Dictionary<long, GUIStyle> styles = new();

        // IMGUI needs a linear copy of sRGB artwork in the linear Game view.
        // The caller owns the returned render texture when a conversion was necessary.
        internal static Texture LinearArt(Texture2D source, string name)
        {
            if (!source || QualitySettings.activeColorSpace != ColorSpace.Linear) return source;
            var shader = Resources.Load<Shader>("WaterShop/ShopColour");
            if (!shader) return source;
            var copy = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                       { name = name, hideFlags = HideFlags.HideAndDontSave };
            var conversion = new Material(shader);
            var previous = RenderTexture.active;
            Graphics.Blit(source, copy, conversion);
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(conversion);
            return copy;
        }

        internal static GUIStyle Style(int size, bool title, bool bold, TextAnchor align, bool wrap)
        {
            long key = (long)(uint)size | (title ? 1L << 16 : 0) | (bold ? 1L << 17 : 0) | ((long)(uint)align << 18) | (wrap ? 1L << 24 : 0);
            if (styles.TryGetValue(key, out var s) && s.font) return s;
            s = title ? GameFonts.TitleStyle(GUI.skin.label, size) : GameFonts.BodyStyle(GUI.skin.label, size, bold);
            s.alignment = align; s.wordWrap = wrap; s.clipping = TextClipping.Clip;
            s.padding = new RectOffset(); s.margin = new RectOffset(); s.richText = true;
            styles[key] = s;
            return s;
        }

        // IMGUI treats colours as linear in a linear-space project and brightens them on output; convert the
        // authored (sRGB) palette so panels and text show the colours above.
        internal static Color L(Color c)
        {
            if (QualitySettings.activeColorSpace != ColorSpace.Linear) return c;
            var l = c.linear;
            l.a = c.a;
            return l;
        }

        internal static void Box(Rect r, Color c, float radius = 0)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, L(c), 0, radius);
        }

        internal static void Circle(Rect r, Color c) => Box(r, c, Mathf.Min(r.width, r.height) * .5f);

        internal static void Outline(Rect r, Color c, float width, float radius)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, L(c), width, radius);
        }

        /// <summary>A felt panel: soft drop shadow, fill, a darker rim and a dashed cream stitch just inside it.</summary>
        internal static void Panel(Rect r, Color fill, float radius = 18, bool stitch = true, float alpha = 1)
        {
            var a = new Color(1, 1, 1, alpha);
            Box(new Rect(r.x + 3, r.y + 6, r.width, r.height), Shade * a, radius);
            Box(r, fill * a, radius);
            Outline(r, Color.Lerp(fill, Plum, .45f) * a, 2.5f, radius);
            if (stitch) Stitch(Inset(r, 7), Mathf.Max(0, radius - 7), new Color(Cream.r, Cream.g, Cream.b, .78f * alpha));
        }

        internal static Rect Inset(Rect r, float d) => new(r.x + d, r.y + d, r.width - 2 * d, r.height - 2 * d);

        /// <summary>Dashed seam along a rounded rectangle (dashes on the straight runs, dots round the corners).</summary>
        internal static void Stitch(Rect r, float radius, Color c, float dash = 8, float gap = 6, float thick = 2)
        {
            radius = Mathf.Min(radius, r.width * .5f, r.height * .5f);
            float step = dash + gap;
            for (float x = r.x + radius + gap * .5f; x + dash <= r.xMax - radius; x += step)
            {
                Box(new Rect(x, r.y - thick * .5f, dash, thick), c);
                Box(new Rect(x, r.yMax - thick * .5f, dash, thick), c);
            }
            for (float y = r.y + radius + gap * .5f; y + dash <= r.yMax - radius; y += step)
            {
                Box(new Rect(r.x - thick * .5f, y, thick, dash), c);
                Box(new Rect(r.xMax - thick * .5f, y, thick, dash), c);
            }
            if (radius < 3) return;
            int dots = Mathf.Max(1, Mathf.RoundToInt(radius * Mathf.PI * .5f / step));
            for (int corner = 0; corner < 4; corner++)
            {
                var centre = new Vector2(corner % 3 == 0 ? r.x + radius : r.xMax - radius, corner < 2 ? r.y + radius : r.yMax - radius);
                float start = corner switch { 0 => 180, 1 => 270, 2 => 0, _ => 90 };
                for (int i = 0; i < dots; i++)
                {
                    float deg = (start + 90f * (i + .5f) / dots) * Mathf.Deg2Rad;
                    var p = centre + new Vector2(Mathf.Cos(deg), Mathf.Sin(deg)) * radius;
                    Box(new Rect(p.x - thick, p.y - thick, thick * 2, thick * 2), c, thick);
                }
            }
        }

        /// <summary>Text with an optional 2 px drop shadow. Titles use Silkscreen, everything else Cormorant.</summary>
        internal static void Text(Rect r, string s, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter,
                                  bool title = false, bool bold = true, bool shadow = false, bool wrap = false)
        {
            if (string.IsNullOrEmpty(s)) return;
            var value = new GUIContent(s);
            var style = Style(size, title, bold, align, wrap);
            while (size > 10 && (style.CalcHeight(value, r.width) > r.height + 1 ||
                (!wrap && style.CalcSize(value).x > r.width)))
                style = Style(--size, title, bold, align, wrap);
            // other HUD scripts can leave GUI.contentColor tinted; text drawn here always uses its own colour
            var content = GUI.contentColor;
            GUI.contentColor = Color.white;
            style.normal.textColor = new Color(0, 0, 0, color.a);
            GUI.Label(r, s, style);
            GUI.contentColor = content;
        }

        internal static float Height(string s, float width, int size, bool title = false, bool bold = true)
        {
            return Style(size, title, bold, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(s), width);
        }

        /// <summary>A rounded progress bar on a dark felt track.</summary>
        internal static void Bar(Rect r, float t, Color fill, Color? track = null)
        {
            float radius = r.height * .5f;
            Box(r, track ?? new Color(.30f, .17f, .27f), radius);
            t = Mathf.Clamp01(t);
            if (t <= 0) return;
            var f = new Rect(r.x, r.y, Mathf.Max(r.height, r.width * t), r.height);
            Box(f, fill, radius);
            Box(new Rect(f.x + radius * .6f, f.y + r.height * .18f, Mathf.Max(0, f.width - radius * 1.2f), r.height * .22f),
                new Color(1, 1, 1, .32f), r.height * .11f);
        }

        /// <summary>A round badge: rim, fill and an icon or a letter in the middle.</summary>
        internal static void Badge(Rect r, Color fill, Texture icon = null, string letter = null, float alpha = 1)
        {
            var a = new Color(1, 1, 1, alpha);
            Circle(new Rect(r.x + 2, r.y + 4, r.width, r.height), Shade * a);
            Circle(r, Cream * a);
            Circle(Inset(r, r.width * .07f), fill * a);
            Stitch(Inset(r, r.width * .16f), r.width * .34f, new Color(Cream.r, Cream.g, Cream.b, .7f * alpha), 4, 4, 1.6f);
            if (icon) GUI.DrawTexture(Inset(r, r.width * .2f), icon, ScaleMode.ScaleToFit, true, 0, a, 0, 0);
            else if (letter != null) Text(r, letter, Mathf.RoundToInt(r.height * .42f), Cream * a, TextAnchor.MiddleCenter, true);
        }

        /// <summary>Scales a virtual canvas of <paramref name="w"/> x <paramref name="h"/> into the screen, centred.</summary>
        internal static Matrix4x4 Fit(float w, float h, out float scale)
        {
            float inset = DigiPhantController.VisibleSidebar;      // the player-tracking panel, when it is open
            scale = Mathf.Min((Screen.width - inset) / w, Screen.height / h);
            return Matrix4x4.TRS(new Vector3(inset + (Screen.width - inset - w * scale) * .5f, (Screen.height - h * scale) * .5f),
                                 Quaternion.identity, new Vector3(scale, scale, 1));
        }

        /// <summary>Fits the virtual canvas to the full screen width, anchored to the bottom (for HUD strips).</summary>
        internal static Matrix4x4 FitBottom(float w, float h, out float scale)
        {
            float inset = DigiPhantController.VisibleSidebar;
            scale = Mathf.Min((Screen.width - inset) / w, Screen.height / h);
            return Matrix4x4.TRS(new Vector3(inset + (Screen.width - inset - w * scale) * .5f, Screen.height - h * scale),
                                 Quaternion.identity, new Vector3(scale, scale, 1));
        }
    }
}
