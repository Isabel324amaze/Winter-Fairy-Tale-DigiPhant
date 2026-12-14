// Winter Fairy Tale environment builder - core: folders, textures, materials, previews.
// Menu: Tools > Winter Fairy Tale > Build Environment Scene
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        public const string Version = "1.19.2";
        const string Root = "Assets/WinterFairyTale";
        // the Snow Ridge variant (WFT_Builder_SnowRidge.cs) builds its own scene from its own generated assets and
        // previews, so building one variant never changes the other's scene
        static string Gen => SnowRidge ? Root + "/Generated_SnowRidge" : Root + "/Generated";
        static string ScenePath => SnowRidge ? Root + "/Scenes/WinterFairyTale_SnowRidge.unity" : Root + "/Scenes/WinterFairyTale_Environment.unity";
        static string PreviewDir => SnowRidge ? Root + "/Previews/SnowRidge" : Root + "/Previews";

        static StringBuilder log = new StringBuilder();
        static Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static Dictionary<string, Texture2D> texs = new Dictionary<string, Texture2D>();
        static System.Random rng = new System.Random(20261123);

        static string ProjectRoot { get { return Directory.GetParent(Application.dataPath).FullName; } }

        [MenuItem("Tools/Winter Fairy Tale/Build Environment Scene (Rebuild)", false, 0)]
        public static void MenuBuild()
        {
            if (!EditorUtility.DisplayDialog("Winter Fairy Tale",
                "Rebuild the models, materials and prefabs in Assets/WinterFairyTale/Generated and the WinterFairyTale_Environment scene.\n" +
                "This overwrites hand edits to generated files. Continue?", "Build", "Cancel")) return;
            BuildAll(true);
            EditorUtility.DisplayDialog("Winter Fairy Tale", "Build complete. See WFT_BUILD_LOG.txt in the project root.", "OK");
        }

        // ------------------------------------------------------------------ look preset
        public enum LookStyle { Storybook = 0, DreamY2K = 1, Pastel = 2 }
        const string LookPref = "WinterFairyTale.LookStyle";
        /// <summary>Visual style, stored per machine in EditorPrefs; switch via Tools › Winter Fairy Tale › Look
        /// or a request file containing look=storybook / look=dream / look=pastel.</summary>
        public static LookStyle Look
        {
            get { return (LookStyle)EditorPrefs.GetInt(LookPref, (int)LookStyle.Pastel); }
            set { EditorPrefs.SetInt(LookPref, (int)value); }
        }
        /// <summary>Any of the dream looks (bubbles, pearls, holographic accents).</summary>
        public static bool DreamLook { get { return Look != LookStyle.Storybook; } set { Look = value ? LookStyle.DreamY2K : LookStyle.Storybook; } }
        public static bool PastelLook { get { return Look == LookStyle.Pastel; } }
        public static bool Y2KLook { get { return Look == LookStyle.DreamY2K; } }

        const string MLookPastel = "Tools/Winter Fairy Tale/Look: Pastel Dream";
        const string MLookDream = "Tools/Winter Fairy Tale/Look: Dream Y2K";
        const string MLookStory = "Tools/Winter Fairy Tale/Look: Storybook";
        [MenuItem(MLookPastel, false, 20)] static void MenuLookPastel() { Look = LookStyle.Pastel; MenuBuild(); }
        [MenuItem(MLookPastel, true)] static bool MenuLookPastelCheck() { Menu.SetChecked(MLookPastel, Look == LookStyle.Pastel); return true; }
        [MenuItem(MLookDream, false, 21)] static void MenuLookDream() { Look = LookStyle.DreamY2K; MenuBuild(); }
        [MenuItem(MLookDream, true)] static bool MenuLookDreamCheck() { Menu.SetChecked(MLookDream, Look == LookStyle.DreamY2K); return true; }
        [MenuItem(MLookStory, false, 22)] static void MenuLookStory() { Look = LookStyle.Storybook; MenuBuild(); }
        [MenuItem(MLookStory, true)] static bool MenuLookStoryCheck() { Menu.SetChecked(MLookStory, Look == LookStyle.Storybook); return true; }

        // ------------------------------------------------------------------ lighting grade (Pastel look only)
        /// <summary>Classic = the original flat high-key pastel light. Cinematic = same palette with a real key / fill ratio:
        /// stronger warm sun, cooler and darker ambient, deeper lavender shadows, more aerial haze, bloom on light sources
        /// only, and a rose-gold coaster that separates from the white forest. Stored per machine in EditorPrefs; switch via
        /// Tools › Winter Fairy Tale › Grade or a request file containing grade=cinematic / grade=classic.</summary>
        public enum GradeStyle { Classic = 0, Cinematic = 1 }
        const string GradePref = "WinterFairyTale.Grade";
        public static GradeStyle Grade
        {
            get { return (GradeStyle)EditorPrefs.GetInt(GradePref, (int)GradeStyle.Cinematic); }
            set { EditorPrefs.SetInt(GradePref, (int)value); }
        }
        /// <summary>True when the cinematic grade applies (it is only defined for the Pastel look).</summary>
        public static bool Cinematic { get { return PastelLook && Grade == GradeStyle.Cinematic; } }

        const string MGradeCine = "Tools/Winter Fairy Tale/Grade: Cinematic";
        const string MGradeClassic = "Tools/Winter Fairy Tale/Grade: Classic";
        [MenuItem(MGradeCine, false, 40)] static void MenuGradeCine() { Grade = GradeStyle.Cinematic; MenuBuild(); }
        [MenuItem(MGradeCine, true)] static bool MenuGradeCineCheck() { Menu.SetChecked(MGradeCine, Grade == GradeStyle.Cinematic); return true; }
        [MenuItem(MGradeClassic, false, 41)] static void MenuGradeClassic() { Grade = GradeStyle.Classic; MenuBuild(); }
        [MenuItem(MGradeClassic, true)] static bool MenuGradeClassicCheck() { Menu.SetChecked(MGradeClassic, Grade == GradeStyle.Classic); return true; }

        // ------------------------------------------------------------------ render quality
        /// <summary>High = the team's target machines (Apple M4 Max / M5 Pro class): 4 shadow cascades at 4096, high soft
        /// shadows, full-resolution SSAO, 4x MSAA, and room for more point lights. Laptop = the original budget for
        /// ordinary student PCs. Stored per machine in EditorPrefs; switch via Tools › Winter Fairy Tale › Quality or a
        /// request file containing quality=high / quality=laptop.</summary>
        public enum QualityTier { Laptop = 0, High = 1 }
        const string QualityPref = "WinterFairyTale.Quality";
        public static QualityTier Quality
        {
            get { return (QualityTier)EditorPrefs.GetInt(QualityPref, (int)QualityTier.High); }
            set { EditorPrefs.SetInt(QualityPref, (int)value); }
        }
        public static bool HighQuality { get { return Quality == QualityTier.High; } }

        const string MQualHigh = "Tools/Winter Fairy Tale/Quality: High (M4 Max class)";
        const string MQualLaptop = "Tools/Winter Fairy Tale/Quality: Laptop";
        [MenuItem(MQualHigh, false, 60)] static void MenuQualHigh() { Quality = QualityTier.High; MenuBuild(); }
        [MenuItem(MQualHigh, true)] static bool MenuQualHighCheck() { Menu.SetChecked(MQualHigh, Quality == QualityTier.High); return true; }
        [MenuItem(MQualLaptop, false, 61)] static void MenuQualLaptop() { Quality = QualityTier.Laptop; MenuBuild(); }
        [MenuItem(MQualLaptop, true)] static bool MenuQualLaptopCheck() { Menu.SetChecked(MQualLaptop, Quality == QualityTier.Laptop); return true; }

        [MenuItem("Tools/Winter Fairy Tale/Capture Previews", false, 1)]
        public static void MenuCapture()
        {
            CaptureOnly();
        }

        public static void CaptureOnly()
        {
            log = new StringBuilder();
            Log("WinterFairyTale capture " + Version + " @ " + DateTime.Now);
            try
            {
                var scene = SceneManager.GetActiveScene();
                if (scene.path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                CapturePreviews();
            }
            catch (Exception e) { Log("FATAL " + e); }
            WriteLog();
        }

        /// <summary>Also render the boss character sheets (Previews/BossSheet_*.png) in the next build (request file: boss-sheet).</summary>
        public static bool BossSheetRequested;

        public static void BuildAll(bool capture)
        {
            log = new StringBuilder();
            mats.Clear(); prefabs.Clear(); texs.Clear();
            rng = new System.Random(20261123);
            Log("WinterFairyTale builder " + Version + " @ " + DateTime.Now + "  Unity " + Application.unityVersion + "  look: " + Look + (PastelLook ? "  grade: " + Grade : "") + "  quality: " + Quality + "  scene: " + (SnowRidge ? "Snow Ridge" : "classic"));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                PrepareScene();
                Step("Folders", EnsureFolders);
                Step("Textures", BuildTextures);
                Step("Materials", BuildMaterials);
                Step("Prefabs", BuildPrefabs);
                Step("Scene", BuildScene);
                if (BossSheetRequested) Step("BossSheets", CaptureBossSheets);
            BossSheetRequested = false;
                if (capture) Step("Previews", CapturePreviews);
            }
            catch (Exception e) { Log("FATAL " + e); }
            Log("Total " + sw.Elapsed.TotalSeconds.ToString("F1") + " s");
            WriteLog();
        }

        static void WriteLog()
        {
            try { File.WriteAllText(Path.Combine(ProjectRoot, "WFT_BUILD_LOG.txt"), log.ToString()); } catch (Exception) { }
            Debug.Log("[WinterFairyTale]\n" + log);
        }

        static void Log(string s) { log.AppendLine(s); }

        static void Step(string name, Action a)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                a();
                Log("[OK]   " + name + " (" + sw.Elapsed.TotalSeconds.ToString("F1") + " s)");
            }
            catch (Exception e)
            {
                Log("[FAIL] " + name + ": " + e);
            }
        }

        static void PrepareScene()
        {
            // Keep user work safe: save any other modified scene before we switch.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isDirty && !string.IsNullOrEmpty(s.path) && s.path != ScenePath) EditorSceneManager.SaveScene(s);
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        // ------------------------------------------------------------------ folders
        static void EnsureFolders()
        {
            if (AssetDatabase.IsValidFolder(Gen)) AssetDatabase.DeleteAsset(Gen);
            foreach (var f in new[]
            {
                Gen + "/Materials", Gen + "/Meshes", Gen + "/Textures", Gen + "/Settings",
                Gen + "/Prefabs/Nature", Gen + "/Prefabs/Architecture", Gen + "/Prefabs/Castle", Gen + "/Prefabs/Props",
                Root + "/Scenes", PreviewDir
            }) MakeFolder(f);
        }

        static void MakeFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        // ------------------------------------------------------------------ textures
        static void BuildTextures()
        {
            texs["T_SoftDot"] = MakeTex("T_SoftDot", 64, (x, y) =>
            {
                float r2 = x * x + y * y;
                float a = Mathf.Clamp01(Mathf.Exp(-r2 * 5f) * 1.15f - 0.02f);
                return new Color(1, 1, 1, a);
            });
            texs["T_Sparkle"] = MakeTex("T_Sparkle", 128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float core = Mathf.Exp(-r * r * 60f);
                float glow = Mathf.Exp(-r * r * 9f) * 0.35f;
                float ray1 = Mathf.Exp(-Mathf.Abs(y) * 55f) * Mathf.Clamp01(1f - Mathf.Abs(x));
                float ray2 = Mathf.Exp(-Mathf.Abs(x) * 55f) * Mathf.Clamp01(1f - Mathf.Abs(y));
                float dx = (x + y) * 0.7071f, dy = (x - y) * 0.7071f;
                float ray3 = (Mathf.Exp(-Mathf.Abs(dy) * 70f) * Mathf.Clamp01(1f - Mathf.Abs(dx) * 1.8f) +
                              Mathf.Exp(-Mathf.Abs(dx) * 70f) * Mathf.Clamp01(1f - Mathf.Abs(dy) * 1.8f)) * 0.35f;
                float a = Mathf.Clamp01(core + glow + (ray1 + ray2) * 0.9f + ray3);
                return new Color(1, 1, 1, a);
            });
            // soap bubble: thin iridescent rim (hue changes around the circle), nearly clear centre, one highlight
            texs["T_Bubble"] = MakeTex("T_Bubble", 128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                if (r > 1f) return new Color(1, 1, 1, 0);
                float ang = Mathf.Atan2(y, x) / (Mathf.PI * 2f) + 0.5f;
                float h = Mathf.Repeat(ang * 1.5f + r * 0.4f, 1f) * 3f;
                Color mint = new Color(0.62f, 0.98f, 0.88f), lav = new Color(0.78f, 0.68f, 1f), pink = new Color(1f, 0.70f, 0.90f);
                Color film = h < 1f ? Color.Lerp(mint, lav, h) : h < 2f ? Color.Lerp(lav, pink, h - 1f) : Color.Lerp(pink, mint, h - 2f);
                float rim = Mathf.Exp(-Mathf.Pow((r - 0.9f) / 0.07f, 2f));
                float fill = 0.03f + 0.10f * Mathf.Pow(r, 4f);
                float hx = x + 0.36f, hy = y - 0.4f;
                float spot = Mathf.Exp(-(hx * hx + hy * hy) / 0.012f);
                float a = Mathf.Clamp01(rim * 0.85f + fill + spot);
                Color c = Color.Lerp(film, Color.white, Mathf.Clamp01(spot * 1.2f));
                c.a = a;
                return c;
            });
            // soft cumulus puff for the cloud sea: lit pink-white on top, lavender underneath
            texs["T_CloudPuff"] = MakeTex("T_CloudPuff", 256, (x, y) =>
            {
                // three overlapping billows -> a dense cumulus puff, lit pink-white on top, lavender underneath
                float n = 0.5f + 0.5f * WNoise.Fbm(new Vector3(x * 2.4f, y * 2.4f, 0.3f), 5, 21);
                float b1 = 1f - Mathf.Sqrt((x + 0.32f) * (x + 0.32f) + (y + 0.05f) * (y + 0.05f) * 1.3f) / 0.55f;
                float b2 = 1f - Mathf.Sqrt((x - 0.30f) * (x - 0.30f) + (y + 0.12f) * (y + 0.12f) * 1.3f) / 0.5f;
                float b3 = 1f - Mathf.Sqrt(x * x + (y - 0.12f) * (y - 0.12f) * 1.1f) / 0.6f;
                float d = Mathf.Max(b1, Mathf.Max(b2, b3)) + (n - 0.5f) * 0.35f;
                float a = Mathf.Clamp01(d * 3.2f);
                a *= Mathf.Clamp01((y + 0.62f) * 4f); // flat bottom
                float lit = Mathf.Clamp01(0.35f + y * 0.9f + (n - 0.5f) * 0.6f);
                Color c = Color.Lerp(new Color(0.96f, 0.82f, 0.90f), new Color(1f, 0.96f, 0.97f), lit);   // blush underside: the old lavender one read as dark smog over the white forest
                c.a = a;
                return c;
            });
            texs["T_MistPuff"] = MakeTex("T_MistPuff", 128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float n = 0.65f + 0.35f * WNoise.Fbm(new Vector3(x * 2.5f, y * 2.5f, 0.5f), 4, 7);
                float a = Mathf.Clamp01((1f - Mathf.SmoothStep(0f, 1f, r)) * n);
                return new Color(1, 1, 1, a * a);
            });
        }

        static Texture2D MakeTex(string name, int size, Func<float, float, Color> f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t.SetPixel(x, y, f((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f));
            t.Apply();
            string path = Gen + "/Textures/" + name + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ materials
        static Shader litShader, particleShader, skyShader, iriShader, satinShader, glassShader;
        static Shader snowShader, waterShader;   // cinematic grade only (null = fall back to the classic materials)
        static Shader iceShader;                 // the lake is frozen (Pastel): WFT_Ice; null = the water shaders below

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        /// <summary>Pastel Dream key light: low warm three-quarter light from the front-left of the hero view
        /// (lit faces go cream/pink, shadows stay light lavender; the satin rim supplies the glow edges).</summary>
        static readonly Vector3 PastelSunEuler = new Vector3(18f, 55f, 0f);

        // Pastel Dream colour table: every ordinary material is re-coloured and rendered as soft satin
        static readonly Dictionary<string, Color> PastelColors = new Dictionary<string, Color>
        {
            { "M_Snow", new Color(0.94f, 0.91f, 0.97f) }, { "M_SnowPath", new Color(1.0f, 0.84f, 0.88f) }, { "M_SnowBright", new Color(0.97f, 0.95f, 1.0f) },
            // white snow forest with a cotton-candy blush: frosted white firs, faint pink / ice-blue / lavender variants
            { "M_PineFoliage", new Color(0.99f, 0.97f, 1.0f) }, { "M_PineFoliageFrost", new Color(0.92f, 0.96f, 1.0f) }, { "M_PineFoliagePink", new Color(1.0f, 0.85f, 0.91f) },
            { "M_FarPine", new Color(0.90f, 0.89f, 0.99f) }, { "M_Bark", new Color(0.97f, 0.84f, 0.88f) },   // pearl-pink trunks
            { "M_BlossomPink", new Color(1.0f, 0.88f, 0.93f) }, { "M_BlossomLavender", new Color(0.91f, 0.87f, 1.0f) }, { "M_GoldenLeaves", new Color(1.0f, 0.94f, 0.78f) }, // blush / lavender / butter
            { "M_Bush", new Color(1.0f, 0.93f, 0.97f) }, { "M_FrostGrass", new Color(0.95f, 0.94f, 1.0f) }, { "M_Rock", new Color(0.86f, 0.80f, 0.92f) },
            { "M_StonePink", new Color(1.0f, 0.84f, 0.88f) }, { "M_StoneCream", new Color(0.98f, 0.91f, 0.88f) }, { "M_StoneLavender", new Color(0.86f, 0.80f, 0.98f) },
            // champagne-pearl castle with rose-gold roofs and trim: warm and mid-valued so it stands out against the cool sky
            { "M_CastleWall", new Color(0.98f, 0.88f, 0.84f) }, { "M_RoofLavender", new Color(0.93f, 0.78f, 0.80f) }, { "M_RoofPink", new Color(0.92f, 0.66f, 0.66f) },
            { "M_Door", new Color(0.99f, 0.80f, 0.70f) }, { "M_Wood", new Color(0.92f, 0.80f, 0.84f) }, { "M_Gold", new Color(1.0f, 0.76f, 0.62f) },
            // coaster track: violet spine + lavender ties under the white rails, so the track reads against the snow and the white forest
            { "M_Wire", new Color(0.95f, 0.88f, 0.94f) }, { "M_TrackSpine", new Color(0.50f, 0.38f, 0.86f) }, { "M_TrackTie", new Color(0.80f, 0.74f, 0.98f) },
            { "M_Support", new Color(1.0f, 0.98f, 1.0f) }, { "M_MountainSnow", new Color(0.91f, 0.87f, 0.99f) }, { "M_MountainRock", new Color(0.55f, 0.53f, 0.86f) },
            { "M_MountainRockDeep", new Color(0.45f, 0.43f, 0.79f) },
        };

        // Cinematic grade: colours that replace the Pastel table above. The forest stays white and the snow stays lavender;
        // the coaster turns rose gold / champagne / orchid so it reads against both, and the far forest steps back a little.
        static readonly Dictionary<string, Color> CinematicColors = new Dictionary<string, Color>
        {
            { "M_Snow", new Color(0.90f, 0.87f, 0.97f) }, { "M_PineFoliage", new Color(0.97f, 0.95f, 0.99f) }, { "M_FarPine", new Color(0.88f, 0.87f, 0.98f) },
            { "M_TrackSpine", new Color(0.66f, 0.56f, 0.90f) }, { "M_TrackTie", new Color(0.95f, 0.86f, 0.90f) }, { "M_Support", new Color(0.96f, 0.82f, 0.80f) },
        };

        /// <summary>Cinematic grade: lets form and cast shadows show again on the satin materials that the classic grade
        /// keeps almost shadeless (white foliage, snow, coaster steel). Called after the classic pastel setup.</summary>
        static void CinematicSatin(string name, Material sm)
        {
            if (IsCloudFoliage(name))
            {
                sm.SetFloat("_Wrap", 0.45f);                                        // was 0.65: the side away from the sun turns
                sm.SetFloat("_ShadowLift", 0.2f);                                   // was 0.6: trees shade each other
                sm.SetColor("_ShadowTint", new Color(0.84f, 0.81f, 0.97f));         // soft lavender instead of near-white
            }
            else if (name == "M_Snow" || name == "M_SnowBright")
            {
                sm.SetColor("_ShadowTint", new Color(0.74f, 0.69f, 0.95f));         // a little less saturated than the default: the darker shadows stay lavender, not electric violet
                if (name == "M_Snow")
                {
                    sm.SetFloat("_Glitter", 0.6f); sm.SetFloat("_GlitterDensity", 24f);   // fine ice sparkle close to the camera
                    if (sm.HasProperty("_Drift")) { sm.SetFloat("_Drift", 1f); sm.SetFloat("_DriftScale", 9f); sm.SetFloat("_DriftFine", 0.5f); }   // WFT_SnowSatin relief
                }
            }
            else if (name == "M_Support" || name == "M_TrackSpine" || name == "M_TrackTie")
                sm.SetColor("_ShadowTint", new Color(0.74f, 0.66f, 0.92f));
        }

        /// <summary>Pastel Dream satin settings per material: sheen, metal, rim, clearcoat, wrap, warm rim.</summary>
        static void PastelParams(string name, float smooth, float metal, out float sheen, out float met, out float rim, out float coat, out float wrap, out bool warmRim)
        {
            sheen = Mathf.Clamp(smooth * 1.4f, 0.15f, 0.7f); met = metal; rim = 0.35f; coat = 0f; wrap = 0.3f; warmRim = false;
            if (name == "M_CastleWall") { sheen = 0.7f; met = 0.35f; coat = 0.8f; rim = 0.6f; warmRim = true; }   // champagne pearl
            else if (name.StartsWith("M_Stone")) { coat = 0.6f; warmRim = true; }
            else if (name == "M_RoofPink") { sheen = 0.85f; met = 0.7f; coat = 0.9f; rim = 0.6f; warmRim = true; }   // deeper rose gold
            else if (name == "M_RoofLavender") { sheen = 0.8f; met = 0.6f; coat = 0.9f; rim = 0.6f; warmRim = true; } // champagne rose
            else if (name == "M_Gold") { sheen = 0.9f; met = 0.9f; coat = 1.0f; warmRim = true; }
            else if (name == "M_Door") { coat = 0.5f; warmRim = true; }
            else if (name == "M_Support" || name == "M_TrackSpine" || name == "M_TrackTie") { sheen = 0.6f; coat = 0.8f; }
            // foliage: soft "marshmallow / cloud" shading - very wide wrap, no gloss, broad pink glow on the silhouette
            else if (IsCloudFoliage(name)) { sheen = 0.08f; coat = 0f; rim = 0.75f; wrap = 0.65f; }
            else if (name == "M_Bark") { sheen = 0.6f; coat = 0.5f; rim = 0.45f; }                         // pearl trunks
            else if (name == "M_Snow" || name == "M_SnowBright") { coat = 0.12f; rim = 0f; }
            else if (name == "M_SnowPath") { coat = 0.5f; rim = 0f; }
            else if (name.StartsWith("M_Mountain")) { sheen = 0.1f; coat = 0.1f; rim = 0.15f; wrap = 0.3f; }
        }

        static bool IsCloudFoliage(string name)
        {
            return name.StartsWith("M_Pine") || name == "M_FarPine" || name.StartsWith("M_Blossom") || name == "M_GoldenLeaves" || name == "M_Bush" || name == "M_FrostGrass";
        }

        static Material Lit(string name, Color c, float smooth = 0.15f, float metal = 0f, bool specular = true)
        {
            if (PastelLook)
            {
                if (name == "M_LakeWater" && iceShader != null)
                {
                    // frozen lake: clear dark ice with depth, thin irregular cracks, trapped bubbles, frost patches (WFT_Ice)
                    var im = new Material(iceShader) { name = name };
                    im.SetColor("_DeepColor", new Color(0.31f, 0.36f, 0.69f));
                    im.SetColor("_IceColor", new Color(0.70f, 0.76f, 0.98f));
                    im.SetColor("_FrostColor", new Color(0.93f, 0.93f, 1.0f));
                    im.SetColor("_CrackColor", new Color(0.97f, 0.98f, 1.0f));
                    im.SetColor("_ReflectTint", new Color(0.92f, 0.93f, 1.0f));
                    im.SetFloat("_PlateScale", 0.085f); im.SetFloat("_CrackWidth", 0.010f); im.SetFloat("_FineCracks", 0.6f);
                    im.SetFloat("_InnerDepth", 0.45f); im.SetFloat("_Bubbles", 0.5f); im.SetFloat("_Frost", 0.44f);
                    im.SetFloat("_Gloss", 0.94f); im.SetFloat("_Mirror", 0.10f); im.SetFloat("_PlateTilt", 0.025f); im.SetFloat("_Sparkle", 1.2f);
                    im.enableInstancing = true;
                    AssetDatabase.CreateAsset(im, Gen + "/Materials/" + name + ".mat");
                    mats[name] = im;
                    return im;
                }
                if (name == "M_LakeWater" && waterShader != null)
                {
                    // cinematic: rippling mirror lake with sun glitter and lamp reflections (WFT_Water)
                    var wm = new Material(waterShader) { name = name };
                    wm.SetColor("_DeepColor", new Color(0.40f, 0.44f, 0.86f));
                    wm.SetColor("_ShallowColor", new Color(0.74f, 0.76f, 1.0f));
                    wm.SetColor("_ReflectTint", new Color(0.92f, 0.92f, 1.0f));
                    wm.SetFloat("_Mirror", 0.5f); wm.SetFloat("_Gloss", 0.9f);
                    wm.SetFloat("_WaveScale", 0.35f); wm.SetFloat("_WaveStrength", 0.12f); wm.SetFloat("_WaveSpeed", 0.5f);
                    wm.SetFloat("_SunGlint", 6f); wm.SetFloat("_GlintMax", 1.6f);
                    wm.enableInstancing = true;
                    AssetDatabase.CreateAsset(wm, Gen + "/Materials/" + name + ".mat");
                    mats[name] = wm;
                    return wm;
                }
                if (name == "M_LakeWater" || name == "M_PoolWater")
                {
                    // glossy pink-lavender mirror water (reflects the baked scene probe)
                    // lake: pale lavender mirror (a bluer tint turned saturated blue from above); no direct sun highlight,
                    // which burnt a white streak across it at low camera angles - the sparkle particles give the glitter
                    c = name == "M_LakeWater" ? new Color(0.78f, 0.79f, 1.0f) : new Color(0.80f, 0.86f, 1.0f);
                    smooth = 0.97f; metal = 1.0f; specular = name != "M_LakeWater";
                }
                else if (name == "M_PineFoliageFrost" && iriShader != null)
                {
                    // opal canopy plates (layered iridescent tree): pearl base with a mint / lavender / pink film
                    var om = Iri(name, new Color(0.97f, 0.96f, 1.0f), 0.4f, 0.55f, 0.75f, 0.7f, 0.9f);   // wide soft opal patches
                    om.SetColor("_ColorA", new Color(0.70f, 1.0f, 0.92f));
                    om.SetColor("_ColorB", new Color(0.82f, 0.75f, 1.0f));
                    om.SetColor("_ColorC", new Color(1.0f, 0.78f, 0.90f));
                    om.SetFloat("_EnvFake", 0.6f);
                    return om;
                }
                else if (satinShader != null)
                {
                    Color pc;
                    if (PastelColors.TryGetValue(name, out pc)) c = pc;
                    if (Cinematic && CinematicColors.TryGetValue(name, out pc)) c = pc;
                    float sheen, met, rim, coat, wrap; bool warm;
                    PastelParams(name, smooth, metal, out sheen, out met, out rim, out coat, out wrap, out warm);
                    var sm = Satin(name, c, sheen, met, rim, coat, wrap, name == "M_Snow" ? snowShader : null);
                    if (warm) sm.SetColor("_RimColor", new Color(1.0f, 0.84f, 0.76f));
                    if (IsCloudFoliage(name))
                    {
                        sm.SetFloat("_RimPower", 1.6f);                                   // wide, fuzzy edge glow
                        sm.SetColor("_RimColor", new Color(1.0f, 0.80f, 0.90f));          // cotton-candy pink
                        sm.SetColor("_ShadowTint", new Color(0.96f, 0.95f, 1.0f));        // barely-lavender shade: the forest reads white
                        sm.SetFloat("_ShadowLift", 0.6f);                                  // soft, light shadows inside the foliage
                        bool fir = name.StartsWith("M_Pine") || name == "M_FarPine";
                        sm.SetFloat("_Glitter", name == "M_FarPine" ? 0f : fir ? 0.8f : 1.0f); // crystal-leaf sparkle (off far away)
                        sm.SetFloat("_GlitterDensity", fir ? 2.5f : 3.5f);
                    }
                    if (Cinematic) CinematicSatin(name, sm);
                    return sm;
                }
            }
            var m = new Material(litShader) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            // URP derives the _SPECULARHIGHLIGHTS_OFF keyword from this float on import, so it persists
            if (!specular) m.SetFloat("_SpecularHighlights", 0f);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        /// <summary>Soft satin pastel material (WFT_SoftSatin): wrap light, lavender shadows, pink rim, soft sheen.</summary>
        static Material Satin(string name, Color c, float sheen, float metal = 0f, float rim = 0.35f, float coat = 0f, float wrap = 0.3f, Shader variant = null)
        {
            var m = new Material(variant != null ? variant : satinShader) { name = name };   // variant: a shader with the same properties (WFT_SnowSatin)
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Sheen", sheen);
            m.SetFloat("_Metal", metal);
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_Coat", coat);
            m.SetFloat("_Wrap", wrap);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        /// <summary>Clear glass / crystal (WFT_Glass, transparent); falls back to a glossy Lit material.</summary>
        static Material Glass(string name, Color tint)
        {
            if (glassShader == null) { var lm = new Material(litShader) { name = name }; lm.SetColor("_BaseColor", tint); lm.SetFloat("_Smoothness", 0.95f); AssetDatabase.CreateAsset(lm, Gen + "/Materials/" + name + ".mat"); mats[name] = lm; return lm; }
            var m = new Material(glassShader) { name = name };
            m.SetColor("_Tint", tint);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        /// <summary>Iridescent / holographic chrome (WFT_Iridescent shader); falls back to a glossy Lit material.
        /// In the Pastel Dream look crystals become clear glass and rails/pearls become pearl-white satin.</summary>
        static Material Iri(string name, Color pearlBase, float film, float hueBands, float chrome, float glow = 0.35f, float smooth = 0.85f)
        {
            if (PastelLook)
            {
                if ((name == "M_Crystal" || name == "M_CrystalMint") && satinShader != null)
                {
                    // castle central towers: solid champagne rose-gold like the floating castle reference
                    var cm = Satin(name, name == "M_Crystal" ? new Color(0.97f, 0.84f, 0.82f) : new Color(0.95f, 0.86f, 0.86f), 0.85f, 0.55f, 0.6f, 0.9f);
                    cm.SetColor("_RimColor", new Color(1.0f, 0.84f, 0.76f));
                    return cm;
                }
                if (name == "M_Crystal" || name == "M_CrystalMint" || name == "M_StatueIce")
                    return Glass(name, name == "M_CrystalMint" ? new Color(0.88f, 0.98f, 1.0f, 0.32f) : name == "M_StatueIce" ? new Color(0.92f, 0.90f, 1.0f, 0.4f) : new Color(0.95f, 0.90f, 1.0f, 0.32f));
                if (satinShader != null)
                {
                    if (name == "M_Pearl") { var pm = Satin(name, new Color(1.0f, 0.97f, 0.98f), 0.6f, 0.1f, 0.6f, 0.85f); pm.SetColor("_RimColor", new Color(0.90f, 0.88f, 1.0f)); return pm; } // lustrous white pearls
                    if (name == "M_TrackRail" && Cinematic)
                    {
                        // rose-gold rails: white rails on a white forest disappear once the light has contrast
                        var rm = Satin(name, new Color(0.94f, 0.66f, 0.68f), 0.8f, 0.55f, 0.45f, 0.9f);
                        rm.SetColor("_RimColor", new Color(1.0f, 0.84f, 0.76f));
                        rm.SetColor("_ShadowTint", new Color(0.74f, 0.66f, 0.92f));
                        return rm;
                    }
                    if (name == "M_TrackRail") return Satin(name, new Color(1.0f, 0.96f, 1.0f), 0.7f, 0f, 0.35f, 0.8f); // glossy white rails
                }
            }
            if (iriShader == null) return Lit(name, pearlBase, 0.8f, 0.3f);
            var m = new Material(iriShader) { name = name };
            m.SetColor("_Base", pearlBase);
            m.SetFloat("_FilmAmount", film);
            m.SetFloat("_HueScale", hueBands);
            m.SetFloat("_Chrome", chrome);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_Smooth", smooth);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        /// <summary>
        /// Self-lit material (windows, bulbs, stars): URP Unlit with an HDR colour above 1 so bloom catches it.
        /// (URP Lit emission needs the _EMISSION keyword, which URP's material import step clears on code-created
        /// materials - so glow is done without keywords.)
        /// </summary>
        static Material Glow(string name, Color hdr)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return Lit(name, hdr, 0.3f);
            var m = new Material(sh) { name = name };
            m.SetColor("_BaseColor", hdr);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        static Material Fx(string name, Texture2D tex, Color tint, bool additive)
        {
            Material m;
            if (particleShader != null && particleShader.name == "WinterFairyTale/SoftParticle")
            {
                m = new Material(particleShader) { name = name };
                m.SetTexture("_MainTex", tex);
                m.SetColor("_Color", tint);
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            }
            else
            {
                // Fallback: URP particle unlit (alpha blended)
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", tint);
            }
            m.renderQueue = 3000;
            AssetDatabase.CreateAsset(m, Gen + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        static Material Mat(string name)
        {
            Material m;
            if (!mats.TryGetValue(name, out m)) throw new Exception("Missing material " + name);
            return m;
        }

        static void BuildMaterials()
        {
            litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) throw new Exception("URP Lit shader not found - is this a URP project?");
            particleShader = Shader.Find("WinterFairyTale/SoftParticle");
            skyShader = Shader.Find("WinterFairyTale/GradientSky");
            satinShader = Shader.Find("WinterFairyTale/SoftSatin");
            if (satinShader == null || ShaderUtil.ShaderHasError(satinShader)) { Log("  WARN SoftSatin shader missing/error, using URP Lit"); satinShader = null; }
            glassShader = Shader.Find("WinterFairyTale/Glass");
            if (glassShader == null || ShaderUtil.ShaderHasError(glassShader)) { Log("  WARN Glass shader missing/error, using URP Lit"); glassShader = null; }
            // cinematic-only shaders: snow relief and rippling water; without them (or with a compile error) the classic materials are used
            snowShader = Cinematic && satinShader != null ? Shader.Find("WinterFairyTale/SnowSatin") : null;
            if (snowShader != null && ShaderUtil.ShaderHasError(snowShader)) { Log("  WARN SnowSatin shader error, the snow uses SoftSatin"); snowShader = null; }
            waterShader = Cinematic ? Shader.Find("WinterFairyTale/Water") : null;
            if (waterShader != null && ShaderUtil.ShaderHasError(waterShader)) { Log("  WARN Water shader error, the lake uses the mirror material"); waterShader = null; }
            iceShader = PastelLook ? Shader.Find("WinterFairyTale/Ice") : null;
            if (iceShader != null && ShaderUtil.ShaderHasError(iceShader)) { Log("  WARN Ice shader error, the lake stays water"); iceShader = null; }
            if (PastelLook) Log("  lake: " + (iceShader != null ? "frozen (WFT_Ice)" : "water"));
            if (Cinematic) Log("  cinematic shaders: snow relief " + (snowShader != null ? "on" : "OFF") + ", lake water " + (waterShader != null ? "on" : "OFF"));
            LoadDiamondShader();
            iriShader = Shader.Find("WinterFairyTale/Iridescent");
            if (iriShader == null || ShaderUtil.ShaderHasError(iriShader)) { Log("  WARN Iridescent shader missing/error, using URP Lit"); iriShader = null; }
            if (particleShader == null || ShaderUtil.ShaderHasError(particleShader)) { Log("  WARN SoftParticle shader missing/error, using URP particle fallback"); particleShader = null; }
            if (skyShader == null || ShaderUtil.ShaderHasError(skyShader)) { Log("  WARN GradientSky shader missing/error, using Skybox/Procedural"); skyShader = null; }

            bool D = Y2KLook;
            // ground & water
            Lit("M_Snow", D ? C(0.95f, 0.92f, 0.97f) : C(0.89f, 0.86f, 0.93f), D ? 0.35f : 0.25f);
            Lit("M_SnowPath", C(0.95f, 0.86f, 0.89f), 0.12f);
            Lit("M_SnowBright", D ? C(0.98f, 0.98f, 1.0f) : C(0.96f, 0.96f, 1.0f), 0.2f);
            if (D) Iri("M_LakeWater", C(0.70f, 0.92f, 0.95f), 0.6f, 1.0f, 1.6f, 0.35f, 0.95f); // holographic mirror ice
            else Lit("M_LakeWater", C(0.52f, 0.76f, 0.92f), 0.6f, 0f, false);
            Lit("M_PoolWater", C(0.56f, 0.80f, 0.93f), 0.6f, 0f, false);
            // vegetation
            Lit("M_PineFoliage", D ? C(0.42f, 0.64f, 0.66f) : C(0.42f, 0.44f, 0.60f), 0.08f);
            Lit("M_PineFoliageFrost", D ? C(0.68f, 0.90f, 0.87f) : C(0.64f, 0.72f, 0.88f), 0.1f);
            Lit("M_PineFoliagePink", C(0.88f, 0.71f, 0.82f), 0.1f);
            Lit("M_FarPine", D ? C(0.70f, 0.85f, 0.88f) : C(0.66f, 0.68f, 0.84f), 0.05f);
            Lit("M_Bark", C(0.45f, 0.35f, 0.40f), 0.1f);
            Lit("M_BlossomPink", C(0.97f, 0.77f, 0.86f), 0.12f);
            Lit("M_BlossomLavender", C(0.80f, 0.74f, 0.96f), 0.12f);
            Lit("M_GoldenLeaves", C(1.0f, 0.86f, 0.60f), 0.15f);
            Lit("M_Bush", D ? C(0.50f, 0.79f, 0.74f) : C(0.55f, 0.69f, 0.72f), 0.1f);
            Lit("M_FrostGrass", C(0.80f, 0.90f, 0.90f), 0.15f);
            Lit("M_Rock", C(0.63f, 0.61f, 0.74f), 0.22f);
            // architecture
            Lit("M_StonePink", C(0.95f, 0.80f, 0.88f), 0.25f);
            Lit("M_StoneCream", C(0.98f, 0.95f, 0.91f), 0.25f);
            Lit("M_StoneLavender", C(0.82f, 0.78f, 0.94f), 0.25f);
            Lit("M_CastleWall", C(1.00f, 0.93f, 0.88f), 0.25f);
            if (D) Iri("M_RoofLavender", C(0.58f, 0.46f, 0.86f), 0.7f, 1.6f, 0.9f, 0.5f, 0.85f);
            else Lit("M_RoofLavender", C(0.60f, 0.50f, 0.86f), 0.4f);
            if (D) Iri("M_RoofPink", C(0.92f, 0.60f, 0.78f), 0.65f, 1.4f, 0.8f, 0.45f);
            else Lit("M_RoofPink", C(0.95f, 0.70f, 0.80f), 0.4f);
            // Y2K holographic crystals: hue shifts mint -> lavender -> pink with the viewing angle
            Iri("M_Crystal", D ? C(0.70f, 0.66f, 0.86f) : C(0.86f, 0.82f, 1.0f), 1.0f, 1.5f, 1.5f, 0.9f, 0.9f);
            Iri("M_CrystalMint", D ? C(0.60f, 0.86f, 0.82f) : C(0.80f, 0.96f, 0.95f), 0.95f, 2.0f, 1.5f, 0.9f, 0.9f);
            Lit("M_Door", C(1.0f, 0.84f, 0.66f), 0.35f); // warm doorway
            Lit("M_Wood", C(0.72f, 0.58f, 0.60f), 0.2f);
            Lit("M_Gold", C(1.0f, 0.82f, 0.48f), 0.6f, 0.55f);
            Lit("M_Wire", C(0.65f, 0.62f, 0.74f), 0.2f);
            // roller coaster (pastel steel)
            Iri("M_TrackRail", C(0.98f, 0.82f, 0.92f), 1.0f, 3.0f, 1.5f, 0.7f);  // holographic rails
            if (D) Iri("M_TrackSpine", C(0.80f, 0.72f, 1.0f), 0.9f, 2.2f, 1.3f);
            else Lit("M_TrackSpine", C(0.62f, 0.52f, 0.90f), 0.5f, 0.2f);
            Lit("M_TrackTie", C(0.93f, 0.90f, 0.97f), 0.4f, 0.1f);
            if (D) Iri("M_Support", C(0.97f, 0.95f, 1.0f), 0.45f, 1.2f, 1.5f, 0.35f, 0.92f); // pearl-chrome pillars
            else Lit("M_Support", C(0.95f, 0.91f, 0.94f), 0.3f, 0.05f);
            Iri("M_StatueIce", C(0.92f, 0.95f, 1.0f), 1.0f, 1.4f, 1.6f, 0.8f, 0.95f);
            Iri("M_Pearl", C(0.95f, 0.95f, 1.0f), 0.7f, 1.6f, 1.5f, 0.6f, 0.97f); // floating chrome pearls
            // pond statue: pearl body + blush silk pedestal (pearl-fountain look)
            if (PastelLook && satinShader != null)
            {
                var sp = Satin("M_StatuePearl", new Color(0.95f, 0.92f, 0.94f), 0.45f, 0.15f, 0.5f, 0.35f, 0.55f);
                sp.SetColor("_RimColor", new Color(0.86f, 0.90f, 1.0f));     // cool pearl edge
                sp.SetFloat("_Glitter", 0.35f); sp.SetFloat("_GlitterDensity", 8f); // fine nacre sparkle
                sp.SetColor("_ShadowTint", new Color(0.86f, 0.80f, 0.98f));
                var ss = Satin("M_StatueSilk", new Color(0.99f, 0.89f, 0.92f), 0.9f, 0.1f, 0.65f, 0.25f, 0.5f);
                ss.SetFloat("_RimPower", 2.2f);
                ss.SetColor("_RimColor", new Color(1.0f, 0.93f, 0.96f));     // silk sheen on the edges
                ss.SetColor("_ShadowTint", new Color(0.86f, 0.78f, 0.96f));
            }
            else if (Y2KLook) { Iri("M_StatuePearl", C(0.97f, 0.96f, 1.0f), 0.35f, 1.2f, 1.2f, 0.4f, 0.95f); Lit("M_StatueSilk", C(0.90f, 0.82f, 0.98f), 0.6f, 0.1f); }
            else { Lit("M_StatuePearl", C(0.97f, 0.94f, 0.92f), 0.6f, 0.05f); Lit("M_StatueSilk", C(0.86f, 0.80f, 0.98f), 0.55f, 0.05f); }
            Glass("M_GlassBall", new Color(0.95f, 0.92f, 1.0f, 0.35f));                   // clear glass spheres
            Iri("M_CrystalDrop", C(0.92f, 0.95f, 1.0f), 1.0f, 1.4f, 1.6f, 0.9f, 0.95f);  // prismatic crystals hanging in the trees
            Iri("M_StatueWater", C(0.94f, 0.96f, 1.0f), 0.6f, 0.9f, 0.6f, 0.5f, 0.95f);  // iridescent fountain water
            // imported castle model (single mesh, no textures): champagne pearl fading to rose gold toward the roofs
            if (PastelLook && satinShader != null)
            {
                var ec = Satin("M_CastleExternal", new Color(0.98f, 0.82f, 0.74f), 0.7f, 0.4f, 0.55f, 0.8f);
                ec.SetColor("_RimColor", new Color(1.0f, 0.84f, 0.76f));
                ec.SetColor("_TopTint", new Color(0.88f, 0.56f, 0.60f));
                ec.SetFloat("_TopAmount", 1f);
                ec.SetColor("_ShadowTint", new Color(0.78f, 0.62f, 0.86f));
                ExternalCastleMat = ec;
            }
            else ExternalCastleMat = Lit("M_CastleExternal", Y2KLook ? C(0.96f, 0.90f, 0.98f) : C(1.00f, 0.93f, 0.88f), 0.3f);
            // glow
            bool P = PastelLook;
            // cinematic: bulbs and windows stay gold instead of clipping to white (SetColor turns these gamma values into
            // linear ones, about x^2.2; they still sit far above the bloom threshold, so they keep their glow)
            Glow("M_GlowWarm", Cinematic ? new Color(2.6f, 1.8f, 1.05f, 1f) : P ? new Color(3.6f, 2.6f, 1.8f, 1f) : new Color(3.4f, 2.7f, 1.8f, 1f));
            Glow("M_GlowWindow", Cinematic ? new Color(2.2f, 1.5f, 0.85f, 1f) : P ? new Color(3.4f, 2.4f, 1.6f, 1f) : D ? new Color(2.1f, 1.6f, 1.05f, 1f) : new Color(3.0f, 2.3f, 1.45f, 1f));
            Glow("M_GlowStar", new Color(3.2f, 2.8f, 2.0f, 1f));
            // background
            Lit("M_MountainSnow", C(0.80f, 0.79f, 0.96f), 0.12f);
            Lit("M_MountainRock", D ? C(0.62f, 0.44f, 0.80f) : C(0.44f, 0.46f, 0.80f), 0.1f);
            Lit("M_MountainRockDeep", D ? C(0.50f, 0.32f, 0.70f) : C(0.32f, 0.36f, 0.70f), 0.1f);

            // effects
            Fx("M_FX_Snow", texs["T_SoftDot"], new Color(1f, 0.97f, 1f, 0.9f), false);
            Fx("M_FX_Sparkle", texs["T_Sparkle"], D || P ? new Color(2.6f, 2.3f, 2.7f, 1f) : new Color(1.6f, 1.35f, 0.9f, 1f), true);
            Fx("M_FX_Mist", texs["T_MistPuff"], new Color(0.95f, 0.90f, 1f, D ? 0.09f : 0.14f), false);
            Fx("M_FX_SkyStar", texs["T_Sparkle"], new Color(2.2f, 1.9f, 1.2f, 1f), true);
            Fx("M_FX_Halo", texs["T_SoftDot"], new Color(1.2f, 0.95f, 0.6f, 0.5f), true);
            Fx("M_FX_Bubble", texs["T_Bubble"], new Color(1f, 1f, 1f, PastelLook ? 0.55f : 0.9f), false);
            Fx("M_FX_LampHalo", texs["T_SoftDot"], new Color(1.0f, 0.78f, 0.55f, 0.45f), true);
            Fx("M_FX_LightPool", texs["T_SoftDot"], new Color(1.0f, 0.80f, 0.60f, 0.25f), true);
            Fx("M_FX_CastleGlow", texs["T_SoftDot"], P ? new Color(1.0f, 0.83f, 0.78f, 0.10f) : D ? new Color(1.0f, 0.86f, 0.93f, 0.30f) : new Color(1.0f, 0.80f, 0.72f, 0.22f), true);
            Fx("M_FX_Cloud", texs["T_CloudPuff"], new Color(1f, 1f, 1f, 0.8f), false);   // a little see-through: soft banks, not solid blobs
            Fx("M_FX_Bokeh", texs["T_SoftDot"], new Color(1.0f, 0.86f, 0.80f, 0.55f), true);
            Fx("M_FX_SunShaft", texs["T_MistPuff"], new Color(1.0f, 0.86f, 0.72f, 0.07f), true);   // cinematic light shafts (BuildSunShafts)

            // sky
            Material sky;
            if (skyShader != null)
            {
                sky = new Material(skyShader) { name = "M_Sky" };
                if (P)
                {
                    // pastel dream: baby-blue top, lavender middle, peach-pink horizon, painterly clouds,
                    // a soft low sun glow behind the castle, no moon, only a few faint stars
                    // cool periwinkle zenith so the warm champagne castle reads clearly against it
                    sky.SetColor("_TopColor", C(0.50f, 0.55f, 0.91f));
                    sky.SetColor("_MidColor", C(0.70f, 0.66f, 0.95f));
                    sky.SetColor("_HorizonColor", C(1.00f, 0.82f, 0.83f));
                    sky.SetColor("_BottomColor", C(0.96f, 0.88f, 0.94f));
                    sky.SetFloat("_HorizonHeight", 0.17f);
                    sky.SetFloat("_TopHeight", 0.6f);
                    sky.SetFloat("_StarAmount", 0.004f);
                    sky.SetFloat("_StarStart", 0.7f);
                    sky.SetColor("_MoonColor", new Color(0f, 0f, 0f, 1f));
                    sky.SetFloat("_CloudAmount", 0.55f);
                    sky.SetFloat("_CloudScale", 1.2f);
                    sky.SetColor("_CloudLit", C(1.0f, 0.93f, 0.90f));
                    sky.SetColor("_CloudShade", C(0.80f, 0.70f, 0.93f));
                    // warm golden-pink haze low on the horizon behind the castle (hero camera -> castle direction)
                    Vector3 toCastle = new Vector3(3f, 0f, 252f).normalized; toCastle.y = 0.09f;
                    sky.SetVector("_SunDir", new Vector4(toCastle.x, toCastle.y, toCastle.z, 0f));
                    sky.SetColor("_SunGlow", new Color(1.0f, 0.80f, 0.68f, 1.4f));
                    if (Cinematic)
                    {
                        // deeper zenith and a stronger horizon glow: more gradient above the castle, same hues
                        sky.SetColor("_TopColor", C(0.44f, 0.50f, 0.90f));
                        sky.SetColor("_MidColor", C(0.67f, 0.63f, 0.94f));
                        sky.SetColor("_SunGlow", new Color(1.0f, 0.80f, 0.66f, 1.7f));
                    }
                }
                else if (D)
                {
                    // Y2K backdrop: pearl-white top fading to magenta at the horizon
                    sky.SetColor("_TopColor", C(0.93f, 0.89f, 0.98f));
                    sky.SetColor("_MidColor", C(0.88f, 0.55f, 0.88f));
                    sky.SetColor("_HorizonColor", C(0.82f, 0.32f, 0.76f));
                    sky.SetColor("_BottomColor", C(0.94f, 0.86f, 0.94f));
                    sky.SetFloat("_HorizonHeight", 0.30f);
                    sky.SetFloat("_TopHeight", 0.80f);
                    sky.SetFloat("_StarStart", 0.55f);
                }
                else
                {
                    sky.SetColor("_TopColor", C(0.22f, 0.24f, 0.56f));
                    sky.SetColor("_MidColor", C(0.50f, 0.48f, 0.82f));
                    sky.SetColor("_HorizonColor", C(1.00f, 0.76f, 0.78f));
                    sky.SetColor("_BottomColor", C(0.92f, 0.86f, 0.94f));
                    sky.SetFloat("_HorizonHeight", 0.36f);
                    sky.SetFloat("_TopHeight", 0.80f);
                    sky.SetFloat("_StarStart", 0.30f);
                }
            }
            else
            {
                sky = new Material(Shader.Find("Skybox/Procedural")) { name = "M_Sky" };
                sky.SetColor("_SkyTint", C(0.8f, 0.72f, 0.95f));
                sky.SetColor("_GroundColor", C(0.93f, 0.88f, 0.95f));
                sky.SetFloat("_AtmosphereThickness", 0.7f);
            }
            AssetDatabase.CreateAsset(sky, Gen + "/Materials/M_Sky.mat");
            mats["M_Sky"] = sky;
            BuildDiamondMaterials();
            BuildInteriorMaterials();
            BuildPartyHallMaterials();
            BuildBossMaterials();
            // properties set after CreateAsset (rim colours, glitter, film colours...) only reach the .mat files
            if (SnowRidge) SnowRidgeMaterials();
            // when the material is marked dirty - otherwise they are lost as soon as Unity reloads the asset
            foreach (var m in mats.Values) if (m != null) EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Log("  materials: " + mats.Count);
        }

        // ------------------------------------------------------------------ prefab helpers
        static GameObject SaveMeshPrefab(string folder, string name, MeshBuilder mb, params string[] matNames)
        {
            if (mb.SubCount != matNames.Length) throw new Exception(name + ": submesh/material count mismatch");
            var mesh = mb.ToMesh(name);
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/" + name + ".asset");
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = matNames.Select(Mat).ToArray();
            mr.shadowCastingMode = ShadowCastingMode.On;
            string p = Gen + "/Prefabs/" + folder + "/" + name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, p);
            UnityEngine.Object.DestroyImmediate(go);
            prefabs[name] = prefab;
            return prefab;
        }

        /// <summary>
        /// Prefab with a LODGroup: LOD0 (detailed) above lod0Height screen fraction, optional LOD1 (simplified),
        /// culled below cullHeight. Keeps far/small objects cheap on student PCs.
        /// </summary>
        static GameObject SaveLODPrefab(string folder, string name, MeshBuilder lod0, string[] mats0,
            MeshBuilder lod1, string[] mats1, float lod0Height, float cullHeight, bool castShadows)
        {
            var root = new GameObject(name);
            var r0 = LodChild(root.transform, name + "_LOD0", lod0, mats0, castShadows);
            var lods = new List<LOD>();
            if (lod1 != null)
            {
                var r1 = LodChild(root.transform, name + "_LOD1", lod1, mats1, castShadows);
                lods.Add(new LOD(lod0Height, new Renderer[] { r0 }));
                lods.Add(new LOD(cullHeight, new Renderer[] { r1 }));
            }
            else lods.Add(new LOD(cullHeight, new Renderer[] { r0 }));
            var lg = root.AddComponent<LODGroup>();
            lg.SetLODs(lods.ToArray());
            lg.RecalculateBounds();
            string p = Gen + "/Prefabs/" + folder + "/" + name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, p);
            UnityEngine.Object.DestroyImmediate(root);
            prefabs[name] = prefab;
            return prefab;
        }

        static Renderer LodChild(Transform parent, string name, MeshBuilder mb, string[] matNames, bool castShadows)
        {
            if (mb.SubCount != matNames.Length) throw new Exception(name + ": submesh/material count mismatch");
            var mesh = mb.ToMesh(name);
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/" + name + ".asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = matNames.Select(Mat).ToArray();
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return mr;
        }

        /// <summary>Mesh object directly in the scene (mesh saved as asset).</summary>
        static GameObject SceneMesh(string name, Transform parent, MeshBuilder mb, params string[] matNames)
        {
            if (mb.SubCount != matNames.Length) throw new Exception(name + ": submesh/material count mismatch");
            var mesh = mb.ToMesh(name);
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/" + name + ".asset");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = matNames.Select(Mat).ToArray();
            return go;
        }

        static GameObject Place(string prefab, Transform parent, Vector3 pos, float rotY = 0f, float scale = 1f, float tiltX = 0f, float tiltZ = 0f)
        {
            GameObject src;
            if (!prefabs.TryGetValue(prefab, out src)) throw new Exception("Missing prefab " + prefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(tiltX, rotY, tiltZ);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        static GameObject PlaceLocal(string prefab, Transform parent, Vector3 localPos, float rotY = 0f, float scale = 1f)
        {
            GameObject src;
            if (!prefabs.TryGetValue(prefab, out src)) throw new Exception("Missing prefab " + prefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        static float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        static Vector2 V2(float x, float y) { return new Vector2(x, y); }

        // ------------------------------------------------------------------ previews
        struct PreviewShot { public string camName, file; }

        static void CapturePreviews()
        {
            var camRoot = GameObject.Find("_PreviewCameras");
            if (camRoot == null) throw new Exception("_PreviewCameras not found");
            foreach (var fxName in new[] { "_Atmosphere_FX", "_Dream_Y2K_FX", "Coaster_Diamonds", "Coaster_Bosses", "L2_Mist" })
            {
                var fxRoot = GameObject.Find(fxName);
                if (fxRoot != null)
                    foreach (var ps in fxRoot.GetComponentsInChildren<ParticleSystem>())
                    {
                        ps.Simulate(40f, true, true);
                        if (ps.name.StartsWith("Clouds_") || ps.name.StartsWith("Glow_"))
                        {
                            var buf = new ParticleSystem.Particle[1];
                            int got = ps.GetParticles(buf);
                            Log("  fx check " + ps.name + ": " + ps.particleCount + " particles" + (got > 0 ? ", first at " + buf[0].position.ToString("F0") + " size " + buf[0].GetCurrentSize(ps).ToString("F0") : ""));
                        }
                    }
            }

            const int W = 1600, H = 900;
            int n = 0;
            var mainCam = Camera.main;
            // Warm-up pass: the very first offscreen render after a rebuild can use stale lighting/material data.
            DynamicGI.UpdateEnvironment();
            for (int pass = 0; pass < 2; pass++)
                foreach (Transform t in camRoot.transform)
                {
                    var cam = t.GetComponent<Camera>();
                    if (cam == null) continue;
                    var tmp = RenderTexture.GetTemporary(320, 180, 24);
                    bool was = cam.enabled;
                    cam.enabled = true;
                    cam.targetTexture = tmp;
                    try { cam.Render(); } catch (Exception) { }
                    cam.targetTexture = null;
                    cam.enabled = was;
                    RenderTexture.ReleaseTemporary(tmp);
                }
            foreach (Transform t in camRoot.transform)
            {
                var cam = t.GetComponent<Camera>();
                if (cam == null) continue;
                LevelsPreviewState(t.name);   // story levels: fire / dark hall / stand-ins as this view needs them
                bool isMap = t.name.Contains("TopDown");
                bool fog = RenderSettings.fog;
                if (isMap) RenderSettings.fog = false;
                FollowSnow(cam);
                // render into an HDR target (so bloom sees the real emissive values), then resolve to 8-bit sRGB
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                rt.antiAliasing = 1;
                var ldr = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                bool was = cam.enabled, hdr = cam.allowHDR;
                cam.enabled = true;
                cam.allowHDR = true;
                cam.targetTexture = rt;
                try { cam.Render(); } catch (Exception e) { Log("  render error " + t.name + ": " + e.Message); }
                var prev = RenderTexture.active;   // before the Blit (it makes ldr active): releasing an active texture logs a warning
                Graphics.Blit(rt, ldr);
                RenderTexture.active = ldr;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev == rt || prev == ldr ? null : prev;
                cam.allowHDR = hdr;
                ldr.Release();
                UnityEngine.Object.DestroyImmediate(ldr);
                if (isMap) DrawMapOverlay(tex, cam);
                cam.targetTexture = null;
                cam.enabled = was;
                RenderSettings.fog = fog;
                string file = PreviewDir + "/" + t.name + ".png";
                File.WriteAllBytes(file, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                n++;
            }
            if (mainCam != null) FollowSnow(mainCam);
            LevelsPreviewState(null);
            AssetDatabase.Refresh();
            Log("  previews: " + n + " -> " + PreviewDir);
        }

        /// <summary>Moves the camera-following snow emitter above/in front of a camera and pre-simulates it,
        /// so every preview shows falling snow (at runtime the emitter is parented to the main camera).</summary>
        static void FollowSnow(Camera cam)
        {
            var go = GameObject.Find("Snow_FollowCamera");
            if (go == null) return;
            var ps = go.GetComponent<ParticleSystem>();
            if (ps == null) return;
            if (cam.orthographic) { ps.Clear(); return; }
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            go.transform.position = cam.transform.position + Vector3.up * 14f + fwd * 26f;
            ps.Simulate(15f, true, true);
            var bub = GameObject.Find("Bubbles_FollowCamera");
            if (bub != null)
            {
                var bps = bub.GetComponent<ParticleSystem>();
                bub.transform.position = cam.transform.position + Vector3.up * 2f + fwd * 18f;
                if (bps != null) bps.Simulate(30f, true, true);
            }
        }

        static void DrawMapOverlay(Texture2D tex, Camera cam)
        {
            var track = UnityEngine.Object.FindAnyObjectByType<CoasterTrack>();
            if (track != null && track.points.Count > 1) DrawPolyline(tex, cam, track.points, new Color(1f, 0.45f, 0.8f), 3, track.closedLoop);
            var corridorObj = GameObject.Find("RideCorridor_Reserved");
            if (corridorObj != null)
            {
                var rz = corridorObj.GetComponent<ReservedZone>();
                if (rz != null) DrawPolyline(tex, cam, rz.points, new Color(0.2f, 0.85f, 1f), 3, true);
            }
            foreach (var rz in UnityEngine.Object.FindObjectsByType<ReservedZone>(FindObjectsInactive.Exclude))
            {
                if (rz.kind != ReservedZone.Kind.Circle) continue;
                var pts = new List<Vector3>();
                for (int i = 0; i < 64; i++)
                {
                    float a = i * Mathf.PI * 2f / 64f;
                    pts.Add(rz.transform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rz.radius);
                }
                var col = rz.color; col.a = 1f;
                DrawPolyline(tex, cam, pts, col, 3, true);
            }
            tex.Apply();
        }

        static void DrawPolyline(Texture2D tex, Camera cam, IList<Vector3> pts, Color col, int thick, bool closed)
        {
            int n = pts.Count;
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                Vector3 a = cam.WorldToScreenPoint(pts[i]);
                Vector3 b = cam.WorldToScreenPoint(pts[(i + 1) % n]);
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y))) + 1;
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    int x = Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t)), y = Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, t));
                    for (int dx = -thick / 2; dx <= thick / 2; dx++)
                        for (int dy = -thick / 2; dy <= thick / 2; dy++)
                        {
                            int px = x + dx, py = y + dy;
                            if (px >= 0 && py >= 0 && px < tex.width && py < tex.height) tex.SetPixel(px, py, col);
                        }
                }
            }
        }
    }
}
