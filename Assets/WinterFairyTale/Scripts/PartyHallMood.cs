// Winter Fairy Tale - level 4/5 (castle birthday hall): dark hall -> birthday party lighting (built by WFT_Builder_Levels).
//   mood.SetMood(0f, 0f)   dark at once: the cake is only a dim silhouette with a soft rim, its candle flames are out,
//                          the hall lamp is a low violet glow (the candle friend on the cake top is the only bright thing)
//   mood.SetMood(1f, 3f)   the reveal: everything fades up to the party look over 3 seconds
// Colours are scaled per material (MaterialPropertyBlock per material index), so the shared materials never change.
// 'partyOnly' objects are switched on and 'darkOnly' objects off as the mood passes 0.5.
// Update only calls Tick(Time.deltaTime) so editor tools can step it.
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class PartyHallMood : MonoBehaviour
    {
        [Range(0f, 1f), Tooltip("0 dark hall, 1 birthday party")] public float mood = 0f;
        public float defaultSeconds = 3f;

        [Header("Driven (filled by the builder)")]
        [Tooltip("Cake renderers: dark silhouette (colour x cakeDark)")] public Renderer[] cake;
        [Tooltip("Hall shell and props: dimmed (colour x hallDark)")] public Renderer[] hall;
        public Light hallLight;
        public GameObject[] partyOnly;
        public GameObject[] darkOnly;

        [Header("Dark state")]
        public float cakeDark = 0.10f;
        public float hallDark = 0.2f;
        public Color darkLightColor = new Color(0.62f, 0.50f, 1.0f);
        public float darkLightScale = 0.25f;

        public float Current { get; private set; }

        struct Slot { public Renderer r; public int index; public string prop; public Color c; public float f; public bool isFloat, outInDark; }
        readonly List<Slot> slots = new List<Slot>();
        float target, rate = 1f, lightIntensity;
        Color lightColor;
        MaterialPropertyBlock block;
        bool inited;

        void Awake() { Init(); }

        public void Init()
        {
            if (inited) return;
            inited = true;
            block = new MaterialPropertyBlock();
            Collect(cake, true);
            Collect(hall, false);
            if (hallLight != null) { lightIntensity = hallLight.intensity; lightColor = hallLight.color; }
            target = Current = mood;
            Apply();
        }

        void Collect(Renderer[] rs, bool isCake)
        {
            if (rs == null) return;
            foreach (var r in rs)
            {
                if (r == null) continue;
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i];
                    if (m == null) continue;
                    // CandleFlame: the flames go out; everything else: its base colour is scaled
                    if (m.HasProperty("_Intensity") && m.shader != null && m.shader.name.Contains("CandleFlame"))
                        slots.Add(new Slot { r = r, index = i, prop = "_Intensity", f = m.GetFloat("_Intensity"), isFloat = true, outInDark = isCake });
                    else if (m.HasProperty("_BaseColor"))
                        slots.Add(new Slot { r = r, index = i, prop = "_BaseColor", c = m.GetColor("_BaseColor"), f = isCake ? cakeDark : hallDark });
                }
            }
        }

        /// <summary>Fade to a mood (0 dark .. 1 party); seconds &lt; 0 uses defaultSeconds, 0 jumps.</summary>
        public void SetMood(float m, float seconds = -1f)
        {
            Init();
            target = mood = Mathf.Clamp01(m);
            float s = seconds < 0f ? defaultSeconds : seconds;
            if (s <= 0f) { Current = target; Apply(); }
            else rate = Mathf.Abs(target - Current) / s + 1e-4f;
        }

        void Update() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            if (!inited) Init();
            if (Mathf.Approximately(Current, target)) return;
            Current = Mathf.MoveTowards(Current, target, rate * dt);
            Apply();
        }

        void Apply()
        {
            float k = Current, e = k * k * (3f - 2f * k);
            foreach (var s in slots)
            {
                if (s.r == null) continue;
                s.r.GetPropertyBlock(block, s.index);
                if (s.isFloat)
                {
                    // flames: out in the dark (cake) or dim (hall props), full at the party
                    float lo = s.outInDark ? 0f : 0.3f;
                    block.SetFloat(s.prop, s.f * Mathf.Lerp(lo, 1f, e));
                }
                else
                {
                    Color c = s.c * Mathf.Lerp(s.f, 1f, e); c.a = s.c.a;
                    block.SetColor(s.prop, c);
                }
                s.r.SetPropertyBlock(block, s.index);
            }
            if (hallLight != null)
            {
                hallLight.intensity = lightIntensity * Mathf.Lerp(darkLightScale, 1f, e);
                hallLight.color = Color.Lerp(darkLightColor, lightColor, e);
            }
            bool party = k >= 0.5f;
            if (partyOnly != null) foreach (var g in partyOnly) if (g != null && g.activeSelf != party) g.SetActive(party);
            if (darkOnly != null) foreach (var g in darkOnly) if (g != null && g.activeSelf == party) g.SetActive(!party);
        }
    }
}
