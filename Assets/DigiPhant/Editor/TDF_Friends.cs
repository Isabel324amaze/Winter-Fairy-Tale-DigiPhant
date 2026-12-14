using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WinterFairyTale;
using Object = UnityEngine.Object;

// TDF: the three new friend models (see FriendRemodel.cs).
//  Tools > TDF > Set Up Friends   import settings (legacy clips Sit / Idle / Walk, all looping), materials and the
//                                 prefabs in Resources/Friends (batchmode: -executeMethod TDF_Friends.SetupFriends)
//  Tools > TDF > Check Friends    renders the old and new friendly forms and walkers at true size to TDF_Renders/
//                                 and logs their sizes (batchmode: -executeMethod TDF_Friends.CheckFriends)
// Materials: coal and candle use the team builder's colours (WFT_Builder_Boss_Coal / _Candle.cs on the team repo's
// main); the ghost friend has no Unity materials there, so its colours come from its turnaround sheet
// (BlenderModels/GhostFriend/turnaround/sheet_v2.png) and the FBX's own material colours.
public static class TDF_Friends
{
    const string Folder = "Assets/DigiPhant/Resources/Friends";
    const string Scene = "Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity";
    static string Out => Path.Combine(Path.GetDirectoryName(Application.dataPath), "TDF_Renders");
    static readonly List<string> log = new();

    static readonly (string id, string name)[] Models = { ("coal", "XiaoMeiQiu"), ("candle", "CandleFriend"), ("ghost", "GhostFriend") };

    [MenuItem("Tools/TDF/Set Up Friends")]
    public static void SetupFriends()
    {
        log.Clear();
        foreach (var (id, name) in Models)
        {
            try { Setup(id, name); }
            catch (Exception e) { log.Add("FAIL " + name + ": " + e); }
        }
        AssetDatabase.SaveAssets();
        Write("friends_setup_log.txt");
    }

