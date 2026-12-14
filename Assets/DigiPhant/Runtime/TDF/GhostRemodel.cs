using UnityEngine;
using UnityEngine.SceneManagement;
using WinterFairyTale;

namespace DigiPhant
{
    // TDF: the ghost boss's big form uses the new spirit girl model (jchen60-bot/carl, character/spirit_girl_rigged.glb,
    // converted to Resources/SpiritGirl). The generated ghost keeps its veils and part transforms (GhostDefeat and
    // StationBossApproach animate and measure them); its body, head, hair, limbs and purple ghost fire stop drawing,
    // and the spirit girl rides on the "Float" part so she bobs and drifts with the old motion. Instead of the fire
    // she trails pastel stardust (DreamMotes). The friend form is unchanged.
    internal static class GhostRemodel
    {
        const string Prefab = "SpiritGirl/SpiritGirl";
        const string ModelName = "Spirit girl (TDF)";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Subscribe()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            OnScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnScene(Scene scene, LoadSceneMode mode)
        {
            foreach (var boss in Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include))
                if (boss.bossId == "ghost" && boss.bossForm) Apply(boss.bossForm);
        }

        // effects never count towards the body size
        static bool KeepsDrawing(Transform t) =>
            t.name.StartsWith("Fire") || t.name.StartsWith("Veil") || t.name.StartsWith("Spark");
        // what still draws from the old ghost: only the ribbons and sparkles (the purple fire is replaced by stardust)
        static bool StillShown(Transform t) => t.name.StartsWith("Veil") || t.name.StartsWith("Spark");

        static bool InGirl(Transform t)
        {
            for (; t; t = t.parent) if (t.name == ModelName) return true;
            return false;
        }

        /// <summary>Stops the generated body from drawing; bounds and transforms stay as they were.</summary>
        internal static void HideOld(Transform bossForm)
        {
            foreach (var r in bossForm.GetComponentsInChildren<Renderer>(true))
            {
                if (InGirl(r.transform) || StillShown(r.transform)) continue;
                r.forceRenderingOff = true;
            }
        }

        /// <summary>Puts the spirit girl into a ghost big form (idempotent). Returns false if the model is missing.</summary>
        internal static string LastReport = "";
        // Her height as a share of the old body measure (head top to the trailing leg tips, about 3.8 m).
        internal static float SizeFactor = .9f;    // same head-to-feet height as the old figure (TDF_Renders/ghost_test_*.png)

        internal static bool Apply(Transform bossForm)
        {
            if (!bossForm) return false;
            var existing = bossForm.Find("Float/" + ModelName) ?? bossForm.Find(ModelName);
            if (existing) { HideOld(bossForm); return true; }
            var prefab = Resources.Load<GameObject>(Prefab);
            var floating = bossForm.Find("Float");
            if (!prefab || !floating) return false;

            // size and place her like the old figure: match its body (head to feet; not the big hair cloud, fire or
            // veils, which made her far too tall), standing on the old body's lowest point
            Bounds old = default;
            bool any = false;
            foreach (var r in floating.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (KeepsDrawing(r.transform) || r.name.StartsWith("Hair") || r.name.StartsWith("Bun")) continue;
                bool inHair = false;
                for (var p = r.transform; p && p != floating; p = p.parent) if (p.name.StartsWith("Hair")) { inHair = true; break; }
                if (inHair) continue;
                if (!any) { old = r.bounds; any = true; } else old.Encapsulate(r.bounds);
            }
            var girl = Object.Instantiate(prefab, floating);
            girl.name = ModelName;
            girl.SetActive(true);
            girl.transform.localPosition = Vector3.zero;
            girl.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(bossForm.forward, Vector3.up), Vector3.up);
            var bounds = Measure(girl);
            if (any && bounds.size.y > .01f)
            {
                girl.transform.localScale *= old.size.y * SizeFactor / bounds.size.y;
                bounds = Measure(girl);
                girl.transform.position += new Vector3(old.center.x - bounds.center.x, old.min.y - bounds.min.y, old.center.z - bounds.center.z);
                LastReport = $"old body {old.size} girl {Measure(girl).size}";
            }
            DreamMotes.Attach(girl.transform);
            foreach (var t in girl.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = bossForm.gameObject.layer;
            HideOld(bossForm);
            return true;
        }

