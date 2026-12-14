// Winter Fairy Tale - one fire / smoke / ember effect of the Snow Ridge levels whose strength the game can turn down
// step by step (built by WFT_Builder_Levels). Level 1 has three of them, kept apart on purpose: the stove fire, the soot
// smoke above it and the coal imp's own embers (KitchenFight maps the battle progress onto them).
//   fx.SetLevel(0.4f)          fade to 40 % over fadeSeconds        fx.SetLevel(0.4f, 0f)   jump there now
//   fx.Extinguish()            fade out (the fire goes out, the smoke thins away)   fx.Ignite()   back to full
// What it drives (each optional): flame meshes (scale + flicker, WinterFairyTale/CandleFlame _Intensity), a particle
// system (emission rate; existing puffs live out their lifetime), glow renderers (URP Unlit _BaseColor or soft-particle _Color) and a light.
// Update only calls Tick(Time.deltaTime) so editor tools can step it.
using UnityEngine;

namespace WinterFairyTale
{
    public class StageFX : MonoBehaviour
    {
        public enum Kind { Fire, Smoke, Embers }

        public Kind kind = Kind.Fire;
        [Range(0f, 1f), Tooltip("Target strength (1 = as built)")] public float level = 1f;
        [Tooltip("Seconds SetLevel takes to get there by default")] public float fadeSeconds = 0.8f;

        [Header("Driven parts (filled by the builder)")]
        public Transform[] flames;
        public ParticleSystem particles;
        public Renderer[] glows;
        public Light glowLight;
        [Tooltip("Flicker of the flames / glows (fraction)")] public float flicker = 0.12f;

        /// <summary>Strength right now (0..1), after fading.</summary>
        public float Current { get; private set; } = 1f;
        public bool Out { get { return Current < 0.01f; } }

        Vector3[] flameScale;
        Color[] glowColor;
        string[] glowProp;
        float baseRate = -1f, baseLight, rate, clock;
        MaterialPropertyBlock block;
        bool inited;
        ParticleSystem boundParticles;
        ParticleSystemRenderer smokeRenderer;
        Color smokeTint;
        static readonly int TintProperty = Shader.PropertyToID("_Color");

        void Awake() { Init(); }

        public void Init()
        {
            if (inited) return;
            inited = true;
            block = new MaterialPropertyBlock();
            flameScale = new Vector3[flames != null ? flames.Length : 0];
            for (int i = 0; i < flameScale.Length; i++) if (flames[i] != null) flameScale[i] = flames[i].localScale;
            glowColor = new Color[glows != null ? glows.Length : 0];
            glowProp = new string[glowColor.Length];
            for (int i = 0; i < glowColor.Length; i++)
            {
                var m = glows[i] != null ? glows[i].sharedMaterial : null;
                if (m == null) continue;
                glowProp[i] = m.HasProperty("_BaseColor") ? "_BaseColor" : m.HasProperty("_Color") ? "_Color" : null;   // URP Unlit glow / soft particle halo
                if (glowProp[i] != null) glowColor[i] = m.GetColor(glowProp[i]);
            }
            if (glowLight != null) baseLight = glowLight.intensity;
            Current = level;
            rate = 1f / Mathf.Max(0.05f, fadeSeconds);
            Apply();
        }

        /// <summary>Fade to a strength (0..1); seconds &lt; 0 uses fadeSeconds, 0 jumps.</summary>
        public void SetLevel(float target, float seconds = -1f)
        {
            Init();
            level = Mathf.Clamp01(target);
            float s = seconds < 0f ? fadeSeconds : seconds;
            if (s <= 0f) { Current = level; Apply(); }
            else rate = Mathf.Abs(level - Current) / s + 1e-4f;
        }

        public void Extinguish(float seconds = -1f) { SetLevel(0f, seconds); }
        public void Ignite(float seconds = -1f) { SetLevel(1f, seconds); }

        void Update() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            if (!inited) Init();
            clock += dt;
            Current = Mathf.MoveTowards(Current, level, rate * dt);
            Apply();
        }

        void Apply()
        {
            float k = Current;
            if (flames != null)
                for (int i = 0; i < flames.Length; i++)
                {
                    var f = flames[i];
                    if (f == null) continue;
                    bool on = k > 0.01f;
                    if (f.gameObject.activeSelf != on) f.gameObject.SetActive(on);
                    if (!on) continue;
                    float n = Mathf.PerlinNoise(clock * 3.1f + i * 1.7f, i * 0.37f) - 0.5f;
                    float s = (0.25f + 0.75f * k) * (1f + flicker * 2f * n);
                    f.localScale = new Vector3(flameScale[i].x * (0.55f + 0.45f * k), flameScale[i].y * s, flameScale[i].z * (0.55f + 0.45f * k));
                    var r = f.GetComponent<Renderer>();
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Intensity"))
                    {
                        r.GetPropertyBlock(block);
                        block.SetFloat("_Intensity", r.sharedMaterial.GetFloat("_Intensity") * (0.35f + 0.65f * k));
                        r.SetPropertyBlock(block);
                    }
                }
            if (particles != null)
            {
                var em = particles.emission;
                // The reveal plume receives its ParticleSystem after AddComponent calls Awake.
                if (boundParticles != particles)
                {
                    boundParticles = particles;
                    baseRate = em.rateOverTimeMultiplier;
                    smokeRenderer = kind == Kind.Smoke ? particles.GetComponent<ParticleSystemRenderer>() : null;
                    if (smokeRenderer && smokeRenderer.sharedMaterial && smokeRenderer.sharedMaterial.HasProperty(TintProperty))
                        smokeTint = smokeRenderer.sharedMaterial.GetColor(TintProperty);
                    else
                        smokeRenderer = null;
                }
                em.rateOverTimeMultiplier = baseRate * k;
                if (smokeRenderer)
                {
                    var tint = smokeTint;
                    tint.a *= k;
                    smokeRenderer.GetPropertyBlock(block);
                    block.SetColor(TintProperty, tint);
                    smokeRenderer.SetPropertyBlock(block);
                }
            }
            if (glows != null)
                for (int i = 0; i < glows.Length; i++)
                {
                    var r = glows[i];
                    if (r == null || glowProp[i] == null) continue;
                    float n = 1f + flicker * 2f * (Mathf.PerlinNoise(clock * 2.3f + i * 0.9f, 3.3f + i) - 0.5f);
                    bool on = k > 0.01f;
                    if (r.enabled != on) r.enabled = on;
                    r.GetPropertyBlock(block);
                    Color c = glowColor[i] * (k * n); c.a = glowColor[i].a;
                    block.SetColor(glowProp[i], c);
                    r.SetPropertyBlock(block);
                }
            if (glowLight != null) glowLight.intensity = baseLight * k;
        }
    }
}
