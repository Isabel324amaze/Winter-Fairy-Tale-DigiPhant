// Winter Fairy Tale - level 4 ending: the four candles on the birthday cake (one per fire, built by WFT_Builder_PartyHall),
// lit one by one in ride order coal -> giant -> ghost -> candle. Each flame grows from its wick with a small overshoot
// ("ignite"); unlit flames have scale 0. PartyHallMood still switches the flame objects on with the party look, so a
// candle shows only when the hall is lit AND the candle is lit.
//   candles.LightNext()   light the next candle (returns its fire id, null when all four burn)
//   candles.Light(i)      light candle i (index into 'flames', i.e. the light order)
//   candles.ResetAll()    all out (ride reset)
// Update only calls Tick(Time.deltaTime) so editor tests can step it.
using UnityEngine;

namespace WinterFairyTale
{
    public class CakeCandles : MonoBehaviour
    {
        [Tooltip("Flame objects in the order they are lit (coal, giant, ghost, candle)")] public Transform[] flames = new Transform[0];
        [Tooltip("Fire id of each flame (same order)")] public string[] fires = new string[0];
        [Tooltip("Seconds a flame takes to grow from the wick")] public float growSeconds = 0.55f;

        [SerializeField] Light candleGlow;

        public int LitCount { get; private set; }
        public bool AllLit { get { return flames != null && LitCount >= flames.Length; } }

        float[] age;
        Vector3[] full;
        bool inited;

        void Awake() { Init(); }

        public void Init()
        {
            if (inited) return;
            inited = true;
            if (!candleGlow) candleGlow = GameObject.Find("FireLight_PartyCandle")?.GetComponent<Light>();
            int n = flames != null ? flames.Length : 0;
            age = new float[n]; full = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                age[i] = -1f;
                if (flames[i] != null) { full[i] = flames[i].localScale; flames[i].localScale = Vector3.zero; }
            }
            LitCount = 0;
            if (candleGlow) candleGlow.enabled = false;
        }

        public string LightNext()
        {
            Init();
            for (int i = 0; i < age.Length; i++)
                if (age[i] < 0f) { Light(i); return fires != null && i < fires.Length ? fires[i] : i.ToString(); }
            return null;
        }

        public void Light(int i)
        {
            Init();
            if (i < 0 || i >= age.Length || age[i] >= 0f) return;
            age[i] = 0f;
            LitCount++;
            if (candleGlow) candleGlow.enabled = true;
            Apply(i);
        }

        /// <summary>Every candle burning at once (skipping the ignite), e.g. for a preview picture.</summary>
        public void LightAll()
        {
            Init();
            for (int i = 0; i < age.Length; i++) { if (age[i] < 0f) LitCount++; age[i] = growSeconds; Apply(i); }
            if (candleGlow) candleGlow.enabled = LitCount > 0;
        }

        bool squeezed;
        /// <summary>The team's ending narrows the cake round its axis (CakeParadeAisle.Prepare, x 0.8 in x / z, once): the
        /// flames follow their candles.</summary>
        public void Squeeze(Vector3 centre, float k)
        {
            if (squeezed) return;
            squeezed = true;
            foreach (var f in flames)
            {
                if (f == null) continue;
                Vector3 p = f.position - centre;
                f.position = centre + new Vector3(p.x * k, p.y, p.z * k);
            }
        }

        public void ResetAll()
        {
            Init();
            for (int i = 0; i < age.Length; i++) { age[i] = -1f; Apply(i); }
            LitCount = 0;
            if (candleGlow) candleGlow.enabled = false;
        }

        void Update() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            Init();
            for (int i = 0; i < age.Length; i++)
            {
                if (age[i] < 0f || age[i] >= growSeconds) continue;
                age[i] = Mathf.Min(growSeconds, age[i] + dt);
                Apply(i);
            }
        }

        void Apply(int i)
        {
            if (flames[i] == null) return;
            if (age[i] < 0f) { flames[i].localScale = Vector3.zero; return; }
            float k = Mathf.Clamp01(age[i] / Mathf.Max(0.01f, growSeconds));
            float s = k * (1f + 0.35f * Mathf.Sin(k * Mathf.PI) * (1f - k));   // the team ending's ignite curve
            flames[i].localScale = full[i] * s;
        }
    }
}