    static void Setup(string id, string name)
    {
        string dir = Folder + "/" + name, fbx = dir + "/" + name + ".fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        if (mi == null) throw new Exception("missing " + fbx);
        // the same import as the CompanionWalks models (legacy, file units, axes as exported: the model faces -Z)
        mi.animationType = ModelImporterAnimationType.Legacy;
        mi.importAnimation = true;
        mi.importBlendShapes = false; mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
        mi.useFileScale = true; mi.globalScale = 1f;
        mi.importNormals = ModelImporterNormals.Import;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // keeps the slot names mapped below
        mi.isReadable = true;                                                     // the flame mesh is copied
        mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            int bar = c.takeName.LastIndexOf('|');
            c.name = bar >= 0 ? c.takeName.Substring(bar + 1) : c.takeName;
            c.loopTime = true; c.loopPose = false; c.wrapMode = WrapMode.Loop;
        }
        mi.clipAnimations = clips;
        mi.SaveAndReimport();

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Directory.CreateDirectory(dir + "/Materials");
        var map = id == "coal" ? CoalMaterials(dir) : id == "candle" ? CandleMaterials(dir) : GhostMaterials(dir);
        var unmapped = new HashSet<string>();
        foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string key = mats[i] ? mats[i].name.Replace(" (Instance)", "").Trim() : "";
                if (map.TryGetValue(key, out var m)) mats[i] = m;
                else { unmapped.Add(key); if (map.TryGetValue("", out var fallback)) mats[i] = fallback; }
            }
            r.sharedMaterials = mats;
            r.updateWhenOffscreen = true;
            bool flame = r.name.Contains("Flame");
            r.shadowCastingMode = flame || mats.Any(x => x && x.name.Contains("Glass")) ? ShadowCastingMode.Off : ShadowCastingMode.On;
            if (flame) Flame(r, dir + "/" + name + "_Flame.asset", id == "candle");
        }
        var all = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        var anim = inst.GetComponent<Animation>() ?? inst.AddComponent<Animation>();
        foreach (var c in all)
        {
            c.wrapMode = WrapMode.Loop;
            if (!anim.GetClip(c.name)) anim.AddClip(c, c.name);
        }
        anim.clip = all.FirstOrDefault(c => c.name == "Sit");
        anim.playAutomatically = true;
        anim.wrapMode = WrapMode.Loop;
        anim.cullingType = AnimationCullingType.AlwaysAnimate;
        AssetDatabase.DeleteAsset(dir + "/" + name + ".prefab");             // older name: Resources.Load picked the FBX over it
        PrefabUtility.SaveAsPrefabAsset(inst, dir + "/" + name + " (TDF).prefab");
        Object.DestroyImmediate(inst);
        log.Add($"{name}: prefab saved; clips {string.Join(", ", all.Select(c => $"{c.name} {c.length:0.00}s legacy={c.legacy}"))}" +
                (unmapped.Count > 0 ? "; unmapped slots " + string.Join(", ", unmapped) : ""));
    }

    // ------------------------------------------------------------------ materials

    static Shader satin;
    static string matDir;

    static Material Store(Material m)
    {
        string p = matDir + "/" + m.name + ".mat";
        AssetDatabase.DeleteAsset(p);
        AssetDatabase.CreateAsset(m, p);
        return m;
    }

    // WFT_Builder.Satin / CandleSatin on the SoftSatin shader (URP Lit if it is missing)
    static Material Satin(string name, Color c, float sheen, float metal, float rim, float coat, float wrap,
                          Color? shadow = null, Color? rimColour = null, float lift = 0, float rimPower = 0)
    {
        satin ??= Shader.Find("WinterFairyTale/SoftSatin");
        var m = new Material(satin ? satin : Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Sheen", sheen); m.SetFloat("_Metal", metal); m.SetFloat("_RimStrength", rim);
        m.SetFloat("_Coat", coat); m.SetFloat("_Wrap", wrap); m.SetFloat("_ShadowLift", lift);
        if (shadow.HasValue) m.SetColor("_ShadowTint", shadow.Value);
        if (rimColour.HasValue) m.SetColor("_RimColor", rimColour.Value);
        if (rimPower > 0) m.SetFloat("_RimPower", rimPower);
        m.enableInstancing = true;
        return Store(m);
    }

    static Material Glow(string name, Color hdr)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        m.SetColor("_BaseColor", hdr);
        m.enableInstancing = true;
        return Store(m);
    }

    // see-through, like the spirit girl's glass body (TDF_Tools.SetupSpiritGirl)
    static Material Clear(string name, Color c, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        return Store(m);
    }

    static Material FlameMaterial(string name)
    {
        var m = new Material(Shader.Find("TDF/FriendFlame")) { name = name };
        m.SetFloat("_Intensity", 1.35f);
        bool candle = name.StartsWith("Candle");
        m.SetColor("_CoreColor", candle ? new Color(1f, .97f, .78f) : new Color(.96f, .88f, 1f));
        m.SetFloat("_CoreAmount", candle ? .85f : .55f);   // the ghost fire stays violet with a small pale heart (sheet_v2)
        return Store(m);
    }

    static Dictionary<string, Material> CoalMaterials(string dir)
    {
        matDir = dir + "/Materials";
        Color lav = new(0.74f, 0.66f, 0.88f), lavRim = new(0.80f, 0.70f, 1.0f);
        var skin = Satin("Coal_Skin", new Color(0.165f, 0.152f, 0.19f), 0.35f, 0f, 0.45f, 0.9f, 0.35f, lav, lavRim, 0.25f, 2.8f);
        var skin2 = Satin("Coal_Skin2", new Color(0.145f, 0.133f, 0.17f), 0.35f, 0f, 0.45f, 0.9f, 0.35f, lav, lavRim, 0.25f, 2.8f);
        var gold = Glow("Coal_Gold", new Color(1.7f, 1.12f, 0.2f));
        var pad = Satin("Coal_Pad", new Color(1.0f, 0.74f, 0.16f), 0.5f, 0.1f, 0.2f, 0.4f, 0.8f, new Color(1.0f, 0.82f, 0.62f), new Color(1.0f, 0.9f, 0.6f));
        var blush = Satin("Coal_Blush", new Color(0.93f, 0.56f, 0.68f), 0.3f, 0f, 0.3f, 0.2f, 0.6f, new Color(0.95f, 0.80f, 0.90f));
        var line = Satin("Coal_BlushLine", new Color(0.70f, 0.33f, 0.48f), 0.2f, 0f, 0.1f, 0f, 0.5f);
        var fang = Satin("Coal_Fang", new Color(0.97f, 0.95f, 0.98f), 0.5f, 0f, 0.2f, 0.6f, 0.6f);
        var ink = Satin("Coal_Ink", new Color(0.05f, 0.04f, 0.06f), 0.3f, 0f, 0.1f, 0.4f, 0.3f);
        return new()
        {
            [""] = skin, ["Coal"] = skin, ["CoalB"] = skin2, ["GoldGlow"] = gold, ["Ember"] = gold, ["GoldPad"] = pad,
            ["Blush"] = blush, ["BlushLine"] = line, ["Ink"] = ink, ["Fang"] = fang,
        };
    }

    static Dictionary<string, Material> CandleMaterials(string dir)
    {
        matDir = dir + "/Materials";
        Color pinkRim = new(1.0f, 0.86f, 0.90f), warmRim = new(1.0f, 0.93f, 0.70f), lavShade = new(0.98f, 0.90f, 1.04f);
        var wax = Satin("Candle_Wax", new Color(0.93f, 0.86f, 0.77f), 0.4f, 0f, 0.35f, 0.3f, 0.55f, lavShade, pinkRim, 0.45f);
        var top = Satin("Candle_WaxTop", new Color(0.97f, 0.93f, 0.87f), 0.5f, 0f, 0.3f, 0.45f, 0.55f, lavShade, pinkRim, 0.5f);
        var nub = Satin("Candle_Nub", new Color(0.95f, 0.87f, 0.78f), 0.45f, 0f, 0.35f, 0.4f, 0.55f, lavShade, pinkRim, 0.45f);
        var wick = Satin("Candle_Wick", new Color(0.36f, 0.20f, 0.16f), 0.2f, 0f, 0.2f, 0.1f, 0.3f, new Color(0.85f, 0.75f, 0.85f), warmRim);
        var eye = Satin("Candle_Eye", new Color(0.24f, 0.11f, 0.15f), 0.6f, 0f, 0.2f, 0.6f, 0.3f, new Color(0.75f, 0.65f, 0.85f), pinkRim);
        var hi = Glow("Candle_EyeHi", new Color(1.25f, 1.22f, 1.18f));
        var blush = Satin("Candle_Blush", new Color(0.95f, 0.58f, 0.68f), 0.3f, 0f, 0.2f, 0.2f, 0.4f, new Color(1.0f, 0.86f, 0.92f), pinkRim, 0.5f);
        var line = Satin("Candle_BlushLine", new Color(0.85f, 0.42f, 0.54f), 0.2f, 0f, 0.1f, 0.1f, 0.3f, new Color(1.0f, 0.85f, 0.9f), pinkRim, 0.4f);
        var mouth = Satin("Candle_Mouth", new Color(0.52f, 0.20f, 0.23f), 0.3f, 0f, 0.1f, 0.2f, 0.3f, new Color(0.9f, 0.75f, 0.85f), pinkRim);
        var tongue = Satin("Candle_Tongue", new Color(1.0f, 0.55f, 0.62f), 0.3f, 0f, 0.2f, 0.2f, 0.4f, new Color(1.05f, 0.88f, 0.92f), pinkRim, 0.5f);
        return new()
        {
            [""] = wax, ["Wax"] = wax, ["WaxTop"] = top, ["WaxDrip"] = top, ["WaxNub"] = nub, ["Wick"] = wick, ["Eye"] = eye,
            ["EyeHi"] = hi, ["Blush"] = blush, ["BlushLine"] = line, ["Mouth"] = mouth, ["Tongue"] = tongue,
            ["Flame"] = FlameMaterial("Candle_Flame"),
        };
    }

    static Dictionary<string, Material> GhostMaterials(string dir)
    {
        matDir = dir + "/Materials";
        // sheet_v2 palette: glass #F3D3F0, glass shade #C88FE0, bone #FFF8F4, hair #2E1A38, hair sheen #B49AD0, flame #A24BFA
        Color lav = new(0.84f, 0.74f, 1.0f), pinkRim = new(1.0f, 0.86f, 0.96f);
        var glass = Clear("Ghost_Glass", new Color(0.95f, 0.78f, 0.96f, 0.62f), 0.85f);
        var hand = Clear("Ghost_GlassHand", new Color(0.97f, 0.84f, 0.98f, 0.72f), 0.85f);
        var skin = Satin("Ghost_Skin", new Color(0.97f, 0.86f, 0.96f), 0.35f, 0f, 0.4f, 0.3f, 0.6f, new Color(0.95f, 0.86f, 1.0f), pinkRim, 0.5f);
        var hair = Satin("Ghost_Hair", new Color(0.24f, 0.13f, 0.29f), 0.55f, 0f, 0.4f, 0.8f, 0.35f, new Color(0.80f, 0.70f, 1.0f), new Color(0.71f, 0.60f, 0.82f), 0.2f, 2.8f);
        var eye = Satin("Ghost_Eye", new Color(0.13f, 0.06f, 0.12f), 0.3f, 0f, 0.1f, 0.3f, 0.3f);
        var mouth = Satin("Ghost_Mouth", new Color(0.40f, 0.15f, 0.28f), 0.3f, 0f, 0.1f, 0.2f, 0.3f);
        var blush = Clear("Ghost_Blush", new Color(0.96f, 0.52f, 0.66f, 0.55f), 0.4f);
        var sparkle = Glow("Ghost_Sparkle", new Color(2f, 2f, 2f));
        var bone = Glow("Ghost_Bone", new Color(1.30f, 1.20f, 1.24f));
        var pearl = Satin("Ghost_Pearl", new Color(0.97f, 0.94f, 0.99f), 0.6f, 0f, 0.4f, 0.9f, 0.5f, lav, pinkRim, 0.4f);
        var organza = Clear("Ghost_Organza", new Color(0.86f, 0.70f, 0.97f, 0.62f), 0.6f);
        var knot = Clear("Ghost_OrganzaKnot", new Color(0.72f, 0.54f, 0.94f, 0.88f), 0.6f);
        var gold = Satin("Ghost_Gold", new Color(0.93f, 0.77f, 0.49f), 0.5f, 0.6f, 0.3f, 0.6f, 0.4f, new Color(1.0f, 0.86f, 0.70f), new Color(1.0f, 0.92f, 0.70f));
        return new()
        {
            [""] = skin, ["Glass"] = glass, ["GlassHand"] = hand, ["Skin"] = skin, ["Hair"] = hair, ["Eye"] = eye, ["Mouth"] = mouth,
            ["Blush"] = blush, ["Sparkle"] = sparkle, ["Bone"] = bone, ["Pearl"] = pearl, ["Organza"] = organza,
            ["OrganzaKnot"] = knot, ["Gold"] = gold, ["GhostFlame"] = FlameMaterial("Ghost_Flame"),
        };
    }

    // The flame mesh with its colours baked in (FriendFlame shader): a pale core that turns to the flame colour
    // towards its edge and tip. Same bones and weights, so the Flame bone still sways it.
    static void Flame(SkinnedMeshRenderer r, string path, bool candle)
    {
        Color core = candle ? new Color(1.0f, 0.97f, 0.72f) : new Color(0.97f, 0.90f, 1.0f);
        Color mid = candle ? new Color(1.0f, 0.78f, 0.26f) : new Color(0.80f, 0.55f, 1.0f);
        Color edge = candle ? new Color(1.0f, 0.47f, 0.10f) : new Color(0.55f, 0.22f, 0.98f);
        var mesh = Object.Instantiate(r.sharedMesh);
        mesh.name = Path.GetFileNameWithoutExtension(path);
        var v = mesh.vertices;
        var b = mesh.bounds;
        int up = b.size.y >= b.size.x && b.size.y >= b.size.z ? 1 : b.size.z >= b.size.x ? 2 : 0;
        float maxR = 1e-5f;
        float Radial(Vector3 p) { var d = p - b.center; d[up] = 0; return d.magnitude; }
        foreach (var p in v) maxR = Mathf.Max(maxR, Radial(p));
        var cols = new Color[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            float t = Mathf.InverseLerp(b.min[up], b.max[up], v[i][up]);
            float e = Mathf.Clamp01(.2f * Mathf.Pow(Radial(v[i]) / maxR, 2f) + .85f * Mathf.Pow(t, 1.3f));
            var c = e < .5f ? Color.Lerp(core, mid, e * 2) : Color.Lerp(mid, edge, e * 2 - 1);
            cols[i] = c.linear;
        }
        mesh.colors = cols;
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        r.sharedMesh = mesh;
    }

    // ------------------------------------------------------------------ check

    static readonly Type Tools = typeof(TDF_Tools);
    static object Call(string method, params object[] args) =>
        Tools.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args);

    [MenuItem("Tools/TDF/Check Friends")]
    public static void CheckFriends()
    {
        log.Clear();
        EditorSceneManager.OpenScene(Scene);
        var bosses = Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include);
        var seated = new List<GameObject>();
        var walking = new List<GameObject>();
        foreach (var id in new[] { "coal", "candle", "ghost", "giant" })
        {
            var boss = bosses.FirstOrDefault(b => b.bossId == id);
            if (!boss || !boss.cuteForm) { log.Add("FAIL no friendly form for " + id); continue; }
            var cf = boss.cuteForm;
            if (FriendRemodel.For(id) != null)
            {
                // close-up the way Make Art frames the dialogue portraits (id_cute.png), alone in the studio
                var pic = (GameObject)Call("StudioCopy", cf.gameObject);
                FriendRemodel.Apply(pic.transform, id);
                foreach (var r in pic.GetComponentsInChildren<Renderer>())
                    log.Add($"  {id} draws {r.name} ({r.GetType().Name}) {string.Join(", ", r.sharedMaterials.Select(m => m ? m.name + "/" + m.shader.name : "none"))}" +
                            (r is SkinnedMeshRenderer sk && sk.sharedMesh ? $" colours {sk.sharedMesh.colors.Length}" : ""));
                Save((Texture2D)Call("Portrait", pic, .98f, 0f), "friend_" + id + "_new.png");
                Object.DestroyImmediate(pic);
            }
            var old = (GameObject)Call("StudioCopy", cf.gameObject);
            var fresh = (GameObject)Call("StudioCopy", cf.gameObject);
            bool done = FriendRemodel.Apply(fresh.transform, id);
            var bo = Measure(old); var bn = Measure(fresh);
            log.Add($"{id}: cuteForm local {cf.localScale} lossy {cf.lossyScale}; old {bo.size:F2}" +
                    (done ? $"; new {bn.size:F2} (seat x {bn.min.x - fresh.transform.position.x:F2}..{bn.max.x - fresh.transform.position.x:F2}, width limit 0.58 x {cf.lossyScale.x:F2})" : "; no new model"));
            old.transform.position += Vector3.right * 100;      // out of the studio until the line-up
            fresh.transform.position += Vector3.right * 100;
            seated.Add(old);
            if (done) seated.Add(fresh); else Object.DestroyImmediate(fresh);
            if (id == "giant") continue;
            // walkers at the disembark scale (EndingSequence.Disembark: 0.63)
            var oldWalker = OldWalker(id, .63f);
            var stride = new CompanionStride(id, .63f, null);
            stride.Place(Vector3.zero, Vector3.forward, .37f);
            foreach (var t in stride.Anchor.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 29;
            log.Add($"{id} walker: old {Measure(oldWalker).size:F2} new {Measure(stride.Anchor.gameObject).size:F2}");
            walking.Add(oldWalker); walking.Add(stride.Anchor.gameObject);
        }
        foreach (var g in walking) g.transform.position += Vector3.right * 200;
        Save(Row(seated, 1.6f), "friends_check_seated.png");
        foreach (var g in seated) Object.DestroyImmediate(g);
        Save(Row(walking, 1.2f), "friends_check_walkers.png");
        foreach (var g in walking) if (g) Object.DestroyImmediate(g);
        Write("friends_check_log.txt");
    }

    static GameObject OldWalker(string id, float scale)
    {
        string path = "CompanionWalks/" + id;
        var anchor = new GameObject(id + " old walker");
        anchor.transform.localScale = Vector3.one * scale;
        var m = Object.Instantiate(Resources.Load<GameObject>(path), anchor.transform, false);
        var clip = Resources.LoadAll<AnimationClip>(path).First(c => !c.name.StartsWith("__preview"));
        var hips = m.GetComponentsInChildren<Transform>().First(t => t.name == "Hips");
        clip.SampleAnimation(m, 0);
        float z0 = m.transform.InverseTransformPoint(hips.position).z;
        clip.SampleAnimation(m, 1.9f);
        m.transform.localPosition -= Vector3.forward * (m.transform.InverseTransformPoint(hips.position).z - z0);
        anchor.transform.rotation = Quaternion.LookRotation(-Vector3.forward, Vector3.up);
        foreach (var t in anchor.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 29;
        return anchor;
    }

    // what draws, from the posed skin (edit mode has no player loop to update skinned bounds)
    static Bounds Measure(GameObject g)
    {
        bool first = true; var b = new Bounds();
        void Add(Vector3 p) { if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p); }
        foreach (var r in g.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r.forceRenderingOff || r.name.StartsWith("Spark") || r.name.StartsWith("Star")) continue;
            if (r is SkinnedMeshRenderer sm)
            {
                var m = new Mesh();
                sm.BakeMesh(m, false);                   // false: the vertices carry the parents' scale
                foreach (var v in m.vertices) Add(sm.transform.position + sm.transform.rotation * v);
                Object.DestroyImmediate(m);
            }
            else if (r is MeshRenderer) { Add(r.bounds.min); Add(r.bounds.max); }
        }
        return b;
    }

    // true size, side by side (old, new, old, new ...), seen from the front
    static Texture2D Row(List<GameObject> items, float gap)
    {
        var studio = new Vector3(0, -600, 0);
        float x = 0;
        foreach (var g in items)
        {
            var b = Measure(g);
            g.transform.position += new Vector3(-(x + b.size.x * .5f) - b.center.x, studio.y - b.min.y, studio.z - b.center.z);
            x += b.size.x + gap * (items.IndexOf(g) % 2 == 0 ? .35f : 1f);
        }
        foreach (var g in items) Call("FreezeSkinned", g);
        var all = Measure(items[0]);
        foreach (var g in items) all.Encapsulate(Measure(g));
        const int w = 2400, h = 900;
        var cam = (Camera)Call("StudioCamera", w, h, new Color(.93f, .85f, .97f, 1));
        cam.fieldOfView = 16;
        float tan = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
        float dist = Mathf.Max(all.size.x * .5f / (tan * w / h), all.size.y * .62f / tan) * 1.1f;
        cam.transform.position = all.center + new Vector3(0, all.size.y * .15f, dist);
        cam.transform.LookAt(all.center);
        var tex = (Texture2D)Call("Grab", cam);
        Call("Cleanup", cam);
        return tex;
    }

    static void Save(Texture2D tex, string file) => Call("Save", tex, Path.Combine(Out, file), true);

    static void Write(string file)
    {
        Directory.CreateDirectory(Out);
        File.WriteAllText(Path.Combine(Out, file), string.Join("\n", log));
        foreach (var l in log) Debug.Log("[TDF friends] " + l);
    }

    public static void SetupAndCheck()
    {
        SetupFriends();
        var setup = new List<string>(log);
        CheckFriends();
        log.InsertRange(0, setup);
        Write("friends_check_log.txt");
    }
}
