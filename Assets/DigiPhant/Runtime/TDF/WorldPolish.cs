using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using WinterFairyTale;

namespace DigiPhant
{
    // TDF scene polish, added at Play time so the generated scene (rebuilt by WFT_Builder) is never edited:
    //  * set dressing along the coaster: lampposts, lanterns and snow mounds on the ground runs, and at every boss stop
    //    a ring of lantern posts with bunting and gift boxes;
    //  * light: a grading volume on top of the pastel one (a touch more contrast and colour, bloom that picks up the
    //    lanterns), slightly firmer sun shadows. Uses emissive glow only, so the 12 point-light budget is untouched.
    // Press F9 in Play mode to compare with and without.
    internal sealed class WorldPolish : MonoBehaviour
    {
        static readonly string[] Scenes = { "WinterFairyTale_RoyalRider_Modeling", "WinterFairyTale_RoyalRider", "WinterFairyTale_Environment" };
        internal static bool Enabled = true;
        Transform dressing;
        Volume volume;
        Light sun;
        bool cinematic;
        float sunIntensity, sunShadow;
        readonly List<(Transform t, float phase)> lanterns = new();
        Material satinCache;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Subscribe()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
            Install(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || System.Array.IndexOf(Scenes, scene.name) < 0) return;
            foreach (var root in scene.GetRootGameObjects()) if (root.GetComponent<WorldPolish>()) return;
            var host = new GameObject("TDF World Polish");
            SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<WorldPolish>();
        }

        void Start()
        {
            // the team's cinematic lighting (RideLightDirector) grades and drives the sun itself: only dress the set then
            cinematic = FindAnyObjectByType<RideLightDirector>(FindObjectsInactive.Include);
            sun = cinematic ? null : RenderSettings.sun;
            if (sun) { sunIntensity = sun.intensity; sunShadow = sun.shadowStrength; }
            if (!cinematic) BuildVolume();
            dressing = new GameObject("Set dressing").transform;
            dressing.SetParent(transform, false);
            var track = FindAnyObjectByType<CoasterTrack>(FindObjectsInactive.Include);
            if (track)
            {
                BuildProbe();
                Dress(track);
                Destroy(probe);
            }
            Apply();
        }

        void Apply()
        {
            if (dressing) dressing.gameObject.SetActive(Enabled);
            if (volume) volume.enabled = Enabled;
            if (sun)
            {
                sun.intensity = Enabled ? sunIntensity * 1.08f : sunIntensity;
                sun.shadowStrength = Enabled ? Mathf.Min(1, sunShadow + .20f) : sunShadow;
            }
        }

#if UNITY_EDITOR
        internal void TestApply() => Apply();
#endif

