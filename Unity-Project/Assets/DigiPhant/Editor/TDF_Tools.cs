using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DigiPhant;
using RoyalRiderModeling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using WinterFairyTale;
using Object = UnityEngine.Object;

// TDF helpers.
//  Tools > TDF > Make Art     renders the title backdrop, the dialogue portraits and the boss line-up (edit mode,
//                             works in batchmode: -executeMethod TDF_Tools.MakeArt).
//  Tools > TDF > Capture Run  plays the game with simulated gestures and saves screenshots to TDF_Renders/
//                             (needs the editor window; -executeMethod TDF_Tools.CaptureRun quits when done).
public static class TDF_Tools
{
    const string Scene = "Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity";
    const string Portraits = "Assets/DigiPhant/Resources/StoryPortraits";
    const string StartArt = "Assets/DigiPhant/Resources/StartScreen";
    static string Project => Path.GetDirectoryName(Application.dataPath);
    // TDF_CAPTURE_OUT sends a capture run somewhere else, so it does not overwrite the shots in TDF_Renders
    static string Out => Environment.GetEnvironmentVariable("TDF_CAPTURE_OUT") is { Length: > 0 } custom ? custom : Path.Combine(Project, "TDF_Renders");
    const int StudioLayer = 29;
    static readonly Vector3 Studio = new(0, -600, 0);

    // ------------------------------------------------------------------ spirit girl (new ghost model)

    const string SpiritFolder = "Assets/DigiPhant/Resources/SpiritGirl";

    [MenuItem("Tools/TDF/Set Up Spirit Girl")]
    public static void SetupSpiritGirl()
    {
        string fbx = SpiritFolder + "/SpiritGirl.fbx";
        AssetDatabase.ImportAsset(fbx, ImportAssetOptions.ForceUpdate);
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        mi.animationType = ModelImporterAnimationType.Legacy;
        mi.importAnimation = true;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.importCameras = false; mi.importLights = false;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips) { c.name = "Idle_Float"; c.loopTime = true; c.wrapMode = WrapMode.Loop; }
        mi.clipAnimations = clips;
        mi.SaveAndReimport();

