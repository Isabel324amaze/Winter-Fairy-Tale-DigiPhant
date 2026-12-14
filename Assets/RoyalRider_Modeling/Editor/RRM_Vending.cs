// Water vending machines with elephant-shaped bottles, one beside each of the Boss 2/3/4 stops
// (candle / ghost / giant; the coal boss in the villa kitchen gets none).
// Style: mint jelly vending machine (reference photo) + our winter pastel world (cream frosting trim,
// snow cap, lavender shadows, soft gold). Each boss is a fire, so the machines sell water: the sign colour
// follows that boss's fire (candle = soft gold, ghost = purple, never blue, giant = ice cyan).
// Everything is generated here: meshes -> Models/VendingMachine, materials -> Materials/VendingMachine,
// prefabs -> Prefabs/WaterVendingMachine_<Boss>.prefab, scene objects under RRM_WaterVendingMachines.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WinterFairyTale;
using WinterFairyTale.EditorTools;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        const string VmMeshDir = Root + "/Models/VendingMachine";
        const string VmMatDir = Root + "/Materials/VendingMachine";
        const string PrefabDir = Root + "/Prefabs";
        const string PreviewDir = Root + "/Previews";
        const string SceneRootName = "RRM_WaterVendingMachines";

        class Theme
        {
            public string boss, label;
            public Color accent, glow;
            public int colorShift;
        }

        static readonly Theme[] Themes =
        {
            new Theme { boss = "candle", label = "Candle", accent = new Color(1.00f, 0.84f, 0.55f), glow = new Color(1.80f, 1.30f, 0.55f), colorShift = 0 },
            new Theme { boss = "ghost",  label = "Ghost",  accent = new Color(0.82f, 0.66f, 1.00f), glow = new Color(1.45f, 0.80f, 1.85f), colorShift = 1 },
            new Theme { boss = "giant",  label = "Giant",  accent = new Color(0.64f, 0.93f, 0.97f), glow = new Color(0.70f, 1.55f, 1.70f), colorShift = 2 },
        };

        // ---------------- dimensions (metres). Origin = floor centre, the glass front faces +Z. ----------------
        // "u" runs to the viewer's right when standing in front of the machine, so x = -u.
        const float HW = 0.625f, HD = 0.36f, BodyTop = 2.05f, FootH = 0.06f, BaseTop = 0.14f;
        const float WinU0 = -0.53f, WinU1 = 0.26f, WinY0 = 0.72f, RowH = 0.40f, WinY1 = WinY0 + 3 * RowH; // 1.92
        const int Cols = 5, Rows = 3;
        const float ColW = (WinU1 - WinU0) / Cols;                       // 0.158
        const float LinerZ = -0.21f, GlassZ = 0.305f, BandZ0 = 0.30f, FrontZ = 0.36f;
        const float LedgeZ0 = 0.215f, LedgeZ1 = 0.285f, LedgeH = 0.09f, ShelfT = 0.02f;
        const float DispU0 = -0.40f, DispU1 = 0.14f, DispY0 = 0.25f, DispY1 = 0.60f, DispBackZ = 0.08f;
        const float BottleScale = 1.05f;
        const float BottleFrontZ = 0.096f, BottleBackZ = -0.10f;

        static Vector3 P(float u, float y, float z) => new Vector3(-u, y, z);

        // ---------------- materials ----------------
        static Material GetMat(string name, Shader sh)
        {
            Directory.CreateDirectory(VmMatDir);
            string p = VmMatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); }
            else if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true;
            return m;
        }

        static Material Satin(string name, Color c, float sheen = 0.45f, float metal = 0f, float rim = 0.45f, float coat = 0.5f, float glitter = 0f)
        {
            var sh = Shader.Find("WinterFairyTale/SoftSatin");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = GetMat(name, sh);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Sheen", sheen);
            m.SetFloat("_Metal", metal);
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_Coat", coat);
            m.SetFloat("_Wrap", 0.4f);
            m.SetColor("_ShadowTint", new Color(0.80f, 0.74f, 0.96f));
            m.SetColor("_RimColor", new Color(1.0f, 0.90f, 0.97f));
            m.SetFloat("_Glitter", glitter);
            m.SetFloat("_GlitterDensity", 10f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GlassMat(string name, Color tint)
        {
            var sh = Shader.Find("WinterFairyTale/Glass");
            if (sh == null) return Satin(name, tint, 0.9f, 0f, 0.6f, 1f);
            var m = GetMat(name, sh);
            m.SetColor("_Tint", tint);
            m.SetColor("_EdgeColor", new Color(0.92f, 1.0f, 0.98f, 1f));
            m.SetFloat("_Rainbow", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GlowMat(string name, Color hdr)
        {
            var m = GetMat(name, Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", hdr);
            EditorUtility.SetDirty(m);
            return m;
        }

        // bottle / icon palette: pink, lavender, butter, milk, mint, peach, ice
        static readonly string[] BottleNames = { "Pink", "Lavender", "Butter", "Milk", "Mint", "Peach", "Ice" };
        static readonly Color[] BottleColors =
        {
            new Color(1.00f, 0.62f, 0.78f), new Color(0.72f, 0.60f, 1.00f), new Color(1.00f, 0.88f, 0.50f),
            new Color(1.00f, 0.98f, 0.95f), new Color(0.52f, 0.92f, 0.80f), new Color(1.00f, 0.72f, 0.60f),
            new Color(0.60f, 0.80f, 1.00f),
        };
        // colour index per slot, top row first (like the photo: every row mixes the colours)
        static readonly int[,] SlotColors =
        {
            { 0, 1, 2, 3, 4 },
            { 0, 1, 3, 5, 6 },
            { 3, 5, 1, 2, 0 },
        };

        // ---------------- build ----------------
        static void BuildVending()
        {
            Directory.CreateDirectory(VmMeshDir);
            Directory.CreateDirectory(PrefabDir);
            var t = Track();
            if (t == null) { Log("FAIL vending: no CoasterTrack in the scene"); return; }

            // shared materials
            var mBody = Satin("M_VM_BodyMint", new Color(0.50f, 0.92f, 0.78f), 0.55f, 0f, 0.55f, 0.75f, 0.25f);
            var mInner = Satin("M_VM_InnerMint", new Color(0.88f, 0.99f, 0.95f), 0.35f, 0f, 0.3f, 0.3f);
            var mCream = Satin("M_VM_Cream", new Color(0.99f, 0.97f, 0.93f), 0.4f, 0f, 0.35f, 0.4f);
            var mPink = Satin("M_VM_ButtonPink", new Color(1.00f, 0.60f, 0.76f), 0.6f, 0f, 0.5f, 0.9f);
            var mMetal = Satin("M_VM_Silver", new Color(0.88f, 0.88f, 0.95f), 0.85f, 0.9f, 0.4f, 0.6f);
            var mInk = Satin("M_VM_Ink", new Color(0.32f, 0.25f, 0.42f), 0.3f, 0f, 0.2f, 0.3f);
            var mSnow = Satin("M_VM_Snow", new Color(0.99f, 0.98f, 1.00f), 0.3f, 0f, 0.5f, 0.2f, 0.9f);
            var mStarLav = Satin("M_VM_StickerLavender", new Color(0.84f, 0.74f, 1.00f), 0.6f, 0.2f, 0.6f, 0.8f, 0.6f);
            var mGold = Satin("M_VM_IconGold", new Color(1.00f, 0.82f, 0.45f), 0.7f, 0.4f, 0.4f, 0.7f);
            var mBlue = Satin("M_VM_IconBlue", new Color(0.58f, 0.78f, 1.00f), 0.5f, 0f, 0.4f, 0.6f);
            var mGlass = GlassMat("M_VM_Glass", new Color(0.88f, 1.00f, 0.97f, 0.08f));
            var mWarm = GlowMat("M_VM_GlowWarm", new Color(1.75f, 1.50f, 1.15f));
            var mDrop = GlowMat("M_VM_GlowDrop", new Color(0.95f, 1.45f, 1.80f));
            var bottleMats = new Material[BottleNames.Length];
            for (int i = 0; i < BottleNames.Length; i++)
                bottleMats[i] = Satin("M_VM_Bottle" + BottleNames[i], BottleColors[i], 0.65f, 0f, 0.6f, 0.9f, 0.15f);

            var old = GameObject.Find(SceneRootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(SceneRootName);

            foreach (var th in Themes)
            {
                var mAccent = Satin("M_VM_Accent" + th.label, th.accent, 0.6f, 0.15f, 0.6f, 0.8f, 0.35f);
                var mGlowAccent = GlowMat("M_VM_GlowAccent" + th.label, th.glow);

                var body = new MeshBuilder(6);    // 0 body, 1 inner, 2 cream, 3 accent, 4 metal, 5 snow
                var det = new MeshBuilder(10);    // 0 cream, 1 pink, 2 ink, 3 metal, 4 heart/pink sticker, 5 moon, 6 star, 7 drop, 8 bow, 9 lavender sticker
                var bot = new MeshBuilder(BottleNames.Length + 2); // colours..., cap, ink
                var inn = new MeshBuilder(4);     // 0 inner mint, 1 cream shelves, 2 mint ledges, 3 silver tray floor
                var gls = new MeshBuilder(1);     // front glass and tray flap
                var glw = new MeshBuilder(3);     // 0 warm, 1 accent, 2 drop
                var bottleBoxes = new List<Bounds>();
                var solidBoxes = new List<KeyValuePair<string, Bounds>>();
                BuildMachine(th, body, inn, det, bot, gls, glw, bottleBoxes, solidBoxes);

                string prefix = "VM_" + th.label;
                var meshes = new[]
                {
                    SaveMesh(body, prefix + "_Body"), SaveMesh(det, prefix + "_Details"), SaveMesh(bot, prefix + "_Bottles"),
                    SaveMesh(gls, prefix + "_Glass"), SaveMesh(glw, prefix + "_Glow"), SaveMesh(inn, prefix + "_Interior")
                };
                var go = new GameObject("WaterVendingMachine_" + th.label);
                // the cabinet interior, labels and bottles do not receive shadows: it reads as a lit display case
                var rBody = AddPart(go, "Body", meshes[0], new[] { mBody, mInner, mCream, mAccent, mMetal, mSnow }, true, true);
                var rInn = AddPart(go, "Interior", meshes[5], new[] { mInner, mCream, mBody, mMetal }, false, false);
                var rDet = AddPart(go, "Details", meshes[1], new[] { mCream, mPink, mInk, mMetal, bottleMats[0], bottleMats[1], mGold, bottleMats[6], mBlue, mStarLav }, false, false);
                var bm = new List<Material>(bottleMats) { mCream, mInk };
                var rBot = AddPart(go, "Bottles", meshes[2], bm.ToArray(), false, false);
                var rGls = AddPart(go, "Glass", meshes[3], new[] { mGlass }, false, false);
                var rGlw = AddPart(go, "Glow", meshes[4], new[] { mWarm, mGlowAccent, mDrop }, false, false);
                // far away the 31 bottles and the small details are dropped (about 25 m with a 60 degree camera)
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[]
                {
                    new LOD(0.08f, new Renderer[] { rBody, rInn, rDet, rBot, rGls, rGlw }),
                    new LOD(0.012f, new Renderer[] { rBody, rInn, rGls, rGlw }),
                });
                lod.RecalculateBounds();
                string prefabPath = PrefabDir + "/WaterVendingMachine_" + th.label + ".prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                UnityEngine.Object.DestroyImmediate(go);

                int tris = body.TriCount + inn.TriCount + det.TriCount + bot.TriCount + gls.TriCount + glw.TriCount;
                Log($"vending prefab {prefabPath}: {tris} tris (body {body.TriCount}, interior {inn.TriCount}, details {det.TriCount}, bottles {bot.TriCount} = {bottleBoxes.Count} elephant bottles, glass {gls.TriCount}, glow {glw.TriCount})");
                CheckInternal(th.label, bottleBoxes, solidBoxes);

                Place(t, th, prefab, root.transform);
            }
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Log("scene saved: " + root.scene.path);
        }

        static Mesh SaveMesh(MeshBuilder mb, string name)
        {
            string p = VmMeshDir + "/" + name + ".asset";
            var m = mb.ToMesh(name);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (existing != null)
            {
                EditorUtility.CopySerialized(m, existing);
                existing.name = name;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(m);
                return existing;
            }
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static MeshRenderer AddPart(GameObject root, string name, Mesh mesh, Material[] mats, bool shadows, bool receive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = receive;
            return r;
        }

        // ---------------- geometry ----------------
        static void BoxU(MeshBuilder mb, int s, float u0, float u1, float y0, float y1, float z0, float z1, List<KeyValuePair<string, Bounds>> solids = null, string tag = null)
        {
            var c = P((u0 + u1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            var size = new Vector3(Mathf.Abs(u1 - u0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0));
            mb.Box(s, c, size);
            if (solids != null) solids.Add(new KeyValuePair<string, Bounds>(tag, new Bounds(c, size)));
        }

        static void BuildMachine(Theme th, MeshBuilder body, MeshBuilder inn, MeshBuilder det, MeshBuilder bot, MeshBuilder gls, MeshBuilder glw,
            List<Bounds> bottleBoxes, List<KeyValuePair<string, Bounds>> solids)
        {
            float wall = 0.06f;
            // feet
            foreach (float fx in new[] { -0.52f, 0.52f })
                foreach (float fz in new[] { -0.28f, 0.28f })
                {
                    body.Push(new Vector3(fx, 0f, fz), Quaternion.identity, Vector3.one);
                    body.LatheHard(4, new[] { new Vector2(0.05f, 0f), new Vector2(0.05f, 0.035f), new Vector2(0.038f, FootH + 0.01f) }, 14, true, false);
                    body.Pop();
                }
            // shell
            BoxU(body, 0, -HW, -HW + wall, FootH, BodyTop - 0.06f, -HD, HD);     // viewer-left side wall
            BoxU(body, 0, HW - wall, HW, FootH, BodyTop - 0.06f, -HD, HD);       // viewer-right side wall
            BoxU(body, 0, -HW + wall, HW - wall, FootH, BodyTop - 0.06f, -HD, -HD + wall); // back
            BoxU(body, 0, -HW, HW, BodyTop - 0.06f, BodyTop, -HD, HD);           // top slab
            BoxU(body, 0, -HW, HW, FootH, BaseTop, -HD, HD);                      // base slab
            // rounded vertical edges
            foreach (float u in new[] { -HW, HW })
                foreach (float z in new[] { -HD, HD })
                {
                    body.Tube(0, new[] { P(u, FootH, z), P(u, BodyTop, z) }, 0.035f, 10);
                    body.Sphere(0, P(u, BodyTop, z), Vector3.one * 0.035f, 1);
                }
            // front bands around the window / dispenser / coin column
            float iu = -HW + wall;
            BoxU(body, 0, iu, HW - wall, WinY1, BodyTop - 0.06f, BandZ0, FrontZ);           // over the window
            BoxU(body, 0, iu, WinU0, BaseTop, WinY1, BandZ0, FrontZ);                       // left stile
            BoxU(body, 0, WinU1, HW - wall, BaseTop, WinY1, BandZ0, FrontZ);                // coin column
            BoxU(body, 0, WinU0, WinU1, DispY1, WinY0 - ShelfT * 0.5f, BandZ0, FrontZ);     // between window and tray
            BoxU(body, 0, WinU0, WinU1, BaseTop, DispY0, BandZ0, FrontZ);                   // under the tray
            BoxU(body, 0, WinU0, DispU0, DispY0, DispY1, BandZ0, FrontZ);
            BoxU(body, 0, DispU1, WinU1, DispY0, DispY1, BandZ0, FrontZ);

            // window cavity liner
            BoxU(inn, 0, WinU0, WinU1, WinY0 - 0.01f, WinY1, LinerZ - 0.03f, LinerZ, solids, "back liner");
            BoxU(inn, 0, WinU0, WinU1, WinY1, WinY1 + 0.03f, LinerZ, BandZ0, solids, "top liner");
            BoxU(inn, 0, WinU0 - 0.03f, WinU0, WinY0 - 0.01f, WinY1 + 0.03f, LinerZ, BandZ0, solids, "left liner");
            BoxU(inn, 0, WinU1, WinU1 + 0.03f, WinY0 - 0.01f, WinY1 + 0.03f, LinerZ, BandZ0, solids, "right liner");

            string[] iconKinds = { "heart", "moon", "star", "drop", "bow" };
            for (int r = 0; r < Rows; r++)
            {
                float yb = WinY0 + r * RowH;            // shelf centre of this row
                float floorY = yb + ShelfT * 0.5f;      // where the bottles stand
                BoxU(inn, 1, WinU0, WinU1, yb - ShelfT * 0.5f, yb + ShelfT * 0.5f, LinerZ, BandZ0 - 0.01f, solids, "shelf " + r);
                BoxU(inn, 2, WinU0, WinU1, yb, yb + LedgeH, LedgeZ0, LedgeZ1, solids, "ledge " + r);
                int row = Rows - 1 - r;                 // SlotColors is listed top row first
                for (int c = 0; c < Cols; c++)
                {
                    float uc = WinU0 + (c + 0.5f) * ColW;
                    // label card + icon + pink button on the ledge
                    BoxU(det, 0, uc - 0.05f, uc + 0.05f, yb + 0.042f, yb + 0.084f, LedgeZ1, LedgeZ1 + 0.004f);
                    Icon(det, 4 + c, iconKinds[c], P(uc, yb + 0.063f, LedgeZ1 + 0.0055f), 0.016f);
                    det.Push(P(uc, yb + 0.022f, LedgeZ1), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                    det.LatheHard(1, new[] { new Vector2(0.017f, 0f), new Vector2(0.017f, 0.006f), new Vector2(0.012f, 0.0095f) }, 16, false, true);
                    det.Pop();
                    // two elephant bottles per slot (front and back)
                    int col = SlotColors[row, (c + th.colorShift) % Cols];
                    bottleBoxes.Add(ElephantBottle(bot, col, P(uc, floorY, BottleFrontZ), 0f));
                    bottleBoxes.Add(ElephantBottle(bot, col, P(uc, floorY, BottleBackZ), 0f));
                }
                // fairy lights along the top of the row + a thin wire
                var wire = new List<Vector3>();
                for (int k = 0; k <= 9; k++)
                {
                    float u = Mathf.Lerp(WinU0 + 0.03f, WinU1 - 0.03f, k / 9f);
                    float sag = 0.012f * Mathf.Sin(Mathf.PI * ((k % 3) / 3f));
                    var bp = P(u, yb + 0.365f - sag, 0.25f);
                    glw.Sphere(0, bp, Vector3.one * 0.011f, 1);
                    wire.Add(bp + Vector3.up * 0.011f);
                }
                det.Tube(0, wire, 0.0018f, 4);
            }
            // slim cream posts between the columns, just behind the ledges (full glass dividers veiled the back bottles)
            for (int c = 1; c < Cols; c++)
            {
                float u = WinU0 + c * ColW;
                var cc = P(u, (WinY0 + WinY1) * 0.5f, LedgeZ0 - 0.012f);
                var sz = new Vector3(0.008f, WinY1 - WinY0, 0.02f);
                inn.Box(1, cc, sz);
                solids.Add(new KeyValuePair<string, Bounds>("post " + c, new Bounds(cc, sz)));
            }
            // glass front
            gls.QuadFacing(0, P(WinU0, WinY0 - 0.01f, GlassZ), P(WinU1, WinY0 - 0.01f, GlassZ), P(WinU1, WinY1, GlassZ), P(WinU0, WinY1, GlassZ), Vector3.forward);
            solids.Add(new KeyValuePair<string, Bounds>("glass", new Bounds(P((WinU0 + WinU1) * 0.5f, (WinY0 + WinY1) * 0.5f, GlassZ), new Vector3(WinU1 - WinU0, WinY1 - WinY0, 0.002f))));

            // dispenser tray: liner, silver frame, glass flap, one bottle waiting inside, two little lights
            BoxU(inn, 0, DispU0, DispU1, DispY0, DispY1, DispBackZ - 0.02f, DispBackZ, solids, "tray back");
            BoxU(inn, 3, DispU0, DispU1, DispY0 - 0.02f, DispY0, DispBackZ, BandZ0, solids, "tray floor");
            BoxU(inn, 0, DispU0, DispU1, DispY1, DispY1 + 0.02f, DispBackZ, BandZ0, solids, "tray roof");
            BoxU(inn, 0, DispU0 - 0.02f, DispU0, DispY0, DispY1, DispBackZ, BandZ0, solids, "tray left");
            BoxU(inn, 0, DispU1, DispU1 + 0.02f, DispY0, DispY1, DispBackZ, BandZ0, solids, "tray right");
            BoxU(det, 3, DispU0 - 0.03f, DispU1 + 0.03f, DispY1, DispY1 + 0.025f, FrontZ, FrontZ + 0.015f);
            BoxU(det, 3, DispU0 - 0.03f, DispU1 + 0.03f, DispY0 - 0.025f, DispY0, FrontZ, FrontZ + 0.015f);
            BoxU(det, 3, DispU0 - 0.03f, DispU0, DispY0, DispY1, FrontZ, FrontZ + 0.015f);
            BoxU(det, 3, DispU1, DispU1 + 0.03f, DispY0, DispY1, FrontZ, FrontZ + 0.015f);
            gls.QuadFacing(0, P(DispU0, DispY0, GlassZ), P(DispU1, DispY0, GlassZ), P(DispU1, DispY1, GlassZ), P(DispU0, DispY1, GlassZ), Vector3.forward);
            solids.Add(new KeyValuePair<string, Bounds>("tray glass", new Bounds(P((DispU0 + DispU1) * 0.5f, (DispY0 + DispY1) * 0.5f, GlassZ), new Vector3(DispU1 - DispU0, DispY1 - DispY0, 0.002f))));
            bottleBoxes.Add(ElephantBottle(bot, 0, P(-0.13f, DispY0, 0.185f), 20f));
            glw.Sphere(0, P(DispU0 + 0.06f, DispY1 - 0.03f, 0.25f), Vector3.one * 0.013f, 1);
            glw.Sphere(0, P(DispU1 - 0.06f, DispY1 - 0.03f, 0.25f), Vector3.one * 0.013f, 1);

            // coin column: silver plate, coin slot, knob, return slot, little glowing price display
            float cu = (WinU1 + HW - wall) * 0.5f;
            BoxU(det, 3, cu - 0.085f, cu + 0.085f, 0.98f, 1.50f, FrontZ, FrontZ + 0.015f);
            BoxU(det, 2, cu - 0.006f, cu + 0.006f, 1.37f, 1.44f, FrontZ + 0.015f, FrontZ + 0.019f);
            det.Push(P(cu, 1.25f, FrontZ + 0.015f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            det.LatheHard(3, new[] { new Vector2(0.04f, 0f), new Vector2(0.04f, 0.012f), new Vector2(0.032f, 0.03f), new Vector2(0.026f, 0.034f) }, 20, false, true);
            det.Pop();
            BoxU(det, 2, cu - 0.04f, cu + 0.04f, 1.03f, 1.11f, FrontZ + 0.015f, FrontZ + 0.019f);
            BoxU(glw, 1, cu - 0.065f, cu + 0.065f, 1.56f, 1.60f, FrontZ, FrontZ + 0.008f);

            // crown sign in the boss's fire colour, rounded top edge, frosting beads, glowing water drop, snow cap
            float signY0 = BodyTop, signY1 = BodyTop + 0.22f;
            BoxU(body, 3, -HW + 0.045f, HW - 0.045f, signY0, signY1, 0.24f, FrontZ);
            body.Tube(3, new[] { P(-HW + 0.045f, signY1, 0.30f), P(HW - 0.045f, signY1, 0.30f) }, 0.06f, 14);
            body.Sphere(3, P(-HW + 0.045f, signY1, 0.30f), Vector3.one * 0.06f, 2);
            body.Sphere(3, P(HW - 0.045f, signY1, 0.30f), Vector3.one * 0.06f, 2);
            for (int k = 0; k <= 16; k++)
            {
                float u = Mathf.Lerp(-HW + 0.07f, HW - 0.07f, k / 16f);
                body.Sphere(2, P(u, signY0, FrontZ - 0.005f), Vector3.one * 0.028f, 1);
            }
            Icon(glw, 2, "drop", P(0f, (signY0 + signY1) * 0.5f + 0.01f, FrontZ + 0.0015f), 0.075f);
            foreach (float su in new[] { -0.33f, 0.33f })
                glw.Star(1, P(su, (signY0 + signY1) * 0.5f, FrontZ + 0.007f), Vector3.right, Vector3.up, Vector3.forward, 4, 0.055f, 0.02f, 0.006f);
            body.Sphere(5, P(0f, signY1 + 0.05f, 0.29f), new Vector3(HW - 0.04f, 0.03f, 0.075f), 2);
            body.Sphere(5, new Vector3(0f, BodyTop, -0.06f), new Vector3(HW + 0.01f, 0.07f, 0.31f), 2);

            // star and moon stickers on both sides
            Vector2[] stickers = { new Vector2(0.15f, 1.75f), new Vector2(-0.12f, 1.45f), new Vector2(0.10f, 1.05f), new Vector2(-0.14f, 0.70f), new Vector2(0.12f, 0.40f) };
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < stickers.Length; k++)
                {
                    var c = new Vector3(sx * (HW + 0.009f), stickers[k].y, stickers[k].x);
                    int mat = k % 2 == 0 ? 4 : 9;
                    if (k == 2) Icon(det, mat, "moon", c, 0.05f, new Vector3(sx, 0, 0));
                    else det.Star(mat, c, Vector3.forward, Vector3.up, Vector3.right, k % 2 == 0 ? 5 : 4, 0.05f, 0.022f, 0.006f);
                }
        }

        // Elephant-shaped water bottle (sitting elephant: chubby body = bottle, round head, big ears, curled trunk,
        // screw cap on the head). Origin = bottom centre, faces +Z. Returns its local bounds (inside the machine).
        static Bounds ElephantBottle(MeshBuilder mb, int colour, Vector3 pos, float yaw)
        {
            int cap = BottleNames.Length, ink = BottleNames.Length + 1;
            int start = mb.verts.Count;
            mb.Push(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * BottleScale);
            mb.Lathe(colour, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.036f, 0f), new Vector2(0.048f, 0.012f), new Vector2(0.054f, 0.045f),
                new Vector2(0.053f, 0.080f), new Vector2(0.046f, 0.110f), new Vector2(0.034f, 0.128f), new Vector2(0f, 0.133f)
            }, 16);
            mb.Sphere(colour, new Vector3(0f, 0.158f, 0.010f), new Vector3(0.044f, 0.042f, 0.041f), 2);
            foreach (float s in new[] { -1f, 1f })
            {
                mb.Sphere(colour, new Vector3(s * 0.047f, 0.160f, -0.004f), new Vector3(0.012f, 0.038f, 0.033f), 1);
                mb.Sphere(colour, new Vector3(s * 0.027f, 0.014f, 0.030f), new Vector3(0.018f, 0.014f, 0.018f), 1);
                mb.Sphere(colour, new Vector3(s * 0.029f, 0.014f, -0.026f), new Vector3(0.018f, 0.014f, 0.018f), 1);
                mb.Sphere(ink, new Vector3(s * 0.017f, 0.168f, 0.046f), Vector3.one * 0.0055f, 0);
            }
            var trunk = new[]
            {
                new Vector3(0f, 0.150f, 0.044f), new Vector3(0f, 0.132f, 0.058f), new Vector3(0f, 0.112f, 0.064f),
                new Vector3(0f, 0.094f, 0.066f), new Vector3(0f, 0.082f, 0.072f), new Vector3(0f, 0.080f, 0.082f)
            };
            mb.Tube(colour, trunk, 0.0115f, 8);
            mb.Sphere(colour, trunk[trunk.Length - 1], Vector3.one * 0.0125f, 1);
            mb.LatheHard(cap, new[] { new Vector2(0.0185f, 0.190f), new Vector2(0.0185f, 0.207f), new Vector2(0.015f, 0.212f), new Vector2(0f, 0.213f) }, 12);
            mb.Pop();
            var b = new Bounds(mb.verts[start], Vector3.zero);
            for (int i = start; i < mb.verts.Count; i++) b.Encapsulate(mb.verts[i]);
            return b;
        }

        // Flat icon (label pictograms, sign emblem, side moon) facing `normal` (default +Z).
        static void Icon(MeshBuilder mb, int s, string kind, Vector3 c, float size, Vector3 normal = default)
        {
            if (normal == Vector3.zero) normal = Vector3.forward;
            Vector3 right = normal == Vector3.forward ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized;
            Vector3 up = Vector3.up;
            Vector3 Q(float x, float y) => c + right * (x * size) + up * (y * size);
            var pts = new List<Vector3>();
            switch (kind)
            {
                case "heart":
                    for (int i = 0; i < 28; i++)
                    {
                        float a = i * Mathf.PI * 2f / 28f;
                        float x = 16f * Mathf.Pow(Mathf.Sin(a), 3f) / 17f;
                        float y = (13f * Mathf.Cos(a) - 5f * Mathf.Cos(2 * a) - 2f * Mathf.Cos(3 * a) - Mathf.Cos(4 * a)) / 17f;
                        pts.Add(Q(x, y));
                    }
                    mb.Fan(s, Q(0f, 0.15f), pts, normal);
                    break;
                case "drop":
                    for (int i = 0; i < 28; i++)
                    {
                        float a = i * Mathf.PI * 2f / 28f;
                        pts.Add(Q(0.75f * Mathf.Sin(a) * Mathf.Sin(a * 0.5f), -0.15f + Mathf.Cos(a)));
                    }
                    mb.Fan(s, Q(0f, -0.45f), pts, normal);
                    break;
                case "star":
                    mb.Star(s, c, right, up, normal, 5, size * 1.05f, size * 0.45f, size * 0.12f);
                    break;
                case "moon":
                    {
                        // crescent: inside the outer circle and left of the inner circle, as a strip of quads
                        float R = 1f, cx = 0.42f, r = 0.86f;
                        int n = 14;
                        for (int i = 0; i < n; i++)
                        {
                            float y0 = Mathf.Lerp(-0.97f, 0.97f, i / (float)n), y1 = Mathf.Lerp(-0.97f, 0.97f, (i + 1) / (float)n);
                            float L0 = -Mathf.Sqrt(R * R - y0 * y0), L1 = -Mathf.Sqrt(R * R - y1 * y1);
                            float Rr0 = Mathf.Abs(y0) < r ? Mathf.Min(cx - Mathf.Sqrt(r * r - y0 * y0), -L0) : -L0;
                            float Rr1 = Mathf.Abs(y1) < r ? Mathf.Min(cx - Mathf.Sqrt(r * r - y1 * y1), -L1) : -L1;
                            Rr0 = Mathf.Max(Rr0, L0); Rr1 = Mathf.Max(Rr1, L1);
                            mb.QuadFacing(s, Q(L0, y0), Q(Rr0, y0), Q(Rr1, y1), Q(L1, y1), normal);
                        }
                    }
                    break;
                case "bow":
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        mb.Fan(s, Q(sg * 0.5f, 0f), new List<Vector3> { Q(sg * 0.1f, 0.15f), Q(sg * 0.95f, 0.65f), Q(sg * 1.05f, -0.55f), Q(sg * 0.1f, -0.15f) }, normal);
                        mb.Fan(s, Q(sg * 0.25f, -0.6f), new List<Vector3> { Q(sg * 0.05f, -0.1f), Q(sg * 0.35f, -0.25f), Q(sg * 0.55f, -1.0f), Q(sg * 0.3f, -0.95f) }, normal);
                    }
                    var knot = new List<Vector3>();
                    for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; knot.Add(Q(Mathf.Cos(a) * 0.22f, Mathf.Sin(a) * 0.22f) + normal * 0.0008f); }
                    mb.Fan(s, Q(0, 0) + normal * 0.0008f, knot, normal);
                    break;
            }
        }

        // ---------------- checks ----------------
        static void CheckInternal(string label, List<Bounds> bottles, List<KeyValuePair<string, Bounds>> solids)
        {
            const float tol = 0.0015f; // bottles may rest on (touch) their shelf / tray floor
            float minGap = float.MaxValue; string minWhat = "";
            int bad = 0;
            for (int i = 0; i < bottles.Count; i++)
            {
                for (int j = i + 1; j < bottles.Count; j++)
                {
                    float g = BoxGap(bottles[i], bottles[j]);
                    if (g < minGap) { minGap = g; minWhat = "bottle/bottle"; }
                    if (g < -tol) { bad++; Log($"  WARN {label}: bottle {i} overlaps bottle {j} by {-g:F3} m"); }
                }
                foreach (var kv in solids)
                {
                    float g = BoxGap(bottles[i], kv.Value);
                    bool resting = (kv.Key.StartsWith("shelf") || kv.Key == "tray floor") && Mathf.Abs(bottles[i].min.y - kv.Value.max.y) < tol;
                    if (resting) continue;
                    if (g < minGap) { minGap = g; minWhat = "bottle/" + kv.Key; }
                    if (g < -tol) { bad++; Log($"  WARN {label}: bottle {i} overlaps {kv.Key} by {-g:F3} m"); }
                }
            }
            Log($"  vending {label} inside check: {bottles.Count} bottles, min gap {minGap * 100f:F1} cm ({minWhat}), {(bad == 0 ? "no overlaps" : bad + " overlaps")}");
        }

        // separation of two AABBs (negative = overlap depth along the smallest axis)
        static float BoxGap(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x);
            float dy = Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y);
            float dz = Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z);
            float m = Mathf.Max(dx, Mathf.Max(dy, dz));
            if (m >= 0f) return Mathf.Sqrt(Mathf.Max(0, dx) * Mathf.Max(0, dx) + Mathf.Max(0, dy) * Mathf.Max(0, dy) + Mathf.Max(0, dz) * Mathf.Max(0, dz));
            return m;
        }

        // ---------------- placement ----------------
        struct Obb { public Vector3 c, ax, ay, az, h; }

        static Vector3[] Corners(Obb o)
        {
            var r = new Vector3[8]; int k = 0;
            for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2) for (int l = -1; l <= 1; l += 2)
                r[k++] = o.c + o.ax * (i * o.h.x) + o.ay * (j * o.h.y) + o.az * (l * o.h.z);
            return r;
        }

        // SAT separation between two convex point sets over the given axes: > 0 = separated by at least that much
        // (a lower bound of the true distance), <= 0 = overlapping.
        static float Sat(Vector3[] a, Vector3[] b, List<Vector3> axes)
        {
            float best = float.NegativeInfinity;
            foreach (var axr in axes)
            {
                if (axr.sqrMagnitude < 1e-10f) continue;
                var ax = axr.normalized;
                float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                foreach (var p in a) { float d = Vector3.Dot(p, ax); a0 = Mathf.Min(a0, d); a1 = Mathf.Max(a1, d); }
                foreach (var p in b) { float d = Vector3.Dot(p, ax); b0 = Mathf.Min(b0, d); b1 = Mathf.Max(b1, d); }
                best = Mathf.Max(best, Mathf.Max(b0 - a1, a0 - b1));
            }
            return best;
        }

        static float ObbObb(Obb a, Obb b)
        {
            var axes = new List<Vector3> { a.ax, a.ay, a.az, b.ax, b.ay, b.az };
            foreach (var x in new[] { a.ax, a.ay, a.az }) foreach (var y in new[] { b.ax, b.ay, b.az }) axes.Add(Vector3.Cross(x, y));
            return Sat(Corners(a), Corners(b), axes);
        }

        static float ObbTri(Obb a, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            var e = new[] { p1 - p0, p2 - p1, p0 - p2 };
            var axes = new List<Vector3> { a.ax, a.ay, a.az, Vector3.Cross(e[0], e[1]) };
            foreach (var x in new[] { a.ax, a.ay, a.az }) foreach (var y in e) axes.Add(Vector3.Cross(x, y));
            return Sat(Corners(a), new[] { p0, p1, p2 }, axes);
        }

        static Obb AabbAsObb(Bounds b) => new Obb { c = b.center, ax = Vector3.right, ay = Vector3.up, az = Vector3.forward, h = b.extents };

        struct Tri { public Vector3 a, b, c; public Bounds bb; public string who; }

        // Static scene triangles near a point, bucketed on a 1 m XZ grid.
        class TriGrid
        {
            public readonly List<Tri> tris = new List<Tri>();
            readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
            int[] stamp = new int[0];
            int query;
            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

            public void Add(Tri t)
            {
                int id = tris.Count;
                tris.Add(t);
                int x0 = Mathf.FloorToInt(t.bb.min.x), x1 = Mathf.FloorToInt(t.bb.max.x);
                int z0 = Mathf.FloorToInt(t.bb.min.z), z1 = Mathf.FloorToInt(t.bb.max.z);
                if ((x1 - x0 + 1) * (z1 - z0 + 1) > 4000) { x1 = Mathf.Min(x1, x0 + 63); z1 = Mathf.Min(z1, z0 + 63); }
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                    {
                        long k = Key(x, z);
                        if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<int>();
                        l.Add(id);
                    }
            }

            public List<int> Query(Bounds b)
            {
                if (stamp.Length < tris.Count) stamp = new int[tris.Count];
                query++;
                var res = new List<int>();
                int x0 = Mathf.FloorToInt(b.min.x), x1 = Mathf.FloorToInt(b.max.x);
                int z0 = Mathf.FloorToInt(b.min.z), z1 = Mathf.FloorToInt(b.max.z);
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                        if (cells.TryGetValue(Key(x, z), out var l))
                            foreach (int i in l)
                                if (stamp[i] != query) { stamp[i] = query; if (tris[i].bb.Intersects(b)) res.Add(i); }
                return res;
            }
        }

        static TriGrid StaticTris(Vector3 centre, float radius)
        {
            var g = new TriGrid();
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled || mf.sharedMesh == null || IsMoving(mf.transform)) continue;
                if (r.bounds.SqrDistance(centre) > radius * radius) continue;
                var m = mf.sharedMesh;
                var M = mf.transform.localToWorldMatrix;
                if (!m.isReadable && ReadMesh(m, out var rv, out var rt))
                {
                    for (int i = 0; i < rt.Length; i += 3)
                    {
                        var tt = MakeTri(M.MultiplyPoint3x4(rv[rt[i]]), M.MultiplyPoint3x4(rv[rt[i + 1]]), M.MultiplyPoint3x4(rv[rt[i + 2]]), mf.name);
                        if (tt.bb.SqrDistance(centre) <= radius * radius) g.Add(tt);
                    }
                    continue;
                }
                if (!m.isReadable)
                {
                    // unreadable mesh: treat its renderer bounds as a solid box (12 triangles)
                    var cs = Corners(AabbAsObb(r.bounds));
                    int[] q = { 0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3 };
                    for (int i = 0; i < q.Length; i += 3) g.Add(MakeTri(cs[q[i]], cs[q[i + 1]], cs[q[i + 2]], mf.name + "(bounds)"));
                    continue;
                }
                var vs = m.vertices; var tris = m.triangles;
                for (int i = 0; i < tris.Length; i += 3)
                {
                    var t = MakeTri(M.MultiplyPoint3x4(vs[tris[i]]), M.MultiplyPoint3x4(vs[tris[i + 1]]), M.MultiplyPoint3x4(vs[tris[i + 2]]), mf.name);
                    if (t.bb.SqrDistance(centre) <= radius * radius) g.Add(t);
                }
            }
            return g;
        }

        static Tri MakeTri(Vector3 a, Vector3 b, Vector3 c, string who)
        {
            var bb = new Bounds(a, Vector3.zero); bb.Encapsulate(b); bb.Encapsulate(c);
            return new Tri { a = a, b = b, c = c, bb = bb, who = who };
        }

        static float GroundFrom(TriGrid g, float x, float z, float maxY, out string who)
        {
            who = "none"; float best = float.NegativeInfinity;
            var o = new Vector3(x, maxY, z);
            var probe = new Bounds(new Vector3(x, maxY - 50f, z), new Vector3(0.001f, 100f, 0.001f));
            foreach (int i in g.Query(probe))
            {
                var t = g.tris[i];
                if (RayDown(o, t.a, t.b, t.c, out float y) && y <= maxY && y > best) { best = y; who = t.who; }
            }
            return best;
        }

        // Train body and rider envelopes in the track frame (lateral half width, bottom, top above the rail centre).
        const float TrainHalfW = 0.95f, TrainBottom = -0.7f, TrainTop = 2.4f;
        const float RiderHalfW = 2.1f, RiderTop = 3.4f;     // giraffe necks lean out to collect diamonds (~1.5-1.9 m out)

        const float FaceAngle = 28f;       // the machine is turned this far toward the oncoming train
        const float PadGapInner = 0.15f;   // free pad between the platform edge and the machine
        const float PadMargin = 0.25f;     // free pad around the rest of the machine footprint

        // Highest surface under (x,z) below maxY; terrainOnly = only the snow terrain, skip = ignore the snow terrain.
        static float SurfaceY(TriGrid g, float x, float z, float maxY, bool terrainOnly, out string who)
        {
            who = "none"; float best = float.NegativeInfinity;
            var o = new Vector3(x, maxY, z);
            var probe = new Bounds(new Vector3(x, maxY - 50f, z), new Vector3(0.001f, 100f, 0.001f));
            foreach (int i in g.Query(probe))
            {
                var t = g.tris[i];
                if (terrainOnly && !t.who.Contains("Terrain")) continue;
                if (RayDown(o, t.a, t.b, t.c, out float y) && y <= maxY && y > best) { best = y; who = t.who; }
            }
            return best;
        }

        // Machine on a small pad attached to the outer edge of the stop platform, turned toward the oncoming train,
        // so the riders see the glass front while they pull in. Every candidate is checked against the train body,
        // the rider / giraffe reach, diamonds, the boss and all static scene triangles before it can win.
        static void Place(CoasterTrack t, Theme th, GameObject prefab, Transform parent)
        {
            var sec = default(CoasterTrack.Section);
            bool found = false;
            foreach (var s in t.sections) if (s.kind == "stop" && s.boss == th.boss) { sec = s; found = true; }
            if (!found) { Log($"FAIL vending {th.label}: no stop section for boss '{th.boss}'"); return; }

            var lb = PrefabBounds(prefab);        // all child transforms applied (FBX parts carry their own)

            var mid = At(t, (sec.start + sec.end) * 0.5f);
            Vector3 stage = sec.stagePosition;
            float stageSide = stage == Vector3.zero ? 1f : Mathf.Sign(Vector3.Dot(stage - mid.p, mid.right));
            var grid = StaticTris(mid.p, 40f);
            var diamonds = new List<Bounds>();
            foreach (var d in UnityEngine.Object.FindObjectsByType<CollectibleDiamond>(FindObjectsInactive.Include))
            {
                var b = new Bounds(d.transform.position, Vector3.one * 0.5f);
                foreach (var r in d.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
                if (Vector3.Distance(b.center, mid.p) < 45f) diamonds.Add(b);
            }
            var bosses = new List<Bounds>();
            foreach (var a in UnityEngine.Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include))
                foreach (var r in a.GetComponentsInChildren<Renderer>(true))
                    if (r.bounds.SqrDistance(mid.p) < 40f * 40f) bosses.Add(r.bounds);
            var trainBoxes = new List<Obb>(); var riderBoxes = new List<Obb>();
            for (float s = Mathf.Max(0f, sec.start - 30f); s <= Mathf.Min(t.length, sec.end + 30f); s += 0.5f)
            {
                var f = At(t, s);
                trainBoxes.Add(new Obb { c = f.p + f.up * ((TrainTop + TrainBottom) * 0.5f), ax = f.right, ay = f.up, az = f.fwd, h = new Vector3(TrainHalfW, (TrainTop - TrainBottom) * 0.5f, 0.3f) });
                riderBoxes.Add(new Obb { c = f.p + f.up * ((RiderTop + TrainBottom) * 0.5f), ax = f.right, ay = f.up, az = f.fwd, h = new Vector3(RiderHalfW, (RiderTop - TrainBottom) * 0.5f, 0.3f) });
            }

            float bestScore = float.MaxValue;
            Vector3 bestPos = Vector3.zero, bestPadOrigin = Vector3.zero, bestA = Vector3.forward;
            Quaternion bestRot = Quaternion.identity;
            float bestSide = 1f, bestW = 0f, bestA0 = 0f, bestA1 = 0f, bestSkirt = 0f;
            string bestInfo = "";
            int tried = 0, onDeck = 0, padOk = 0;
            var why = new Dictionary<string, int>();
            foreach (var k in new[] { "deck has no edge", "terrain above pad", "pad hits scene", "pad near diamond/boss", "train body", "rider reach", "diamond", "boss", "machine hits scene" }) why[k] = 0;
            float worstPad = float.MaxValue; string worstPadWho = "";
            float target = sec.end - 6f;        // beside the front coaches when the train has stopped
            float ang = FaceAngle * Mathf.Deg2Rad;
            foreach (float side in new[] { -stageSide, stageSide })
                for (float s = sec.start - 3f; s <= sec.end + 3f; s += 0.25f)
                {
                    tried++;
                    var f = At(t, s);
                    Vector3 A = new Vector3(f.fwd.x, 0f, f.fwd.z).normalized;
                    Vector3 R = Vector3.Cross(Vector3.up, A).normalized * side;   // away from the track on this side
                    Vector3 p0 = new Vector3(f.p.x, 0f, f.p.z);
                    // platform deck: top height and outer edge on this side
                    var probe = p0 + R * 2.7f;
                    float deckTop = SurfaceY(grid, probe.x, probe.z, f.p.y + 0.3f, false, out string deckWho);
                    if (float.IsInfinity(deckTop) || !deckWho.StartsWith("Coaster_") || deckWho.StartsWith("Coaster_Track")) continue;
                    bool IsDeck(float l)
                    {
                        var q = p0 + R * l;
                        float y = SurfaceY(grid, q.x, q.z, deckTop + 0.05f, false, out string w);
                        return Mathf.Abs(y - deckTop) <= 0.01f && w.StartsWith("Coaster_") && !w.StartsWith("Coaster_Track");
                    }
                    float lo = 2.7f, hi = 2.7f;
                    while (hi < 4.5f && IsDeck(hi)) { lo = hi; hi += 0.05f; }
                    if (hi >= 4.5f) { why["deck has no edge"]++; continue; }
                    for (int it = 0; it < 12; it++) { float m = (lo + hi) * 0.5f; if (IsDeck(m)) lo = m; else hi = m; }
                    float edge = hi;                                       // outer face of the platform, within 0.1 mm
                    onDeck++;
                    // turned machine footprint relative to its origin
                    Vector3 F = (-R * Mathf.Cos(ang) - A * Mathf.Sin(ang)).normalized;
                    var rot = Quaternion.LookRotation(F, Vector3.up);
                    float lmin = float.MaxValue, lmax = float.MinValue, amin = float.MaxValue, amax = float.MinValue;
                    foreach (float cx in new[] { lb.min.x, lb.max.x })
                        foreach (float cz in new[] { lb.min.z, lb.max.z })
                        {
                            var off = rot * new Vector3(cx, 0f, cz);
                            float dl = Vector3.Dot(off, R), da = Vector3.Dot(off, A);
                            lmin = Mathf.Min(lmin, dl); lmax = Mathf.Max(lmax, dl); amin = Mathf.Min(amin, da); amax = Mathf.Max(amax, da);
                        }
                    float cl = edge + PadGapInner - lmin;                 // machine origin, lateral
                    float padOuter = cl + lmax + PadMargin;
                    float a0 = amin - PadMargin, a1 = amax + PadMargin;  // pad along range relative to s
                    // terrain under the pad must stay below the pad top
                    float tMin = float.MaxValue, tMax = float.MinValue;
                    for (int i = 0; i <= 4; i++)
                        for (int j = 0; j <= 4; j++)
                        {
                            var q = p0 + R * Mathf.Lerp(edge, padOuter, i / 4f) + A * Mathf.Lerp(a0, a1, j / 4f);
                            float ty = SurfaceY(grid, q.x, q.z, deckTop + 20f, true, out _);
                            if (float.IsInfinity(ty)) ty = deckTop - 2f;
                            tMin = Mathf.Min(tMin, ty); tMax = Mathf.Max(tMax, ty);
                        }
                    if (tMax > deckTop - 0.05f) { why["terrain above pad"]++; continue; }
                    float skirt = tMin - 0.3f;
                    // pad volume above the terrain against everything else (deck side face is 2 cm away)
                    float padTop = deckTop + 0.03f, padLow = tMax + 0.02f;
                    var padBox = new Obb
                    {
                        c = p0 + R * ((edge + 0.02f + padOuter) * 0.5f) + A * ((a0 + a1) * 0.5f) + Vector3.up * ((padTop + padLow) * 0.5f),
                        ax = R, ay = Vector3.up, az = A,
                        h = new Vector3((padOuter - edge - 0.02f) * 0.5f, (padTop - padLow) * 0.5f, (a1 - a0) * 0.5f)
                    };
                    float padStatic = StaticClearance(padBox, grid, float.NegativeInfinity, true, out string padNear);
                    if (padStatic < 0.01f) { why["pad hits scene"]++; if (padStatic < worstPad) { worstPad = padStatic; worstPadWho = padNear; } continue; }
                    float padDia = float.MaxValue, padBoss = float.MaxValue;
                    foreach (var d in diamonds) padDia = Mathf.Min(padDia, ObbObb(padBox, AabbAsObb(d)));
                    foreach (var b in bosses) padBoss = Mathf.Min(padBoss, ObbObb(padBox, AabbAsObb(b)));
                    if (padDia < 0.3f || padBoss < 1.0f) { why["pad near diamond/boss"]++; continue; }
                    padOk++;
                    // the machine on the pad
                    var pos = p0 + R * cl + Vector3.up * deckTop;
                    var o = new Obb { c = pos + rot * lb.center, ax = rot * Vector3.right, ay = Vector3.up, az = rot * Vector3.forward, h = lb.extents };
                    float train = float.MaxValue, rider = float.MaxValue;
                    foreach (var e in trainBoxes) if ((e.c - o.c).sqrMagnitude < 144f) train = Mathf.Min(train, ObbObb(o, e));
                    if (train < 0.5f) { why["train body"]++; continue; }
                    foreach (var e in riderBoxes) if ((e.c - o.c).sqrMagnitude < 144f) rider = Mathf.Min(rider, ObbObb(o, e));
                    if (rider < 0.3f) { why["rider reach"]++; continue; }
                    float dia = float.MaxValue, boss = float.MaxValue;
                    foreach (var d in diamonds) dia = Mathf.Min(dia, ObbObb(o, AabbAsObb(d)));
                    if (dia < 0.5f) { why["diamond"]++; continue; }
                    foreach (var b in bosses) boss = Mathf.Min(boss, ObbObb(o, AabbAsObb(b)));
                    if (boss < 1.5f) { why["boss"]++; continue; }
                    float stat = StaticClearance(o, grid, deckTop, false, out string near);
                    if (stat < 0.25f) { why["machine hits scene"]++; continue; }
                    // prefer the opposite side and some breathing room from lamp posts and the boss walkway
                    float score = Mathf.Abs(s - target) + (side == stageSide ? 6f : 0f) + Mathf.Max(0f, 0.7f - stat) * 12f;
                    if (score >= bestScore) continue;
                    bestScore = score; bestPos = pos; bestRot = rot; bestSide = side;
                    bestPadOrigin = p0 + R * edge + A * 0f + Vector3.up * deckTop; bestA = A;
                    bestW = padOuter - edge; bestA0 = a0; bestA1 = a1; bestSkirt = skirt - deckTop;
                    string F2(float v) => v == float.MaxValue ? "none near" : v.ToString("F2") + " m";
                    bestInfo = $"s={s:F2} ({s - sec.end:+0.0;-0.0} m from the stop point), {(side == stageSide ? "boss side" : "opposite the boss")}, " +
                               $"turned {FaceAngle:F0} deg toward the oncoming train, platform edge {edge:F2} m, machine {cl:F2} m from the rail centre, " +
                               $"pad {bestW:F2} x {a1 - a0:F2} m at y={deckTop:F2} (terrain {tMin:F2}..{tMax:F2}); clearance: machine-static {F2(stat)} (nearest {near}), " +
                               $"pad-static {F2(padStatic)} (nearest {padNear}), train body {F2(train)}, rider/giraffe reach {F2(rider)}, diamonds {F2(Mathf.Min(dia, padDia))}, boss {F2(Mathf.Min(boss, padBoss))}";
                }
            var whyText = new List<string>();
            foreach (var kv in why) if (kv.Value > 0) whyText.Add(kv.Key + " " + kv.Value);
            if (bestScore == float.MaxValue)
            {
                Log($"FAIL vending {th.label}: no free spot beside the {th.boss} stop (tried {tried}, on deck {onDeck}, pad ok {padOk}; rejected: {string.Join(", ", whyText)}" +
                    (worstPad < float.MaxValue ? $"; worst pad overlap {worstPad:F3} m with {worstPadWho}" : "") + ")");
                return;
            }

            // pad: lavender stone like the platform, gold edge on the three free sides, skirt down into the snow
            var padMats = new[]
            {
                AssetDatabase.LoadAssetAtPath<Material>("Assets/WinterFairyTale/Generated/Materials/M_StoneLavender.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/WinterFairyTale/Generated/Materials/M_Gold.mat")
            };
            if (padMats[0] == null) padMats[0] = Satin("M_VM_PadLavender", new Color(0.84f, 0.78f, 0.96f), 0.3f);
            if (padMats[1] == null) padMats[1] = Satin("M_VM_PadGold", new Color(1.0f, 0.84f, 0.55f), 0.7f, 0.5f);
            var pmb = new MeshBuilder(2);
            float sd = bestSide, pw = bestW, L = bestA1 - bestA0, zc = (bestA0 + bestA1) * 0.5f;
            pmb.Box(0, new Vector3(sd * pw * 0.5f, bestSkirt * 0.5f, zc), new Vector3(pw, -bestSkirt, L));
            pmb.Box(1, new Vector3(sd * (pw - 0.06f), 0.015f, zc), new Vector3(0.12f, 0.03f, L));
            foreach (float e in new[] { bestA0 + 0.06f, bestA1 - 0.06f })
                pmb.Box(1, new Vector3(sd * (pw - 0.12f) * 0.5f, 0.015f, e), new Vector3(pw - 0.12f, 0.03f, 0.12f));
            var padMesh = SaveMesh(pmb, "VM_Pad_" + th.label);
            var pad = new GameObject("RRM_VendingPad_" + th.label);
            pad.transform.SetParent(parent, false);
            pad.transform.SetPositionAndRotation(bestPadOrigin, Quaternion.LookRotation(bestA, Vector3.up));
            pad.AddComponent<MeshFilter>().sharedMesh = padMesh;
            var pr = pad.AddComponent<MeshRenderer>();
            pr.sharedMaterials = padMats;
            pr.shadowCastingMode = ShadowCastingMode.On;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = "RRM_VendingMachine_" + th.label;
            inst.transform.SetPositionAndRotation(bestPos, bestRot);
            Log($"vending {th.label} placed at {V(bestPos)} yaw={bestRot.eulerAngles.y:F0}: {bestInfo} (candidates {tried}, on deck {onDeck}, pad ok {padOk}; rejected: {string.Join(", ", whyText)})");
        }

        // Smallest SAT separation between a box and static triangles. floorY: ignore triangles that lie entirely at or
        // below it (the surface the box stands on); skipTerrain: ignore the snow terrain (a pad skirt reaches into it).
        static float StaticClearance(Obb o, TriGrid g, float floorY, bool skipTerrain, out string nearest)
        {
            nearest = "-";
            float best = float.MaxValue;
            var big = new Bounds(o.c, Vector3.zero);
            foreach (var p in Corners(o)) big.Encapsulate(p);
            big.Expand(1.2f);
            foreach (int i in g.Query(big))
            {
                var t = g.tris[i];
                if (t.bb.max.y <= floorY + 0.005f) continue;
                if (skipTerrain && t.who.Contains("Terrain")) continue;
                float d = ObbTri(o, t.a, t.b, t.c);
                if (d < best) { best = d; nearest = t.who; }
            }
            return best;
        }

        // ---------------- preview renders ----------------
        static void Shots()
        {
            Directory.CreateDirectory(PreviewDir);
            var root = GameObject.Find(SceneRootName);
            if (root == null) { Log("shots: no " + SceneRootName + " in the scene"); return; }
            var t = Track();
            int n = 0;
            foreach (Transform m in root.transform)
            {
                if (!m.name.StartsWith("RRM_VendingMachine")) continue;
                Vector3 c = m.position + Vector3.up * 1.2f;
                Vector3 fwd = m.forward, right = m.right;
                string nm = m.name.Replace("RRM_", "");
                Render(nm + "_Front", c + fwd * 3.9f + right * 1.1f + Vector3.up * 0.45f, c + Vector3.up * 0.05f, 42f); n++;
                Render(nm + "_Close", c + fwd * 1.35f - right * 0.35f + Vector3.up * 0.1f, c + Vector3.up * 0.15f, 50f); n++;
                if (t != null)
                {
                    // rider view: from behind the riders, a few metres back along the track, looking at the machine
                    float s = t.NearestS(m.position);
                    var f = At(t, Mathf.Max(0f, s - 14f));
                    Render(nm + "_RiderView", f.p + f.up * 2.4f, m.position + Vector3.up * 1.2f, 55f); n++;
                }
            }
            Log($"shots: {n} images -> {PreviewDir}");
        }

        static void Render(string name, Vector3 from, Vector3 at, float fov)
        {
            const int W = 1600, H = 900;
            var go = new GameObject("RRM_PreviewCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                var main = Camera.main;
                if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; cam.cullingMask = main.cullingMask; }
                cam.nearClipPlane = 0.03f; cam.farClipPlane = 1500f; cam.fieldOfView = fov; cam.allowHDR = true;
                if (!go.TryGetComponent<UniversalAdditionalCameraData>(out var data)) data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                go.transform.position = from;
                go.transform.LookAt(at);
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                var ldr = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                cam.targetTexture = rt;
                cam.Render(); cam.Render(); // the first render after a rebuild can use stale lighting data
                Graphics.Blit(rt, ldr);
                var prev = RenderTexture.active;
                RenderTexture.active = ldr;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                File.WriteAllBytes(System.IO.Path.Combine(PreviewDir, "RRM_" + name + ".png"), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release(); ldr.Release();
                UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(ldr);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