        static Bounds Measure(GameObject g)
        {
            var rs = g.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var b = new Bounds(g.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in rs)
            {
                var m = new Mesh();
                r.BakeMesh(m, false);                          // useScale:false keeps the scale in the vertices
                foreach (var v in m.vertices)
                {
                    var p = r.transform.position + r.transform.rotation * v;
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
                if (Application.isPlaying) Object.Destroy(m); else Object.DestroyImmediate(m);
            }
            return b;
        }
    }
}

namespace DigiPhant
{
    // Pastel stardust around the spirit girl: small glowing motes that spiral up from her feet, twinkle and fade
    // near her waist, plus a slow ring of larger glints. Procedural (no particle system or lights), in her local
    // space, so it follows her through the station, the fight and the defeat.
    internal sealed class DreamMotes : MonoBehaviour
    {
        struct Mote { public Transform t; public float angle, radius, speed, phase, size, rise; public bool ring; }
        Mote[] motes;
        float height;

        internal static void Attach(Transform girl)
        {
            if (girl.Find("Dream motes")) return;
            var root = new GameObject("Dream motes").transform;
            root.SetParent(girl, false);
            var dream = root.gameObject.AddComponent<DreamMotes>();
            dream.Build(root);
        }

        void Build(Transform root)
        {
            // model space: she is about 1.62 units tall, feet at 0, facing +Z
            height = 1.62f;
            Color[] colours = { new(1f, .70f, .90f), new(.80f, .70f, 1f), new(.68f, 1f, .90f), new(1f, .90f, .62f), new(.75f, .88f, 1f) };
            var mats = new Material[colours.Length];
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            for (int i = 0; i < mats.Length; i++)
            {
                mats[i] = new Material(shader) { name = "Dream mote" };
                var c = colours[i] * 2.6f; c.a = 1;
                mats[i].SetColor("_BaseColor", c);
            }
            const int dust = 60, glints = 12;
            motes = new Mote[dust + glints];
            for (int i = 0; i < motes.Length; i++)
            {
                bool ring = i >= dust;
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                if (Application.isPlaying) Destroy(g.GetComponent<Collider>()); else DestroyImmediate(g.GetComponent<Collider>());
                g.name = "Mote";
                g.transform.SetParent(root, false);
                var r = g.GetComponent<MeshRenderer>();
                r.sharedMaterial = mats[i % mats.Length];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                float h = SceneKit.Hash(i * 13 + 5);
                motes[i] = new Mote
                {
                    t = g.transform, ring = ring,
                    angle = SceneKit.Hash(i * 7 + 1) * Mathf.PI * 2,
                    radius = ring ? .42f + .08f * h : .10f + .30f * h,
                    speed = (ring ? .35f : .55f + .5f * h) * (i % 2 == 0 ? 1 : -1),
                    phase = SceneKit.Hash(i * 31 + 3),
                    size = ring ? .055f + .02f * h : .026f + .03f * SceneKit.Hash(i * 17 + 9),
                    rise = ring ? 0 : .10f + .10f * h,
                };
            }
            Animate(0);
        }

        void Update() => Animate(Application.isPlaying ? Time.time : 0);

        void Animate(float time)
        {
            if (motes == null) return;
            foreach (var m in motes)
            {
                if (!m.t) continue;
                float a = m.angle + time * m.speed;
                float y, fade;
                if (m.ring)
                {
                    // a slow halo of glints round her hips that gently bobs
                    y = height * (.48f + .05f * Mathf.Sin(time * .8f + m.phase * 6.28f));
                    fade = .65f + .35f * Mathf.Sin(time * 2.2f + m.phase * 6.28f);
                }
                else
                {
                    // stardust: spirals up from the feet, widest at the bottom, fading out by the waist
                    float u = Mathf.Repeat(m.phase + time * m.rise, 1);
                    y = height * .62f * u;
                    a += u * 2.2f;
                    fade = Mathf.Sin(Mathf.PI * u) * (.6f + .4f * Mathf.Sin(time * 5f + m.phase * 20));
                }
                float radius = m.ring ? m.radius : m.radius * (1.15f - .5f * (y / height));
                m.t.localPosition = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius * .8f);
                m.t.localScale = Vector3.one * m.size * Mathf.Max(0, fade);
            }
        }
    }
}