        Directory.CreateDirectory(SpiritFolder + "/Materials");
        Material Lit(string name, Color c, bool transparent, float smooth = .4f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (transparent)
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
            }
            return Store(m);
        }
        Material Satin(string name, Color c)
        {
            var shader = Shader.Find("WinterFairyTale/SoftSatin");
            if (!shader) return Lit(name, c, false);
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", c);
            return Store(m);
        }
        Material Glow(string name, Color c, float k)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
            m.SetColor("_BaseColor", new Color(c.r * k, c.g * k, c.b * k, 1));
            return Store(m);
        }
        Material Store(Material m)
        {
            string p = SpiritFolder + "/Materials/" + m.name + ".mat";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p);
            EditorUtility.SetDirty(m);
            return m;
        }
        // colours read off the carl renders (pose_test_sheet, face): rose glass body, warm glowing bones, plum hair
        var map = new Dictionary<string, Material>
        {
            ["Body_Glass"] = Lit("Spirit_BodyGlass", new Color(1f, .74f, .95f, .45f), true, .85f),
            ["Bone_Glow"] = Glow("Spirit_BoneGlow", new Color(1f, .90f, .76f), 1.25f),
            ["Heart_Orb"] = Glow("Spirit_HeartOrb", new Color(1f, .97f, .92f), 3.2f),
            ["Hair_Dark"] = Satin("Spirit_HairDark", new Color(.32f, .17f, .28f)),
            ["Hair_Mauve"] = Satin("Spirit_HairMauve", new Color(.47f, .29f, .41f)),
            ["Hair_Lilac"] = Satin("Spirit_HairLilac", new Color(.64f, .47f, .66f)),
            ["Face_Lash"] = Satin("Spirit_Lash", new Color(.09f, .02f, .06f)),
            ["Face_Lip"] = Satin("Spirit_Lip", new Color(.30f, .08f, .17f)),
            ["Face_Brow"] = Satin("Spirit_Brow", new Color(.40f, .22f, .36f)),
            ["Face_Blush"] = Lit("Spirit_Blush", new Color(.96f, .40f, .62f, .40f), true),
            ["Face_Sparkle"] = Glow("Spirit_Sparkle", Color.white, 2f),
        };
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var missing = new List<string>();
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string key = mats[i] ? mats[i].name.Replace(" (Instance)", "") : "";
                if (map.TryGetValue(key, out var m)) mats[i] = m; else missing.Add(r.name + ":" + key);
            }
            r.sharedMaterials = mats;
            r.shadowCastingMode = r.sharedMaterials.Length > 0 && r.sharedMaterials[0].name.Contains("Glass")
                ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer sm) sm.updateWhenOffscreen = true;
        }
        var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        var anim = inst.GetComponent<Animation>() ?? inst.AddComponent<Animation>();
        if (clip)
        {
            clip.wrapMode = WrapMode.Loop;
            if (!anim.GetClip(clip.name)) anim.AddClip(clip, clip.name);
            anim.clip = clip;
            anim.wrapMode = WrapMode.Loop;
            anim.playAutomatically = true;
            anim.cullingType = AnimationCullingType.AlwaysAnimate;
        }
        string clipInfo = clip ? $"{clip.name} {clip.length:0.00}s legacy={clip.legacy} curves={AnimationUtility.GetCurveBindings(clip).Length}" : "no clip in fbx";
        PrefabUtility.SaveAsPrefabAsset(inst, SpiritFolder + "/SpiritGirl.prefab");
        Object.DestroyImmediate(inst);
        AssetDatabase.SaveAssets();
        string report = "spirit girl prefab saved; animation " + clipInfo +
                        (missing.Count > 0 ? "; unmapped " + string.Join(", ", missing) : "");
        Directory.CreateDirectory(Out);
        File.WriteAllText(Path.Combine(Out, "spirit_setup_log.txt"), report);
        Debug.Log("TDF " + report);
    }

    // Old ghost and the spirit girl version, each rendered alone from the same camera (true scale), for the
    // size and look checks. Saves TDF_Renders/ghost_test_old.png and ghost_test_new.png.
    [MenuItem("Tools/TDF/Ghost Size Test")]
    public static void GhostSizeTest()
    {
        EditorSceneManager.OpenScene(Scene);
        var boss = Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include).First(b => b.bossId == "ghost");
        foreach (var label in new[] { "old", "new" })
        {
            var g = StudioCopy(boss.bossForm.gameObject);
            g.transform.SetPositionAndRotation(Studio, Quaternion.identity);
            if (label == "new") Debug.Log("TDF ghost test remodel " + TDFTestDriver.RemodelGhost(g.transform) + " " + TDFTestDriver.RemodelReport);
            FreezeSkinned(g);
            var bb = Bounds(g);
            Debug.Log($"TDF ghost test {label} bounds min {bb.min} max {bb.max}");
            foreach (var sm in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Debug.Log($"TDF skinned {sm.name} enabled={sm.enabled} off={sm.forceRenderingOff} bounds {sm.bounds.min} {sm.bounds.max} scale {sm.transform.lossyScale}");
            var cam = StudioCamera(900, 1200, new Color(.93f, .85f, .97f, 1));
            cam.fieldOfView = 30;
            var focus = Studio + new Vector3(0, 2.2f, 0);
            cam.transform.position = focus + new Vector3(0, .3f, 11f);
            cam.transform.LookAt(focus);
            Save(Grab(cam), Path.Combine(Out, "ghost_test_" + label + ".png"));
            Cleanup(cam);
            Object.DestroyImmediate(g);
        }
    }

    // ------------------------------------------------------------------ cinematic lighting import
    // Moves the lighting rig of a built environment scene (_TDF_CinematicSource.unity, made by transplant.py from the
    // team's cinematic lighting branch) into the game scene: the _Lighting root, the sun shafts and the scene's
    // ambient / fog / sky settings. The RideLightDirector is re-pointed at the game scene's coaster.
    const string CineSource = "Assets/WinterFairyTale/Scenes/_TDF_CinematicSource.unity";

    [MenuItem("Tools/TDF/Import Cinematic Lighting")]
    public static void ImportCinematicLighting()
    {
        var log = new List<string>();
        var game = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var source = EditorSceneManager.OpenScene(CineSource, OpenSceneMode.Additive);
        GameObject Root(UnityEngine.SceneManagement.Scene sc, string n) => sc.GetRootGameObjects().FirstOrDefault(g => g.name == n);

        // scene-wide light settings live per scene: read them with the source active, write them with the game active
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(source);
        var ambientMode = RenderSettings.ambientMode; var sky = RenderSettings.ambientSkyColor; var eq = RenderSettings.ambientEquatorColor;
        var ground = RenderSettings.ambientGroundColor; var ambientIntensity = RenderSettings.ambientIntensity;
        var fog = RenderSettings.fog; var fogMode = RenderSettings.fogMode; var fogColor = RenderSettings.fogColor; var fogDensity = RenderSettings.fogDensity;
        var skybox = RenderSettings.skybox; var reflection = RenderSettings.reflectionIntensity; var shadowColor = RenderSettings.subtractiveShadowColor;
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(game);
        RenderSettings.ambientMode = ambientMode; RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = eq;
        RenderSettings.ambientGroundColor = ground; RenderSettings.ambientIntensity = ambientIntensity;
        RenderSettings.fog = fog; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor; RenderSettings.fogDensity = fogDensity;
        if (skybox) RenderSettings.skybox = skybox;
        RenderSettings.reflectionIntensity = reflection; RenderSettings.subtractiveShadowColor = shadowColor;
        log.Add($"render settings: fog {fogDensity:0.0000} ambient {sky}");

        // the lighting rig
        var oldLighting = Root(game, "_Lighting");
        var newLighting = Root(source, "_Lighting");
        if (!newLighting) { log.Add("FAIL no _Lighting in source"); Done(); return; }
        if (oldLighting) Object.DestroyImmediate(oldLighting);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(newLighting, game);
        var sun = newLighting.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Directional);
        if (sun) RenderSettings.sun = sun;
        log.Add("lighting rig: " + newLighting.GetComponentsInChildren<Light>(true).Length + " lights, sun " + (sun ? sun.name : "none"));
        var director = newLighting.GetComponent<RideLightDirector>();
        if (director)
        {
            director.sun = sun;
            director.director = Object.FindObjectsByType<BossDirector>(FindObjectsInactive.Include).FirstOrDefault(d => d.gameObject.scene == game);
            director.track = Object.FindObjectsByType<CoasterTrack>(FindObjectsInactive.Include).FirstOrDefault(t => t.gameObject.scene == game);
            log.Add($"ride light director: boss director {(director.director ? "ok" : "MISSING")}, track {(director.track ? "ok" : "MISSING")}");
        }
        else log.Add("no RideLightDirector on _Lighting");

        // sun shafts go into the game's own atmosphere root (which keeps its other changes)
        var srcFx = Root(source, "_Atmosphere_FX"); var gameFx = Root(game, "_Atmosphere_FX");
        if (srcFx && gameFx)
        {
            foreach (var old in gameFx.transform.Cast<Transform>().Where(t => t.name.StartsWith("SunShaft")).ToList()) Object.DestroyImmediate(old.gameObject);
            int n = 0;
            foreach (var shaft in srcFx.transform.Cast<Transform>().Where(t => t.name.StartsWith("SunShaft")).ToList())
            {
                shaft.SetParent(null, true);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(shaft.gameObject, game);
                shaft.SetParent(gameFx.transform, true);
                n++;
            }
            log.Add("sun shafts: " + n);
        }
        EditorSceneManager.MarkSceneDirty(game);
        EditorSceneManager.SaveScene(game);
        EditorSceneManager.CloseScene(source, true);
        AssetDatabase.DeleteAsset(CineSource);
        Done();

        void Done()
        {
            Directory.CreateDirectory(Out);
            File.WriteAllLines(Path.Combine(Out, "cinematic_import_log.txt"), log);
            Debug.Log("TDF cinematic import: " + string.Join(" | ", log));
        }
    }

    // ------------------------------------------------------------------ boss fire rigs
    // The team's BossFireRig (WFT_Builder_Bosses.cs) rebuilt on the game scene's own boss instances, beside BossForm
    // (see BossFireRigFollow). The spirit girl gets a soft pink light only: no ghost fire, no embers.
    static readonly Dictionary<string, (Color fire, float height, bool pool, string ember)> FireDefs = new()
    {
        ["coal"] = (new Color(1.0f, 0.62f, 0.42f), 0.5f, true, "M_Boss_Coal_Ember"),     // the lower-case name collides on macOS
        ["candle"] = (new Color(1.0f, 0.80f, 0.45f), 0.8f, true, "M_Boss_candle_Ember"),
        ["ghost"] = (new Color(1.0f, 0.70f, 0.95f), 0.6f, false, null),
        ["giant"] = (new Color(0.55f, 0.93f, 1.0f), 0.62f, true, "M_Boss_giant_Ember"),
    };
    const string Mats = "Assets/WinterFairyTale/Generated/Materials/";

    [MenuItem("Tools/TDF/Add Boss Fire Rigs")]
    public static void AddBossFireRigs()
    {
        var log = new List<string>();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        foreach (var boss in Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include))
        {
            if (!FireDefs.TryGetValue(boss.bossId, out var def) || !boss.bossForm) { log.Add("skip " + boss.name); continue; }
            foreach (var old in boss.transform.Cast<Transform>().Where(t => t.name == "FireRig (TDF)" || t.name == "DefeatSteam (TDF)").ToList())
                Object.DestroyImmediate(old.gameObject);
            // body size, as the builder's BossBodyBounds: the form's meshes without any fire or sparkle parts
            var rs = boss.bossForm.GetComponentsInChildren<Renderer>(true)
                .Where(r => r is MeshRenderer or SkinnedMeshRenderer && !r.name.StartsWith("Fire") && !r.name.StartsWith("Spark") && !r.name.StartsWith("Wisp")).ToArray();
            if (rs.Length == 0) { log.Add("no body " + boss.bossId); continue; }
            var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            var form = boss.bossForm;
            float h = Mathf.Max(1f, bb.max.y - form.position.y);
            float k = Mathf.Clamp(h / 2.5f, .8f, 2.2f);
            float fy = Mathf.Max(1.3f, h * def.height);
            float front = Vector3.Dot(bb.max - form.position, form.forward);
            float fz = Mathf.Clamp(front + .35f, .5f, Mathf.Max(.8f, h * .4f));

            var rig = new GameObject("FireRig (TDF)");
            rig.transform.SetParent(boss.transform, false);
            rig.transform.SetPositionAndRotation(form.position, form.rotation);
            var follow = rig.AddComponent<BossFireRigFollow>();
            follow.boss = boss;

            var lt = new GameObject("FireLight");
            lt.transform.SetParent(rig.transform, false);
            lt.transform.localPosition = new Vector3(0, fy, fz);
            var l = lt.AddComponent<Light>();
            l.type = LightType.Point; l.color = def.fire; l.shadows = LightShadows.None;
            l.range = Mathf.Clamp(5f + h * 1.6f, 7f, 14f);
            l.intensity = Mathf.Clamp(1.1f * fy * fy, 2.5f, 8f) * (boss.bossId == "ghost" ? .7f : 1f);   // capped: the tall giant was bleached at 24
            var fl = lt.AddComponent<FireFlicker>();
            fl.target = l; fl.boss = boss; fl.amount = boss.bossId == "ghost" ? .10f : .22f; fl.speed = boss.bossId == "ghost" ? 2f : 5f;

            if (def.pool)
            {
                var pool = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(pool.GetComponent<Collider>());
                pool.name = "FirePool";
                pool.transform.SetParent(rig.transform, false);
                pool.transform.localPosition = new Vector3(0, .03f, fz * .5f);
                pool.transform.localRotation = Quaternion.Euler(90, 0, 0);
                float d = Mathf.Clamp(3f + h * 2f, 5f, 14f);
                pool.transform.localScale = new Vector3(d, d, 1);
                var pr = pool.GetComponent<MeshRenderer>();
                pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Mats + "M_Boss_" + boss.bossId + "_FirePool.mat");
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.receiveShadows = false;
                follow.pool = pool.transform;
            }
            if (def.ember != null)
            {
                var ps = Particles("FireEmbers", rig.transform, new Vector3(0, fy * .8f, fz * .5f), Mats + def.ember + ".mat");
                var main = ps.main;
                main.loop = true; main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.6f); main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(.03f * k, .09f * k);
                main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, .9f, .8f, .7f));
                main.maxParticles = 90; main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = Mathf.Clamp(8f + h * 4f, 10f, 26f);
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = Mathf.Clamp(h * .28f, .35f, 1.6f);
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-.12f, .12f); vel.y = new ParticleSystem.MinMaxCurve(.35f * k, 1.1f * k); vel.z = new ParticleSystem.MinMaxCurve(-.12f, .12f);
                var nz = ps.noise; nz.enabled = true; nz.strength = .25f; nz.frequency = .5f; nz.quality = ParticleSystemNoiseQuality.Low;
                var sol = ps.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .2f), new Keyframe(.15f, 1), new Keyframe(1, 0)));
                ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = .05f;
            }
            // the fire goes out: a burst of steam tinted by the fire, played by BossActor when it is defeated
            var steam = Particles("DefeatSteam (TDF)", boss.transform, form.position + Vector3.up * Mathf.Max(.8f, h * .45f), Mats + "M_FX_Steam.mat");
            var sm = steam.main;
            sm.loop = false; sm.playOnAwake = false; sm.duration = 1.2f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f); sm.startSpeed = new ParticleSystem.MinMaxCurve(.5f * k, 1.8f * k);
            sm.startSize = new ParticleSystem.MinMaxCurve(.7f * k, 1.7f * k); sm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, .9f), Color.Lerp(Color.white, def.fire, .35f));
            sm.maxParticles = 40; sm.simulationSpace = ParticleSystemSimulationSpace.World; sm.gravityModifier = -.12f;
            var se = steam.emission; se.rateOverTime = 0f; se.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)30) });
            var ss = steam.shape; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = Mathf.Clamp(h * .3f, .4f, 1.8f);
            var sg = new Gradient();
            sg.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                       new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0, 1) });
            var sc = steam.colorOverLifetime; sc.enabled = true; sc.color = new ParticleSystem.MinMaxGradient(sg);
            var sz = steam.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .45f), new Keyframe(1, 1.5f)));
            steam.GetComponent<ParticleSystemRenderer>().maxParticleSize = .7f;
            boss.defeatBurst = steam;
            EditorUtility.SetDirty(boss);
            log.Add($"{boss.bossId}: height {h:0.0} m, light {l.intensity:0.0} at {fy:0.0} m, pool {def.pool}, embers {def.ember != null}");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Directory.CreateDirectory(Out);
        File.WriteAllLines(Path.Combine(Out, "boss_fire_log.txt"), log);
        Debug.Log("TDF boss fire rigs: " + string.Join(" | ", log));
    }

    static ParticleSystem Particles(string name, Transform parent, Vector3 localPos, string materialPath)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        if (parent.GetComponent<BossActor>()) go.transform.position = localPos;       // steam: given in world space
        var ps = go.AddComponent<ParticleSystem>();
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return ps;
    }

    // ------------------------------------------------------------------ art

    [MenuItem("Tools/TDF/Make Art")]
    public static void MakeArt()
    {
        EditorSceneManager.OpenScene(Scene);
        Directory.CreateDirectory(Portraits);
        Directory.CreateDirectory(StartArt);
        Directory.CreateDirectory(Out);
        var log = new List<string>();

        string pick = EditorPrefs.GetString("TDF.Backdrop", "Cam06_Castle_Closeup");
        foreach (var name in new[] { "Cam01_Hero_Bridge_Lake_Castle", "Cam02_Overview_Aerial", "Cam06_Castle_Closeup", "Cam07_LakeShore_East",
                                     "Cam09_Statue_Pond", "Cam12_Castle_EndStation", "Cam04_SnowForest" })
        {
            var cam = FindByName(name)?.GetComponent<Camera>();
            if (!cam) { log.Add("no camera " + name); continue; }
            var tex = RenderCamera(cam, 1920, 1080, false);
            if (name == pick) { File.WriteAllBytes(StartArt + "/Backdrop.png", tex.EncodeToPNG()); log.Add("backdrop from " + name); }
            Save(tex, Path.Combine(Out, "backdrop_candidates", name + ".png"));
        }

        var bosses = Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include);
        var lineup = new List<(GameObject model, string label)>();
        float shelf = 0;
        foreach (var id in new[] { "coal", "candle", "ghost", "giant" })
        {
            var boss = bosses.FirstOrDefault(b => b.bossId == id);
            if (!boss) { log.Add("FAIL no boss " + id); continue; }
            // one model in the studio at a time, then park it out of frame for the line-up
            var big = StudioCopy(boss.bossForm.gameObject);
            if (id == "ghost")
            {
                log.Add("ghost remodel " + TDFTestDriver.RemodelGhost(big.transform) + " " + TDFTestDriver.RemodelReport);
                foreach (var r in big.GetComponentsInChildren<MeshRenderer>(true))
                    log.Add($"  part {r.name} {r.bounds.size} off={r.forceRenderingOff}");
            }
            Save(Portrait(big, id == "coal" ? .9f : .62f, 0), Portraits + "/" + id + "_big.png");
            big.transform.position += Vector3.right * (shelf += 40);
            var small = StudioCopy(boss.cuteForm.gameObject);
            if (FriendRemodel.Apply(small.transform, id)) log.Add("friend remodel " + id);   // the new rigged friend (coal, candle, ghost)
            Save(Portrait(small, .98f, 0), Portraits + "/" + id + "_cute.png");
            small.transform.position += Vector3.right * (shelf += 40);
            lineup.Add((big, id)); lineup.Add((small, id + " friend"));
            log.Add("portraits " + id);
        }
        var ending = Object.FindAnyObjectByType<EndingSequence>(FindObjectsInactive.Include);
        if (ending && ending.standingElephantPrefab)
        {
            var elephant = StudioCopy(ending.standingElephantPrefab);
            Save(Portrait(elephant, .5f, ElephantYaw(elephant)), Portraits + "/Phanny.png");
            Object.DestroyImmediate(elephant);
            log.Add("portrait Phanny");
        }
        else log.Add("FAIL no elephant prefab");

        Save(Lineup(lineup), Path.Combine(Out, "Boss_Lineup.png"), false);
        foreach (var (m, _) in lineup) Object.DestroyImmediate(m);
        AssetDatabase.Refresh();
        foreach (var path in Directory.GetFiles(Portraits, "*.png").Concat(Directory.GetFiles(StartArt, "*.png")))
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        File.WriteAllLines(Path.Combine(Out, "make_art_log.txt"), log);
        Debug.Log("TDF MakeArt: " + string.Join(" | ", log));
    }

    static float ElephantYaw(GameObject g)
    {
        // face the camera: the trunk is the part furthest along the model's forward axis
        var trunk = g.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.Contains("Trunk7") || t.name.Contains("Trunk6"));
        if (!trunk) return 0;
        var d = Vector3.ProjectOnPlane(trunk.position - Bounds(g).center, Vector3.up);
        return Vector3.SignedAngle(Vector3.forward, d, Vector3.up);
    }

    static GameObject FindByName(string n) =>
        Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).FirstOrDefault(t => t.name == n)?.gameObject;

    static GameObject StudioCopy(GameObject source)
    {
        var g = Object.Instantiate(source);
        g.SetActive(true);
        g.transform.SetPositionAndRotation(Studio, Quaternion.identity);
        g.transform.localScale = source.transform.lossyScale;
        foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = StudioLayer;
        return g;
    }

    static Bounds Bounds(GameObject g)
    {
        // only what actually draws
        var rs = g.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !r.forceRenderingOff && r is MeshRenderer or SkinnedMeshRenderer
                                                                  && !r.name.StartsWith("Spark") && !r.name.StartsWith("Star") && r.name != "Mote").ToArray();
        if (rs.Length == 0) rs = g.GetComponentsInChildren<Renderer>();
        bool first = true;
        var b = new Bounds();
        void Add(Bounds x) { if (first) { b = x; first = false; } else b.Encapsulate(x); }
        foreach (var r in rs)
        {
            // skinned meshes keep updateWhenOffscreen on, so their world box follows moves and scaling in edit mode
            Add(r.bounds);
        }
        return b;
    }

    // Batchmode edit mode has no player loop, so a skinned mesh that was moved or scaled still draws its old skin.
    // Bake each one into a plain mesh in place before a studio render.
    static void FreezeSkinned(GameObject g)
    {
        foreach (var sm in g.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!sm.enabled || sm.forceRenderingOff) continue;
            var mesh = new Mesh { name = sm.name + " (frozen)" };
            sm.BakeMesh(mesh, false);                    // vertices already carry the scale
            var frozen = new GameObject(sm.name + " frozen", typeof(MeshFilter), typeof(MeshRenderer));
            frozen.layer = sm.gameObject.layer;
            frozen.transform.SetPositionAndRotation(sm.transform.position, sm.transform.rotation);
            frozen.transform.SetParent(sm.transform.parent, true);
            frozen.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = frozen.GetComponent<MeshRenderer>();
            mr.sharedMaterials = sm.sharedMaterials;
            mr.shadowCastingMode = sm.shadowCastingMode;
            sm.enabled = false;
        }
    }

    static Camera StudioCamera(int w, int h, Color background)
    {
        var go = new GameObject("TDF studio camera");
        var cam = go.AddComponent<Camera>();
        cam.cullingMask = 1 << StudioLayer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        cam.fieldOfView = 24;
        cam.nearClipPlane = .05f; cam.farClipPlane = 200;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        cam.targetTexture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture.antiAliasing = 8;
        var key = new GameObject("key").AddComponent<Light>();
        key.transform.SetParent(go.transform, false);
        key.type = LightType.Directional; key.intensity = .9f; key.color = new Color(1, .95f, .92f);
        key.cullingMask = 1 << StudioLayer;
        key.transform.localRotation = Quaternion.Euler(18, -28, 0);
        return cam;
    }

    static Texture2D Portrait(GameObject model, float frameShare, float yaw)
    {
        model.transform.rotation = Quaternion.Euler(0, -yaw, 0);
        FreezeSkinned(model);
        var b = Bounds(model);
        var cam = StudioCamera(512, 512, new Color(0, 0, 0, 0));
        float frameH = b.size.y * frameShare * 1.05f;
        var focus = new Vector3(b.center.x, b.max.y - frameH * .5f + b.size.y * .02f, b.center.z);
        float dist = frameH * .5f / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) + b.extents.z;
        cam.transform.position = focus + new Vector3(0, frameH * .12f, dist);
        cam.transform.LookAt(focus);
        var tex = Grab(cam);
        Cleanup(cam);
        return tex;
    }

    static Texture2D Lineup(List<(GameObject model, string label)> items)
    {
        const int w = 3200, h = 900;
        var cam = StudioCamera(w, h, new Color(.93f, .85f, .97f, 1));
        // Pairs read left to right (the camera looks down -Z, so screen-right is -X). Big forms are shown at one
        // height and friends at half of it, so all eight read at poster size; true sizes differ a lot.
        float x = 0;
        for (int i = 0; i < items.Count; i++)
        {
            var m = items[i].model;
            bool friend = items[i].label.EndsWith("friend");
            m.transform.rotation = Quaternion.Euler(0, friend ? -10 : 10, 0);
            var b0 = Bounds(m);
            float k = (friend ? 1.05f : 2.1f) / Mathf.Max(.01f, b0.size.y);
            var pivot = m.transform.position;
            m.transform.localScale *= k;
            // scaled about the root: work the new box out instead of re-measuring skinned meshes
            var b = new Bounds(pivot + (b0.center - pivot) * k, b0.size * k);
            float width = Mathf.Max(b.size.x, .8f);
            m.transform.position += new Vector3(-(x + width * .5f) - b.center.x, Studio.y - b.min.y, Studio.z - b.center.z);
            x += width + (friend ? 1.0f : .35f);
        }
        foreach (var (m, _) in items) FreezeSkinned(m);
        var all = Bounds(items[0].model);
        foreach (var (m, _) in items) all.Encapsulate(Bounds(m));
        cam.fieldOfView = 16;
        float dist = Mathf.Max(all.size.x * .5f / (Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * w / h), all.size.y * .62f / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad));
        cam.transform.position = all.center + new Vector3(0, all.size.y * .18f, dist * 1.08f);
        cam.transform.LookAt(all.center + Vector3.down * all.size.y * .04f);
        var tex = Grab(cam);
        Cleanup(cam);
        return tex;
    }

    static Texture2D RenderCamera(Camera source, int w, int h, bool alpha)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        var old = source.targetTexture;
        source.targetTexture = rt;
        source.Render(); source.Render();      // first render after load can use stale lighting
        source.targetTexture = old;
        var tex = Read(rt, alpha);
        rt.Release();
        return tex;
    }

    static Texture2D Grab(Camera cam)
    {
        cam.Render(); cam.Render();
        return Read(cam.targetTexture, true);
    }

    static Texture2D Read(RenderTexture rt, bool alpha)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        return tex;
    }

    static void Cleanup(Camera cam)
    {
        var rt = cam.targetTexture;
        cam.targetTexture = null;
        if (rt) rt.Release();
        Object.DestroyImmediate(cam.gameObject);
    }

    static void Save(Texture2D tex, string path, bool destroy = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        if (destroy) Object.DestroyImmediate(tex);
    }

    // ------------------------------------------------------------------ capture run

    static readonly List<string> runLog = new();
    static double phaseStart;
    static int step;
    static bool quitWhenDone;
    static readonly HashSet<string> shots = new();
    static int toggle;

    [MenuItem("Tools/TDF/Capture Run")]
    public static void CaptureRunMenu() => Begin(false);
    public static void CaptureRun() => Begin(true);
    [MenuItem("Tools/TDF/Capture Fights Only")]
    public static void CaptureFightsMenu() => Begin(false, true);
    public static void CaptureFights() => Begin(true, true);
    static readonly string[] fightOrder = { "coal", "candle", "ghost", "giant" };
    static int fightIndex;

    static void Begin(bool quit, bool fightsOnly = false)
    {
        quitWhenDone = quit;
        Directory.CreateDirectory(Out);
        runLog.Clear(); shots.Clear(); step = fightsOnly ? 20 : 0; fightIndex = 0;
        EditorSceneManager.OpenScene(Scene);
        SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", fightsOnly);
        var gameView = Type.GetType("UnityEditor.GameView,UnityEditor");
        if (gameView != null)
        {
            var w = EditorWindow.GetWindow(gameView, false, null, !quit);
            w.position = new Rect(40, 40, 1600, 940);
        }
        // keep the game loop running even if the editor window loses focus; put back in Finish()
        SessionState.SetBool("TDF.RunInBackgroundWas", PlayerSettings.runInBackground);
        PlayerSettings.runInBackground = true;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        phaseStart = EditorApplication.timeSinceStartup;
        EditorApplication.isPlaying = true;
        Log("capture started");
    }

    static void Log(string s)
    {
        runLog.Add($"{EditorApplication.timeSinceStartup:0.0} {s}");
        File.WriteAllLines(Path.Combine(Out, "capture_log.txt"), runLog);
    }

    static double Age => EditorApplication.timeSinceStartup - phaseStart;
    static void Next(string why) { step++; phaseStart = EditorApplication.timeSinceStartup; Log($"step {step}: {why}"); }

    static void Shot(string name)
    {
        if (!shots.Add(name)) return;
        ScreenCapture.CaptureScreenshot(Path.Combine(Out, name + ".png"));
        Log("shot " + name);
    }

    static void Pulse(int mask)
    {
        // a held sign for ~0.5 s, then released, so each press is a fresh rising edge
        toggle++;
        TDFTestDriver.Gesture(toggle % 40 < 22 ? mask : 0);
    }

    static void Tick()
    {
        try { Run(); }
        catch (Exception e) { Log("ERROR " + e); Finish(); }
    }

    static void Run()
    {
        if (!EditorApplication.isPlaying) { if (step > 0 && Age > 5) Finish(); return; }
        if (!CameraStrip.TestPicture)
        {
            // no webcam in a capture run: show a drawn three-player frame in the camera strip instead
            var still = Path.Combine(Project, "TDF_Renders", "camera_layout_mock", "camera_mock.jpg");
            if (File.Exists(still)) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(still)); CameraStrip.TestPicture = t; }
        }
        switch (step)
        {
            case 0: if (TDFTestDriver.GuideActive && Age > 4) { Shot("01_title"); Next("title shown"); } else if (Age > 60) Fail("no title"); break;
            case 1: TDFTestDriver.Gesture(1); if (TDFTestDriver.StoryActive) Next("OK accepted, story card"); else if (Age > 10) Fail("OK not accepted"); break;
            case 2: if (Age > 1.6) { Shot("02_story"); Next("story shot"); } break;
            case 3: Pulse(2); if (!TDFTestDriver.StoryActive) Next("story finished"); else if (Age > 30) Fail("story stuck"); break;
            case 4: if (Age > 4) { Shot("03_film"); TDFTestDriver.SkipFilm(); Next("film skipped"); } break;
            case 5: if (TDFTestDriver.BattleActive) Next("coal battle"); else if (Age > 40) Fail("coal battle did not start"); break;
            case 6: Battle("coal"); break;
            case 7: if (TDFTestDriver.GuideActive && Age > 1.5) { Shot("09_ride_guide"); Next("ride guide"); } else if (Age > 30) Next("no ride guide"); break;
            case 8: Pulse(2); if (!TDFTestDriver.GuideActive) Next("ride guide closed"); else if (Age > 30) Fail("ride guide stuck"); break;
            case 9: if (Age > 22) Shot("10_ride_hud"); if (Age > 24) { WorldShots(); Next("world shots"); } break;   // the ride bar shows once the train is boarded
            case 10: if (TDFTestDriver.BeginBattle("ghost")) Next("ghost battle"); else if (Age > 3) { Log("could not start ghost battle"); step = 12; } break;
            case 11: Battle("ghost"); break;
            case 12: if (Age > 2) { Log("done"); EditorApplication.isPlaying = false; step = 99; phaseStart = EditorApplication.timeSinceStartup; } break;
            // fights only: no opening, each boss in turn
            case 20: if (Age > 5) { if (fightIndex >= fightOrder.Length) { step = 12; phaseStart = EditorApplication.timeSinceStartup; } else if (TDFTestDriver.BeginBattle(fightOrder[fightIndex])) Next(fightOrder[fightIndex] + " battle"); else if (Age > 8) { Log("could not start " + fightOrder[fightIndex]); fightIndex++; phaseStart = EditorApplication.timeSinceStartup; } } break;
            case 21: if (!TDFTestDriver.BattleActive) { Log(fightOrder[fightIndex] + " battle finished"); fightIndex++; step = 20; phaseStart = EditorApplication.timeSinceStartup; } else Battle(fightOrder[fightIndex]); break;
        }
    }

    static void Battle(string id)
    {
        if (!TDFTestDriver.BattleActive) { Next(id + " battle finished"); return; }
        TDFTestDriver.BattleAutoHit();
        string state = TDFTestDriver.BattleState;
        float clock = TDFTestDriver.BattleClock;
        if (state == "intro" && clock > 2.2f) Shot($"04_{id}_intro");
        if (state == "cue") Shot($"05_{id}_cues");
        if (state == "together") Shot($"06_{id}_together");
        if (state == "transform") { if (!shots.Contains($"07_{id}_transform_a")) { Shot($"07_{id}_transform_a"); transformAt = clock; } else if (clock - transformAt > .55f) Shot($"07_{id}_transform_b"); }
        if (state == "outro" && clock - transformAt > 2.6f) Shot($"08_{id}_outro");
        if (Age > 150) Fail(id + " battle too long");
    }
    static float transformAt;

    static void WorldShots()
    {
        foreach (var name in new[] { "Cam01_Hero_Bridge_Lake_Castle", "Cam11_Coaster_BossStops", "Cam13_Coaster_Diamonds_POV",
                                     "Cam19_Boss2_candle", "Cam20_Boss3_ghost", "Cam21_Boss4_giant", "Cam04_SnowForest" })
        {
            var cam = FindByName(name)?.GetComponent<Camera>();
            if (!cam) { Log("no camera " + name); continue; }
            TDFTestDriver.Polish(false);
            Save(RenderCamera(cam, 1600, 900, false), Path.Combine(Out, "world_" + name + "_before.png"));
            TDFTestDriver.Polish(true);
            Save(RenderCamera(cam, 1600, 900, false), Path.Combine(Out, "world_" + name + "_after.png"));
            Log("world " + name);
        }
    }

    static void Fail(string why)
    {
        Log("FAIL " + why);
        EditorApplication.isPlaying = false;
        step = 99;
        phaseStart = EditorApplication.timeSinceStartup;
    }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        PlayerSettings.runInBackground = SessionState.GetBool("TDF.RunInBackgroundWas", false);
        SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", false);
        AssetDatabase.SaveAssets();
        Log("finished");
        if (quitWhenDone) EditorApplication.Exit(0);
    }
}
