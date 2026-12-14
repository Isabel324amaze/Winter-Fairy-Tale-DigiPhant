// Font import settings for the game's two fonts (request "fonts-setup"; see Scripts/GameFonts.cs for which text uses which).
//   - all three are dynamic fonts with their data included in the build
//   - Silkscreen, Cormorant Garamond Medium and Bold fall back to Noto Serif SC Medium for Chinese (font references),
//     so English letters and digits still come from the chosen fonts
//   - the body fonts' default size is raised to 18 px so text that keeps the skin's default size stays readable
// Also reports which runtime strings contain CJK characters (none expected: on-screen text is English).
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        const string FontDir = Root + "/Resources/RRM_Fonts/";

        static void FontsSetup()
        {
            string Path(string f) => FontDir + f + ".ttf";
            var cn = AssetDatabase.LoadAssetAtPath<Font>(Path(GameFonts.ChineseFile));
            if (cn == null) { Log("FAIL fonts-setup: " + Path(GameFonts.ChineseFile) + " not imported"); return; }
            Configure(GameFonts.ChineseFile, 18, null);
            Configure(GameFonts.TitleFile, 16, cn);
            Configure(GameFonts.BodyFile, 18, cn);
            Configure(GameFonts.BodyBoldFile, 18, cn);
            AssetDatabase.Refresh();

            void Configure(string file, int size, Font fallback)
            {
                var imp = AssetImporter.GetAtPath(Path(file)) as TrueTypeFontImporter;
                if (imp == null) { Log("FAIL fonts-setup: no font importer for " + file); return; }
                imp.fontTextureCase = FontTextureCase.Dynamic;
                imp.includeFontData = true;
                imp.fontSize = size;
                imp.fontRenderingMode = file == GameFonts.TitleFile ? FontRenderingMode.HintedRaster : FontRenderingMode.Smooth;
                imp.fontReferences = fallback != null ? new[] { fallback } : new Font[0];
                imp.SaveAndReimport();
                var f = AssetDatabase.LoadAssetAtPath<Font>(Path(file));
                bool latin = f != null && f.HasCharacter('A') && f.HasCharacter('9');
                bool han = f != null && f.HasCharacter((char)0x751F); // Representative CJK fallback glyph.
                Log($"fonts-setup: {file} size {size}, {imp.fontRenderingMode}, fallback {(fallback ? fallback.name : "none")}; Latin/digits {(latin ? "yes" : "NO")}, Chinese via fallback {(han ? "yes" : "no")}");
            }

            // runtime text with Chinese characters (scripts that are not editor-only; comments and logs are left out)
            var cjk = new Regex(@"[\u3400-\u9FFF\uF900-\uFAFF]");
            var str = new Regex("\"([^\"\\\\]|\\\\.)*\"");
            var hits = new List<string>();
            foreach (var file in Directory.GetFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories))
            {
                string p = file.Replace('\\', '/');
                if (p.Contains("/Editor/")) continue;
                int n = 0;
                foreach (var line in File.ReadLines(file))
                {
                    n++;
                    string code = line.Trim();
                    if (code.StartsWith("//") || code.Contains("Debug.Log")) continue;
                    int cut = code.IndexOf("//"); if (cut >= 0 && code.LastIndexOf('"', cut) < 0) code = code.Substring(0, cut);
                    foreach (Match m in str.Matches(code)) if (cjk.IsMatch(m.Value)) hits.Add($"{p.Substring(Application.dataPath.Length - 6)}:{n} {m.Value}");
                }
            }
            Log($"fonts-setup: runtime strings with Chinese characters: {hits.Count}" + (hits.Count > 0 ? "\n    " + string.Join("\n    ", hits) : ""));
            Log($"fonts-setup: GameFonts load from Resources: {(GameFonts.Ready ? "ok" : "FAIL")}");
        }
    }
}
