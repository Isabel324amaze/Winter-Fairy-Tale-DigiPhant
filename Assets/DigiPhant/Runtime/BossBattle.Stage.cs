using System;
using System.Collections.Generic;
using System.Linq;
using RoyalRiderModeling;
using UnityEngine;

using UnityEngine.Rendering;
using WinterFairyTale;
using Object = UnityEngine.Object;
namespace DigiPhant
{
internal sealed partial class BossBattle : MonoBehaviour
{
    const int W = 1152, H = 648;
    Vector3 origin = new Vector3(2048, 0, 2048);
    Camera cam;
    Vector3 fightAim, fightLens;
    GameObject[] actors = new GameObject[4];
    Transform[][] bones = new Transform[4][];
    Dictionary<Transform, Quaternion> rest = new();
    Vector3[] feet = new Vector3[4];
    float[] heights = { 1.5f, 1.78f, 2.22f, 2.18f };
    Transform[] trunk;
    Vector3 heading;
    List<GameObject> flames = new(), smoke = new(), drops = new();
    float strength = 1;
    List<GameObject> steam = new();
    Light glow;
    static float S(float x) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(x));
    Vector3 Stage(float x, float z) => origin + new Vector3(-x, 0, -z);
    GameObject Ball(Material m)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        o.transform.SetParent(transform);
        Destroy(o.GetComponent<Collider>());
        o.GetComponent<Renderer>().sharedMaterial = m;
        return o;
    }
    Material Soft(Color tint)
    {
        var tex = Own(new Texture2D(96, 96, TextureFormat.RGBA32, false));
        var c = new Color[96 * 96];
        for (int y = 0; y < 96; y++)
            for (int x = 0; x < 96; x++)
            {
                float rad = new Vector2((x - 47.5f) / 47.5f, (y - 47.5f) / 47.5f).magnitude;
                float n = Mathf.PerlinNoise(x * .058f, y * .058f);
                c[y * 96 + x] = new Color(tint.r, tint.g, tint.b, tint.a * S((1 - rad) * 2.1f) * (.28f + .72f * n));
            }
        tex.SetPixels(c);
        tex.Apply();
        var m = Own(new Material(Resources.Load<Shader>("BossBattle/FabricBackdrop")));
        m.mainTexture = tex;
        return m;
    }
    GameObject Quad(Material m)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Quad);
        o.transform.SetParent(transform);
        Destroy(o.GetComponent<Collider>());
        o.GetComponent<Renderer>().sharedMaterial = m;
        return o;
    }
    Bounds Actual(GameObject o)
    {
        bool first = true;
        Bounds b = default;
        void Point(Vector3 p)
        {
            if (first)
            {
                first = false;
                b = new Bounds(p, Vector3.zero);
            }
            else
                b.Encapsulate(p);
        }
        foreach (var r in o.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r.forceRenderingOff)              // TDF: hidden parts (old ghost body) do not count
                continue;
            if (r is SkinnedMeshRenderer sm)
            {
                var m = new Mesh();
                sm.BakeMesh(m, true);
                foreach (var v in m.vertices)
                    Point(sm.transform.position + sm.transform.rotation * v);
                Destroy(m);
            }
            else
            {
                Point(r.bounds.min);
                Point(r.bounds.max);
            }
        }
        return b;
    }
    readonly Dictionary<string, Transform>[] namedBones = new Dictionary<string, Transform>[4];
    Transform Get(int i, string n) => namedBones[i][n];
    void Turn(Transform b, Vector3 world, float angle)
    {
        b.rotation = Quaternion.AngleAxis(angle, world) * b.rotation;
    }
    // WFT: the boss looks at the middle of the party (the elephant and both giraffes), not at the elephant alone.
    Vector3 PartyMiddle => (feet[1] + feet[2] + feet[3]) / 3f;
    Quaternion bossTurn = Quaternion.identity;
    Vector3 bossSize;
    readonly List<GameObject> appearPuffs = new();

    void Setup()
    {
        bool kitchen = !World && enemy.bossId == "coal" && BuildKitchen();
        heights[0] = enemy.bossId switch { "giant" => 2.35f, "ghost" => 2.05f, "candle" => 1.82f, _ => 1.5f };
        feet[0] = kitchen ? Stage(-.63f, 3.25f) : Stage(-2.75f, 4.48f);
        feet[1] = kitchen ? Stage(.18f, .13f) : Stage(.42f, .1f);
        feet[2] = kitchen ? Stage(1.27f, -1.05f) : Stage(1.31f, -1.53f);
        feet[3] = kitchen ? Stage(-1.14f, -.95f) : Stage(-.51f, -1.53f);
        fightAim = (feet[0] + feet[1] + feet[2] + feet[3]) * .25f + Vector3.up * (kitchen ? 1.10f : 1.51f);
        fightLens = fightAim + (kitchen ? new Vector3(.42f, 1.65f, 4.56f) : new Vector3(-.57f, 2.82f, 9.05f));
        if (World)
        {
            // WFT: the real kitchen: where the boss already stands, the party where cutscene 1 left them (KitchenFight's
            // layout = the L1 marks: P2's giraffe on the camera's right, P3's on its left, as in the players' preview)
            feet[0] = enemy.transform.position;
            for (int i = 1; i < 4; i++) feet[i] = kitchenFx.Foot(i);
            fightLens = kitchenFx.cameraPos;
            fightAim = kitchenFx.cameraTarget;
        }
        var ending = FindAnyObjectByType<EndingSequence>(FindObjectsInactive.Include);
        var elephant = ending.standingElephantPrefab;
        for (int i = 0; i < 4; i++)
        {
            string path = i == 2 ? "CompanionWalks/giraffe3" : "CompanionWalks/giraffe6";
            var source = i == 0 ? enemy.bossForm.gameObject : i == 1 ? elephant : Resources.Load<GameObject>(path);
            var g = actors[i] = Instantiate(source, transform);
            g.SetActive(true);
            if (i == 0 && enemy.bossId == "ghost") GhostRemodel.HideOld(g.transform);   // TDF: spirit girl model
            if (i >= 2)
                Resources.LoadAll<AnimationClip>(path).First(x => !x.name.StartsWith("__")).SampleAnimation(g, 0);
            if (g.TryGetComponent<Animation>(out var player))
                player.enabled = false;
            bones[i] = g.GetComponentsInChildren<Transform>();
            namedBones[i] = new Dictionary<string, Transform>();
            foreach (var bone in bones[i])
                namedBones[i].TryAdd(bone.name, bone);
            // WFT: the boss form's face is its own +Z (it may carry a turn of its own), not the world's +Z
            Vector3 forward = i == 0 ? g.transform.forward : Vector3.back;
            if (i == 0 && World) g.transform.SetPositionAndRotation(enemy.bossForm.position, enemy.bossForm.rotation);
            if (i == 0 && World) forward = enemy.bossForm.forward;
            if (i == 1)
            {
                trunk = Enumerable.Range(1, 7).Select(k => Get(1, "elephant_Trunk" + k + "_bone")).ToArray();
                forward =
                    trunk[0].position - bones[i].First(x => x.name.Contains("Tail") && x.name.EndsWith("_bone")).position;
            }
            var facing = i == 0 ? PartyMiddle - feet[0] : feet[0] - feet[i];   // WFT: the boss faces the whole party
            facing.y = 0;
            if (i == 1 && !kitchen)
                facing = new Vector3(.19f, 0, -1);
            forward.y = 0;
            g.transform.rotation = Quaternion.FromToRotation(forward.normalized, facing.normalized) * g.transform.rotation;
            if (i == 1)
                heading = Vector3.ProjectOnPlane(feet[0] - feet[1], Vector3.up).normalized;
            var box = Actual(g);
            if (World && i == 0)
            {
                // WFT: the boss stays exactly where and as big as it stands in the kitchen (only turned to the party)
                g.transform.localScale = enemy.bossForm.lossyScale;
                g.transform.position = enemy.bossForm.position;
                heights[0] = 1.5f;
            }
            else if (World)
            {
                // WFT: everyone at the size the cutscenes show them: the boss as it stands in the kitchen, the elephant at
                // the ending's scale (cutscene Phanny), the giraffes at their walker scale
                g.transform.localScale = i == 0 ? enemy.bossForm.lossyScale : i == 1 ? Vector3.one * ending.elephantScale
                                                : Vector3.one * kitchenFx.giraffeScale;
                box = Actual(g);
                heights[i] = box.size.y;
            }
            else
                g.transform.localScale *= heights[i] / box.size.y;
            box = Actual(g);
            if (!(World && i == 0))
                g.transform.position += feet[i] - new Vector3(box.center.x, box.min.y, box.center.z);
            if (i == 1)
            {
                var l = Get(1, "elephant_l_Scapula_bone");
                var r = Get(1, "elephant_r_Scapula_bone");
                var offset = (l.position - r.position) * .10f;
                var settle = -facing.normalized * (heights[1] * .035f) - Vector3.up * (heights[1] * .018f);
                l.position += offset + settle;
                r.position += settle - offset;
            }
            foreach (var b in bones[i])
                rest[b] = b.localRotation;
            if (i == 0)
            {
                // WFT: the boss's turn without its facing, so Frame can keep it looking at the party
                var flat = Vector3.ProjectOnPlane(PartyMiddle - feet[0], Vector3.up);
                bossTurn = Quaternion.Inverse(Quaternion.LookRotation(flat.sqrMagnitude > 1e-6f ? flat : Vector3.forward)) * g.transform.rotation;
                bossSize = g.transform.localScale;
                if (World) enemy.bossForm.gameObject.SetActive(false);   // its stand-in fights; the real one stays hidden
            }
        }
        if (World && host is ElephantBoarding boarding && boarding.Standing) boarding.Standing.gameObject.SetActive(false);
        foreach (var g in actors)
            foreach (var sm in g.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                sm.updateWhenOffscreen = true;
                sm.forceMatrixRecalculationPerRender = true;
            }
        if (World)
        {
            // WFT: the game camera itself, on the fight's mark (KitchenFight: Cam30 of the level build)
            cam = worldCam;
            savedFov = cam.fieldOfView;
            savedNear = cam.nearClipPlane;
            cam.fieldOfView = kitchenFx.cameraFov;
            cam.nearClipPlane = .1f;
        }
        else
        {
        cam = new GameObject("Encounter camera").AddComponent<Camera>();
        cam.transform.SetParent(transform);
        cam.targetTexture = screen;
        cam.cullingMask = 1 << 30;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.fieldOfView = kitchen ? 54 : 32;
        cam.nearClipPlane = .08f;
        cam.farClipPlane = 340;
        cam.allowMSAA = true;
        }
        if (World) { }
        else if (kitchen)
            cam.backgroundColor = new Color(.78f, .66f, .76f);
        else if (BuildSet())
        {
            // TDF: real 3D clearing; the scene's gradient sky shows behind it.
            cam.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.80f, .72f, .92f);
        }
        else
        {
            var back = Quad(Own(new Material(Resources.Load<Shader>("BossBattle/FabricBackdrop"))));
            var texBG = Resources.Load<Texture2D>("BossBattle/Clearing");
            back.GetComponent<Renderer>().sharedMaterial.mainTexture = texBG;
            back.transform.SetParent(cam.transform, false);
            back.GetComponent<Renderer>().sharedMaterial.renderQueue = 2501;
            back.transform.localPosition = Vector3.forward * 35;
            float bgHeight = 2 * 35 * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            back.transform.localScale = new Vector3(bgHeight * W / H, bgHeight, 1);
        }
        glow = new GameObject("Firelight").AddComponent<Light>();
        glow.transform.SetParent(transform);
        glow.cullingMask = World ? ~0 : 1 << 30;                      // WFT: lights the real kitchen
        glow.type = LightType.Point;
        glow.color = enemy.bossId == "ghost" ? new Color(1, .55f, .9f) : new Color(1, .37f, .075f);
        glow.range = 5;
        glow.transform.position = feet[0] + Vector3.up * .48f;
        if (!World)                                                   // WFT: the real kitchen keeps its own lights
        {
        var key = new GameObject("Bounce").AddComponent<Light>();
        key.transform.SetParent(transform);
        key.cullingMask = 1 << 30;
        key.type = LightType.Directional;
        key.intensity = .78f;                                         // TDF: stronger warm key (was .52)
        key.color = new Color(1, .86f, .74f);
        key.transform.rotation = Quaternion.Euler(38, 150, 0);
        LightFight();                                                 // TDF: rim light, post-processing, ambient (BossBattle.Set.cs)
        }
        bool dreamy = enemy.bossId == "ghost";                         // TDF: pink star-mist instead of smoke
        var mist = Soft(dreamy ? new Color(.96f, .80f, .96f, .38f) : new Color(.43f, .39f, .52f, .50f));
        var shade = Soft(new Color(.18f, .12f, .30f, .83f));
        for (int i = 0; i < (World ? 0 : 4); i++)                     // WFT: no painted shadows on the real floor
        {
            var sh = Quad(shade);
            sh.transform.rotation = Quaternion.Euler(90, 0, 0);
            sh.transform.position = feet[i] + Vector3.up * .015f;
            sh.transform.localScale = new Vector3(i == 0 ? 2.1f : 1.22f, i == 0 ? 1.7f : .84f, 1);
        }
        var occlusion = Soft(new Color(.16f, .11f, .24f, .87f));
        for (int k = 0; k < (World ? 0 : 4); k++)
        {
            var sh = Quad(shade);
            sh.transform.rotation = Quaternion.Euler(90, -23, 0);
            sh.transform.position = feet[k] + new Vector3(.14f, .017f, -.16f);
            sh.transform.localScale = new Vector3(1.35f, 1.2f, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                var footShadow = Quad(occlusion);
                var foot = feet[k] + Vector3.right * .15f * side;
                if (k >= 2)
                {
                    var hoof = Get(k, side < 0 ? "L Hind hoof" : "R Hind hoof");
                    foot = hoof.position;
                    foot.y = feet[k].y;
                }
                footShadow.transform.position = foot + Vector3.up * .019f;
                footShadow.transform.rotation = Quaternion.Euler(90, 0, 0);
                footShadow.transform.localScale = new Vector3(.47f, .55f, 1);
            }
        }

        // WFT: in the real kitchen the fire is the stove's own (L1_KitchenFX) and the coal imp's embers: no ring of fire piles
        bool storybook = !World && BuildToonFire();                   // TDF: storybook flames (BossBattle.Fire.cs)
        if (World) glow.color = FireColours(enemy.bossId)[1];
        if (!storybook && !World)
            for (int i = 0; i < 11; i++)
            {
                var m = Own(new Material(Resources.Load<Shader>("BossBattle/RisingFire")));
                m.SetFloat("_Seed", 3.61f * i);
                flames.Add(Quad(m));
            }
        var vapor = Soft(new Color(.91f, .92f, .97f, .59f));
        for (int i = 0; i < 24; i++)
            steam.Add(Quad(vapor));
        var puff = storybook || World ? PuffMaterial() : null;
        if (World) puff.SetColor("_BaseColor", new Color(.46f, .42f, .50f));   // WFT: coal soot, not lilac cloud
        for (int i = 0; i < 20; i++)
            smoke.Add(puff ? Puff(puff) : Quad(mist));
        if (World)
            for (int i = 0; i < 14; i++)
                appearPuffs.Add(Puff(puff));                          // WFT: the cloud the coal imp jumps out of
        SetupSpray();
    }
    const float Spray = .77f, Flight = .43f, Pulse = .52f;
    readonly List<MeshCollider> surface = new();
    readonly List<(float time, Vector3 pos)> history = new();
    float Hash(int n)
    {
        uint a = unchecked((uint)n * 747796405u + 2891336453u);
        a = ((a >> ((int)(a >> 28) + 4)) ^ a) * 277803737u;
        return ((a >> 22) ^ a) / 4294967296f;
    }
    Material Droplet(Color tint)
    {
        var m = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", 0);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", 5);
        m.SetInt("_DstBlend", 10);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        m.color = tint;
        m.SetFloat("_Smoothness", .96f);
        return m;
    }
    Mesh streamMesh;
    GameObject stream;
    void BuildStream()
    {
        stream = new GameObject("Breaking water jet");
        stream.transform.SetParent(transform);
        streamMesh = Own(new Mesh());
        streamMesh.MarkDynamic();
        stream.AddComponent<MeshFilter>().sharedMesh = streamMesh;
        stream.AddComponent<MeshRenderer>().sharedMaterial = Droplet(new Color(.50f, .85f, .94f, .66f));
        stream.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }
    readonly Vector3[] jetVertices = new Vector3[42 * 9];
    readonly int[] jetTriangles = new int[41 * 9 * 6];
    void DrawStream(float t, float clock, Vector3 tip, Vector3 impact, Vector3 tangent)
    {
        float lo = Mathf.Max(0, (clock - Pulse) / Flight), hi = Mathf.Min(clock / Flight, .82f + .035f * Mathf.Sin(t * 19));
        stream.SetActive(hi > lo);
        if (hi <= lo)
            return;
        const int rings = 42, sides = 9;
        var vertices = jetVertices;
        var triangles = jetTriangles;
        int index = 0;
        for (int j = 0; j < rings; j++)
        {
            float u = Mathf.Lerp(lo, hi, j / (rings - 1f));
            var from = FromHistory(t - u * Flight, tip);
            float travel = t - u * Flight;
            Vector3 line = Vector3.Lerp(from, impact, u) + Vector3.up * (4 * .66f * u * (1 - u));
            line += tangent * (.016f * Mathf.Sin(travel * 28 + u * 8) * u);
            var forward = (impact - from + Vector3.up * (2.64f * (1 - 2 * u))).normalized;
            var across = Vector3.Cross(forward, Vector3.up).normalized;
            var vertical = Vector3.Cross(across, forward).normalized;
            float endFade = 1 - S((u - .53f) / .32f),
                  pressure = .72f + .22f * Mathf.Sin(travel * 23) + .07f * Mathf.Sin(travel * 43);
            float rad = (.022f + .010f * (1 - u)) * pressure * (.10f + .9f * endFade);
            for (int k = 0; k < sides; k++)
            {
                float a = 2 * Mathf.PI * k / sides;
                float width = rad * (1 + .18f * Mathf.Sin(a * 3 + travel * 19 + u * 17));
                vertices[j * sides + k] = line + width * (across * Mathf.Cos(a) +
                                                          vertical * Mathf.Sin(a) * (.78f + .19f * Mathf.Sin(travel * 15)));
                if (j == rings - 1)
                    continue;
                int l = j * sides + k, n = j * sides + (k + 1) % sides;
                triangles[index++] = l;
                triangles[index++] = n;
                triangles[index++] = l + sides;
                triangles[index++] = n;
                triangles[index++] = n + sides;
                triangles[index++] = l + sides;
            }
        }
        streamMesh.Clear();
        streamMesh.vertices = vertices;
        streamMesh.triangles = triangles;
        streamMesh.RecalculateNormals();
        streamMesh.RecalculateBounds();
    }
    float Breath(int id, float t) => Mathf.Sin(t * (1.51f + id * .09f) + id * 1.88f);
    void Relax(float t, float effort)
    {
        var axis = Vector3.Cross(Vector3.up, heading).normalized;
        float breath = Breath(1, t);
        for (int k = 1; k <= 3; k++)
        {
            var b = Get(1, "elephant_Spine" + k + "_bone");
            Turn(b, heading, .80f * Mathf.Sin(t * 1.13f - .12f * k));
            Turn(b, axis, .53f * breath - .50f * effort);
        }
        Turn(Get(1, "elephant_Neck_bone"), Vector3.up, 2.9f * Mathf.Sin(t * 1.18f - .3f) * (1 - .65f * effort));
        for (int i = 1; i <= 3; i++)
            for (int k = 0; k < 2; k++)
            {
                int sign = k == 0 ? -1 : 1;
                float phase = i * 2.63f + sign * .65f;
                float swing = Mathf.Sin(t * (1.7f + .075f * i) + phase), roll = Mathf.Sin(t * 1.1f + phase);
                if (i == 1)
                {
                    string pre = "elephant_" + (k == 0 ? "l_" : "r_");
                    Turn(Get(i, pre + "Scapula_bone"), axis, 1.25f * swing - .55f * effort);
                    Turn(Get(i, pre + "Humerus_bone"), heading, sign * (2.3f + .9f * roll));
                    Turn(Get(i, pre + "Humerus_bone"), axis, 3.2f * swing);
                    Turn(Get(i, pre + "Radius_bone"), axis, 1.8f * roll);
                    Turn(Get(i, pre + "Ear1_bone"), Vector3.up, sign * 2.3f * roll);
                }
                else
                {
                    string side = k == 0 ? "L " : "R ";
                    Turn(Get(i, side + "Shoulder"), axis, 4 * swing);
                    Turn(Get(i, side + "Forearm"), axis, 2.6f * Mathf.Sin(t * 1.67f + phase - .4f));
                    Turn(Get(i, side + "Ear"), Vector3.up, sign * 3.3f * roll);
                }
            }
        for (int i = 2; i <= 3; i++)
        {
            var b = Get(i, "Body");
            var l = Get(i, "L Thigh");
            var r = Get(i, "R Thigh");
            var lr = l.rotation;
            var rr = r.rotation;
            Turn(b, heading, 1.55f * Mathf.Sin(t * 1.24f + i * 2.7f));
            Turn(b, axis, .92f * Breath(i, t));
            l.rotation = lr;
            r.rotation = rr;
            Turn(Get(i, "Neck Base"), Vector3.up, 2.0f * Mathf.Sin(t * 1.27f + i));
            Turn(Get(i, "Head"), axis, 2.3f * Breath(i, t - .24f));
        }
    }

    void SetupSpray()
    {
        BuildStream();
        var src = actors[0].transform;
        foreach (var mf in src.GetComponentsInChildren<MeshFilter>())
        {
            if (!mf.sharedMesh || mf.name.Contains("Spark") || mf.name.Contains("Star"))
                continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            surface.Add(mc);
        }
        var mats = new[] { Droplet(new Color(.54f, .89f, .99f, .66f)), Droplet(new Color(.76f, .96f, 1, .83f)),
                           Droplet(new Color(.45f, .79f, .91f, .47f)), Droplet(new Color(.95f, .99f, 1, .81f)) };
        for (int j = 0; j < 262; j++)
        {
            var d = Ball(mats[j % 4]);
            d.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            drops.Add(d);
        }
    }
    Vector3 FromHistory(float time, Vector3 fallback)
    {
        for (int i = history.Count - 1; i > 0; i--)
            if (history[i - 1].time <= time)
            {
                var a = history[i - 1];
                var b = history[i];
                return Vector3.Lerp(a.pos, b.pos, Mathf.InverseLerp(a.time, b.time, time));
            }
        return fallback;
    }
    void SprayFrame(float t, float age, Vector3 tip)
    {
        if (history.Count == 0 || t > history[history.Count - 1].time)
            history.Add((t, tip));
        if (history.Count > 48)
            history.RemoveAt(0);
        float clock = age - Spray;
        if (clock < 0 || clock > 1.95f)
        {
            stream.SetActive(false);
            foreach (var o in drops)
                o.SetActive(false);
            return;
        }
        Physics.SyncTransforms();
        Vector3 aim = feet[0] + Vector3.up * (heights[0]*.64f), normal = (tip - aim).normalized, impact = aim + .56f * normal;
        var ray = new Ray(aim + normal * 3, -normal);
        float best = 3f;
        foreach (var c in surface)
            if (c.Raycast(ray, out var hit, best))
            {
                best = hit.distance;
                impact = hit.point + .016f * hit.normal;
                normal = hit.normal;
            }
        var tangent = Vector3.Cross(Vector3.up, normal).normalized;
        var sky = Vector3.Cross(normal, tangent).normalized;
        DrawStream(t, clock, tip, impact, tangent);
        for (int i = 0; i < drops.Count; i++)
        {
            bool outgoing = i < 134;
            var d = drops[i];
            float emission = (Pulse + .19f * (strength - 1)) * Hash(i * 7 + 3);
            float dt = clock - emission - (outgoing ? 0 : Flight);
            float life = outgoing ? Flight : .36f + .34f * Hash(i + 551);
            bool show = dt >= 0 && dt < life;
            d.SetActive(show);
            if (!show)
                continue;
            float u = dt / life;
            Vector3 p, v;
            float r, len;
            if (outgoing)
            {
                if (u < .51f + .26f * Hash(i + 189))
                {
                    d.SetActive(false);
                    continue;
                }
                var from = FromHistory(t - dt, tip);
                var rand = tangent * (Hash(i + 280) - .5f) + sky * (Hash(i + 375) - .5f);
                float spread = S((u - .50f) / .5f) * (.05f + .27f * Hash(i + 666));
                var to = impact + rand * spread;
                float arc = .66f + (u - .50f) * .17f * (Hash(i + 44) - .5f);
                p = Vector3.Lerp(from, to, u) + Vector3.up * (4 * arc * u * (1 - u)) +
                    rand * (.15f * Mathf.Sin(Mathf.PI * u) * u);
                v = (to - from) + Vector3.up * (4 * arc * (1 - 2 * u));
                r = (.014f + .028f * Hash(i + 803)) * (1 + .23f * u);
                len = r * (1.18f + 2.25f * (1 - u)) * (.78f + .48f * Hash(i + 554));
            }
            else
            {
                float angle = 2 * Mathf.PI * Hash(i + 80);
                Vector3 fan = tangent * Mathf.Cos(angle) + sky * Mathf.Sin(angle);
                var vel = normal * (.85f + 1.4f * Hash(i + 97)) + fan * (1.3f + 2.25f * Hash(i + 135)) +
                          Vector3.up * (.55f + .88f * Hash(i + 173));
                p = impact + fan * .04f + vel * dt + Vector3.down * (3.8f * dt * dt);
                v = vel + Vector3.down * (7.6f * dt);
                if (p.y < feet[0].y + .02f)
                {
                    d.SetActive(false);
                    continue;
                }
                r = (.027f + .043f * Hash(i + 201)) * (1 - .60f * u);
                len = r * (1.2f + 1.5f * (1 - u));
            }
            d.transform.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, v.normalized));
            d.transform.localScale = new Vector3(r, len, r);
        }
    }
    void Frame(float t)
    {
        float age = t - shotAt;
        float hp = 1f - impacts / (float)goal;
        float lift = S(age / .57f) * (1 - S((age - 1.36f) / .63f));
        for (int i = 1; i < 4; i++)
            foreach (var b in bones[i])
                if (b)
                    b.localRotation = rest[b];
        Relax(t, lift);
        for (int i = 2; i <= 3; i++)
        {
            float own = t - lastHit[i];
            float amp = own < 1.5f ? 1 : .55f;
            float q = own < 1.5f ? own : Mathf.Max(0, age - .16f);
            float nod = amp * (S(q / .26f) - 1.58f * S((q - .26f) / .4f) + .58f * S((q - .72f) / .56f));
            float fold = amp * S(q / .28f) * (1 - S((q - .48f) / .65f));
            var axis = Vector3.Cross(Vector3.up, (feet[0] - feet[i]).normalized).normalized;
            foreach (string n in new[] { "Neck Base", "Neck Base 2", "Neck Base 3", "Neck Mid", "Neck Mid 2", "Neck Mid 3",
                                         "Neck Upper", "Neck Upper 2", "Neck Upper 3" })
                Turn(Get(i, n), axis, nod * 2.2f + Mathf.Sin(2 * t + i) * .18f);
            Turn(Get(i, "Head"), Vector3.up, (i == 2 ? -1 : 1) * (5 * nod + 2 * Mathf.Sin(t * 2)));
            foreach (string side in new[] { "L ", "R " })
            {
                Turn(Get(i, side + "Shoulder"), axis, fold * -39);
                Turn(Get(i, side + "Ear"), axis, fold * 24);
            }
        }
        var transverse = Vector3.Cross(Vector3.up, heading).normalized;
        var head = Get(1, "elephant_Head_bone");
        float prepare = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / .28f));
        Turn(head, transverse,
             3.6f * prepare - 6.4f * S((age - .14f) / .48f) * (1 - S((age - 1.40f) / .7f)) + 1.05f * Mathf.Sin(t * 1.9f));
        for (int i = 0; i < 6; i++)
        {
            var b = trunk[i];
            float along = i / 5f, delay = .028f * i;
            float rising = S((age - .09f - delay) / (.47f + .08f * along));
            float settling = 1 - S((age - 1.36f - .19f * (strength - 1) - delay) / (.66f + .12f * along));
            float wave = Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - .52f - delay) / .45f));
            float pitch = Mathf.Lerp(-.68f, .76f, along) + along * .22f * wave;
            var direction =
                (heading + Vector3.up * pitch + transverse * (.09f * Mathf.Sin(along * 3.7f + age * 2) * along)).normalized;
            Turn(b, transverse, 2f * prepare * (.4f + along));
            var q = Quaternion.FromToRotation(trunk[i + 1].position - b.position, direction) * b.rotation;
            b.rotation = Quaternion.Slerp(b.rotation, q, rising * settling);
        }
        var tip = trunk[6].position + (trunk[6].position - trunk[5].position).normalized * .022f;
        float impact = Mathf.Sin(Mathf.Max(0, age - Spray - Flight) * 22) *
                       Mathf.Exp(-7 * Mathf.Max(0, age - Spray - Flight)) * (age > Spray + Flight ? 1 : 0);
        // WFT: kept turned to the middle of the party every frame (was: its turn at the start, towards the elephant)
        var party = Vector3.ProjectOnPlane(PartyMiddle - actors[0].transform.position, Vector3.up);
        var look = party.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(party) : Quaternion.identity;
        actors[0].transform.localRotation = look * bossTurn * Quaternion.Euler(impact * 12 + 2 * Mathf.Sin(t * 3),
                                                                             4 * Mathf.Sin(t * 2), impact * 7);
        AppearFrame(t);
        Vector3 target = feet[0] + Vector3.up * (heights[0]*.63f);
        float contact = age - Spray - Flight, quench = contact < 0 ? 0 : Mathf.Exp(-2.5f * contact) * S(contact / .11f);
        glow.intensity = hp * 2.8f * (.86f + .25f * Mathf.PerlinNoise(4, t * 6));
        for (int i = 0; i < flames.Count; i++)
        {
            float a = i * 2.39996f;
            var o = flames[i];
            Vector3 radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            float front = Mathf.Max(0, Vector3.Dot(radial, -heading));
            float f = Mathf.Pow(hp, .64f) * (1 - .80f * quench * front);
            o.SetActive(f > .009f);
            float h = (1.45f + .95f * Hash(i + 11)) * (.79f + .30f * Mathf.PerlinNoise(i * 4, t * 2.7f)) * f;
            if (Vector3.Dot(radial, (cam.transform.position - feet[0]).normalized) > .40f)
                h *= .52f;
            o.transform.position = feet[0] + radial * (.69f + .18f * Hash(i + 30)) + Vector3.up * (h * .48f + .045f);
            o.transform.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, -6 + 4 * Mathf.Sin(t * 2 + i));
            o.transform.localScale = new Vector3((1.04f + .48f * Hash(i + 65)) * (.30f + .70f * f), h, 1);
            o.GetComponent<Renderer>().sharedMaterial.SetFloat("_Clock", t);
        }
        UpdateToonFire(t, hp, quench);
        for (int i = 0; i < smoke.Count; i++)
        {
            var o = smoke[i];
            float u = Mathf.Repeat(t * .32f + i * .181f, 1), a = i * 3.1f;
            o.SetActive(hp > .003f);
            o.transform.position = feet[0] + new Vector3(Mathf.Cos(a) * .62f + .66f * u * u,
                                                         (.85f + 2.15f * u) * (.42f + .58f * hp) * (World ? .62f : 1f), Mathf.Sin(a) * .4f);   // WFT: under the kitchen ceiling
            o.transform.rotation = cam.transform.rotation;
            o.transform.localScale = Vector3.one * hp * (.74f + 1.25f * u) * Mathf.Sin(Mathf.PI * u) * (World ? .45f : 1f);   // WFT: small soot puffs in the room
        }
        for (int i = 0; i < steam.Count; i++)
        {
            var o = steam[i];
            float u = (contact - .026f * i) / .94f;
            o.SetActive(u > 0 && u < 1);
            if (u <= 0 || u >= 1)
                continue;
            var r = Hash(i + 876) - .5f;
            o.transform.position =
                target - heading * .56f +
                new Vector3(.44f * u + r * .9f * u, 1.04f * u + .17f * Mathf.Sin(i), .22f * u * Mathf.Cos(i));
            o.transform.rotation = cam.transform.rotation;
            o.transform.localScale = Vector3.one * (.22f + .73f * u) * Mathf.Sin(Mathf.PI * u);
        }
        SprayFrame(t, age, tip);
        cam.transform.position = fightLens;
        cam.transform.LookAt(fightAim);
        if (World) cam.fieldOfView = kitchenFx.cameraFov;
        AnimateSet(t);
        TransformFrame(t);
    }

    // WFT: the coal imp jumps out of a puff of smoke beside the stove (the story's kitchen talk ends on it)
    void AppearFrame(float t)
    {
        if (!World || !actors[0]) return;
        if (t < .9f && t < transformAt)
        {
            float k = S(t / .45f);
            float pop = k * (1 + .28f * Mathf.Sin(Mathf.Clamp01(t / .7f) * Mathf.PI) * (1 - Mathf.Clamp01((t - .45f) / .45f)));
            actors[0].transform.localScale = bossSize * Mathf.Max(.001f, pop);
            actors[0].transform.position += Vector3.up * (.35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .55f)) - lastHop);
            lastHop = .35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .55f));
        }
        else if (lastHop != 0)
        {
            actors[0].transform.position -= Vector3.up * lastHop;
            lastHop = 0;
            actors[0].transform.localScale = bossSize;
        }
        for (int i = 0; i < appearPuffs.Count; i++)
        {
            float u = Mathf.Clamp01((t - .03f * i) / 1.1f);
            var o = appearPuffs[i];
            o.SetActive(u > 0 && u < 1);
            if (u <= 0 || u >= 1) continue;
            float a = i * 2.39996f;
            o.transform.position = feet[0] + new Vector3(Mathf.Cos(a) * (.25f + .75f * u), .25f + .9f * u + .25f * Mathf.Sin(a * 3), Mathf.Sin(a) * (.25f + .6f * u));
            o.transform.localScale = Vector3.one * (1.6f + 2.2f * u) * Mathf.Sin(Mathf.PI * Mathf.Pow(u, .6f));
        }
    }
    float lastHop;
}
}