        void OnGUI()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.F9) { Enabled = !Enabled; Apply(); e.Use(); }
        }

        void Update()
        {
            if (!Enabled) return;
            float t = Time.time;
            foreach (var (l, phase) in lanterns)
                if (l) l.localScale = Vector3.one * (1 + .12f * Mathf.Sin(t * 1.7f + phase));
        }

        void OnDestroy()
        {
            if (sun) { sun.intensity = sunIntensity; sun.shadowStrength = sunShadow; }
            if (volume && volume.sharedProfile) Destroy(volume.sharedProfile);
        }

        void BuildVolume()
        {
            var go = new GameObject("TDF Grade");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "TDF Grade";
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.35f);      // lanterns (2.4+) bloom, sunlit snow (~1) does not
            bloom.intensity.Override(.85f);
            bloom.scatter.Override(.68f);
            bloom.tint.Override(new Color(1f, .85f, .84f));
            var ca = profile.Add<ColorAdjustments>(true);
            ca.contrast.Override(26f);             // base pastel grade is 16
            ca.saturation.Override(16f);           // base pastel grade is 7
            ca.postExposure.Override(-.10f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(.95f, .93f, 1.06f, -.06f));  // deeper lavender in the shade
            smh.highlights.Override(new Vector4(1.05f, 1.0f, .96f, 0f));  // warmer sunlit snow
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(.28f);
            vig.smoothness.Override(.45f);
            vig.color.Override(new Color(.52f, .42f, .66f));
            volume.sharedProfile = profile;
        }

        // ---------------- dressing ----------------

        Material Satin(Color c)
        {
            var shader = Shader.Find("WinterFairyTale/SoftSatin") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { name = "TDF Satin" };
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Sheen")) m.SetFloat("_Sheen", .45f);
            return m;
        }

        // Ground height comes from private copies of the terrain and plaza meshes on their own layer, removed after
        // dressing, so no game code that casts against scene colliders sees anything new.
        const int ProbeLayer = 31;
        GameObject probe;

        void BuildProbe()
        {
            probe = new GameObject("TDF ground probe");
            probe.transform.SetParent(transform, false);
            foreach (var name in new[] { "Terrain", "PlazaPlatform", "CircleCourtyard" })
            {
                var t = SceneKit.Template(name);
                if (!t) continue;
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                    var g = new GameObject("probe " + mf.name) { layer = ProbeLayer };
                    g.transform.SetParent(probe.transform, false);
                    g.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    g.transform.localScale = mf.transform.lossyScale;
                    g.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
            }
            Physics.SyncTransforms();
        }

        static bool Terrain(Vector3 at, out Vector3 point)
        {
            point = default;
            if (!Physics.Raycast(at + Vector3.up * 60, Vector3.down, out var hit, 160, 1 << ProbeLayer, QueryTriggerInteraction.Ignore))
                return false;
            point = hit.point;
            return true;
        }

        void Dress(CoasterTrack track)
        {
            var warm = SceneKit.Glow(new Color(1f, .80f, .50f), 2.6f);
            var rose = SceneKit.Glow(new Color(1f, .56f, .72f), 2.3f);
            var mint = SceneKit.Glow(new Color(.55f, 1f, .86f), 2.1f);
            var pole = Satin(new Color(.97f, .86f, .78f));
            float L = track.SampledLength;
            var stops = new List<CoasterTrack.Section>();
            foreach (var s in track.sections) if (s.kind == "stop" || !string.IsNullOrEmpty(s.boss)) stops.Add(s);
            bool NearStop(float s) { foreach (var st in stops) if (s > st.start - 14 && s < st.end + 14) return true; return false; }

            // 1. lanterns and lampposts along the ground runs, alternating sides, outside the 9 m tree corridor edge
            int n = 0;
            for (float s = 60; s < L - 90; s += 19f)
            {
                if (NearStop(s)) continue;
                track.Evaluate(s, out var p, out var rot);
                var right = Vector3.ProjectOnPlane(rot * Vector3.right, Vector3.up).normalized;
                int side = (n++ % 2 == 0) ? 1 : -1;
                if (!Terrain(p + right * side * 5.2f, out var g)) continue;
                if (p.y - g.y > 4.5f) continue;                              // track is high up here: skip
                if (p.y < g.y - .5f) continue;                               // WFT: track underground (the mine): skip
                float h = SceneKit.Hash(n * 7);
                if (n % 3 == 0) SceneKit.Clone("Lamppost", dressing, g, h * 360, 1f);
                else Lantern(g, n % 2 == 0 ? warm : rose, pole, 2.2f + .4f * h);
                if (h > .45f) SceneKit.Clone("SnowMound", dressing, g + right * side * 2.3f + rot * Vector3.forward * 3f, h * 360, .55f + .3f * h);
                if (h > .7f) SceneKit.Clone("Pine_Pink", dressing, g + right * side * 3.6f - rot * Vector3.forward * 4f, h * 720, .5f + .2f * h);
            }

            // 2. boss stops: lantern ring with bunting, a pile of gifts and a string of bulbs over the platform
            Color[] gift = { new(.98f, .70f, .78f), new(.70f, .82f, 1f), new(1f, .88f, .62f), new(.80f, .72f, 1f), new(.72f, .94f, .86f) };
            int k = 0;
            foreach (var st in stops)
            {
                k++;
                // The start station (the coal fight) is inside the villa: an outdoor lantern ring, gifts and bulb
                // strings there end up in the kitchen and poke through the walls and roof, so it gets none.
                if (st.kind == "station") continue;
                // WFT: the mine's stop is underground (the ore hall, inside the cave mountain, with no terrain above it): the
                // outdoor ring, gifts and bulb strings would stand in the rock and hang across the claw game, so it gets none.
                track.Evaluate(st.start, out var stopAt, out _);
                if (!Terrain(stopAt, out var above) || above.y > stopAt.y + 1.5f) continue;
                var centre = st.stagePosition;
                if (centre == Vector3.zero) continue;
                if (!Terrain(centre, out var floor)) floor = centre;
                const int posts = 10;
                var tops = new Vector3[posts];
                for (int i = 0; i < posts; i++)
                {
                    float a = (i + .5f) / posts * Mathf.PI * 2;
                    var at = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 7.2f;
                    if (!Terrain(at, out var g)) g = new Vector3(at.x, floor.y, at.z);
                    tops[i] = Lantern(g, i % 3 == 0 ? mint : i % 3 == 1 ? warm : rose, pole, 2.6f);
                }
                for (int i = 0; i < posts; i++)
                {
                    if (i == 0 || i == posts - 1) continue;                     // leave the side that faces the track open
                    Bunting(tops[i] + Vector3.down * .25f, tops[(i + 1) % posts] + Vector3.down * .25f, k * 31 + i);
                }
                for (int i = 0; i < 7; i++)
                {
                    float a = SceneKit.Hash(k * 50 + i) * Mathf.PI * 2, r = 4.6f + 1.4f * SceneKit.Hash(k * 70 + i);
                    var at = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                    if (!Terrain(at, out var g)) g = new Vector3(at.x, floor.y, at.z);
                    Gift(g, .45f + .35f * SceneKit.Hash(k * 90 + i), gift[(k + i) % gift.Length], gift[(k + i + 2) % gift.Length], a * Mathf.Rad2Deg);
                }
                // bulbs strung along both sides of the stopping section
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 prev = default; bool has = false;
                    for (float s = st.start - 4; s <= st.end + 4; s += 1.1f)
                    {
                        track.Evaluate(s, out var p, out var rot);
                        var right = Vector3.ProjectOnPlane(rot * Vector3.right, Vector3.up).normalized;
                        float u = Mathf.InverseLerp(st.start - 4, st.end + 4, s);
                        var b = p + right * side * 2.6f + Vector3.up * (3.6f - 1.1f * Mathf.Sin(Mathf.Repeat(u * 4, 1) * Mathf.PI));
                        Bulb(b, ((int)(s / 1.1f) % 3) switch { 0 => warm, 1 => rose, _ => mint }, .11f);
                        if (has) Wire(prev, b);
                        prev = b; has = true;
                    }
                }
            }
            foreach (var r in dressing.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("Bulb") || r.name.StartsWith("Flag") || r.name.StartsWith("Wire")) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        Vector3 Lantern(Vector3 ground, Material glow, Material pole, float height)
        {
            var root = new GameObject("Lantern").transform;
            root.SetParent(dressing, false);
            root.position = ground;
            var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(stick.GetComponent<Collider>());
            stick.transform.SetParent(root, false);
            stick.transform.localPosition = Vector3.up * height * .5f;
            stick.transform.localScale = new Vector3(.07f, height * .5f, .07f);
            stick.GetComponent<Renderer>().sharedMaterial = pole;
            var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root, false);
            cap.transform.localPosition = Vector3.up * (height + .02f);
            cap.transform.localScale = new Vector3(.2f, .06f, .2f);
            cap.GetComponent<Renderer>().sharedMaterial = pole;
            var bulb = Bulb(ground + Vector3.up * (height - .17f), glow, .26f);
            lanterns.Add((bulb, SceneKit.Hash(lanterns.Count) * 6.28f));
            return ground + Vector3.up * height;
        }

        Transform Bulb(Vector3 at, Material glow, float size)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(b.GetComponent<Collider>());
            b.name = "Bulb";
            b.transform.SetParent(dressing, false);
            b.transform.position = at;
            b.transform.localScale = Vector3.one * size;
            b.GetComponent<Renderer>().sharedMaterial = glow;
            return b.transform;
        }

        Material wire;
        void Wire(Vector3 a, Vector3 b)
        {
            wire ??= Satin(new Color(.45f, .36f, .48f));
            var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(w.GetComponent<Collider>());
            w.name = "Wire";
            w.transform.SetParent(dressing, false);
            w.transform.position = (a + b) * .5f;
            w.transform.up = (b - a).normalized;
            w.transform.localScale = new Vector3(.018f, (b - a).magnitude * .5f, .018f);
            w.GetComponent<Renderer>().sharedMaterial = wire;
        }

        readonly Dictionary<int, Material> flagMats = new();
        void Bunting(Vector3 a, Vector3 b, int seed)
        {
            Wire(a, b);
            Color[] colours = { new(.95f, .55f, .66f), new(1f, .86f, .55f), new(.62f, .78f, 1f), new(.76f, .62f, .96f), new(.64f, .92f, .82f) };
            int flags = Mathf.Max(3, Mathf.RoundToInt((b - a).magnitude / .55f));
            for (int i = 0; i < flags; i++)
            {
                float u = (i + .5f) / flags;
                var p = Vector3.Lerp(a, b, u) + Vector3.down * (.55f * 4 * u * (1 - u));
                int ci = (seed + i) % colours.Length;
                if (!flagMats.TryGetValue(ci, out var m)) flagMats[ci] = m = Satin(colours[ci]);
                var f = new GameObject("Flag", typeof(MeshFilter), typeof(MeshRenderer));
                f.transform.SetParent(dressing, false);
                f.transform.position = p;
                f.transform.rotation = Quaternion.LookRotation(Vector3.Cross(b - a, Vector3.up).normalized, Vector3.up);
                f.GetComponent<MeshFilter>().sharedMesh = Pennant();
                f.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
        }

        static Mesh pennant;
        static Mesh Pennant()
        {
            if (pennant) return pennant;
            pennant = new Mesh { name = "Pennant" };
            // two-sided triangle hanging below the string
            pennant.vertices = new[] { new Vector3(-.17f, 0, 0), new Vector3(.17f, 0, 0), new Vector3(0, -.36f, 0),
                                       new Vector3(-.17f, 0, 0), new Vector3(.17f, 0, 0), new Vector3(0, -.36f, 0) };
            pennant.triangles = new[] { 0, 1, 2, 4, 3, 5 };
            pennant.RecalculateNormals();
            pennant.RecalculateBounds();
            return pennant;
        }

        void Gift(Vector3 ground, float size, Color box, Color ribbon, float yaw)
        {
            var root = new GameObject("Gift").transform;
            root.SetParent(dressing, false);
            root.position = ground;
            root.rotation = Quaternion.Euler(0, yaw, 0);
            var bm = Satin(box); var rm = Satin(ribbon);
            Part(root, PrimitiveType.Cube, new Vector3(0, size * .5f, 0), new Vector3(size, size, size), bm);
            Part(root, PrimitiveType.Cube, new Vector3(0, size * .5f, 0), new Vector3(size * 1.02f, size * 1.02f, size * .16f), rm);
            Part(root, PrimitiveType.Cube, new Vector3(0, size * .5f, 0), new Vector3(size * .16f, size * 1.02f, size * 1.02f), rm);
            Part(root, PrimitiveType.Sphere, new Vector3(-size * .12f, size * 1.05f, 0), new Vector3(size * .3f, size * .16f, size * .2f), rm);
            Part(root, PrimitiveType.Sphere, new Vector3(size * .12f, size * 1.05f, 0), new Vector3(size * .3f, size * .16f, size * .2f), rm);
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }
    }
}
