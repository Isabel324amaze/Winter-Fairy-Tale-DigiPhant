// Winter Fairy Tale - makes a point light breathe like firelight (boss fires, the finale candles).
// Smooth noise on the intensity; an optional BossActor makes the fire flare while the boss taunts the train.
// The generator adds it next to the light; there is nothing to set up by hand.
using UnityEngine;

namespace WinterFairyTale
{
    public class FireFlicker : MonoBehaviour
    {
        [Tooltip("Light to animate (defaults to the Light on this object)")] public Light target;
        [Tooltip("Share of the intensity that flickers (0.25 = between 75 % and 125 %)")] [Range(0f, 0.9f)] public float amount = 0.25f;
        [Tooltip("Flicker speed (noise cycles per second)")] public float speed = 6f;
        [Tooltip("Optional: the boss this fire belongs to (the light flares while it taunts)")] public BossActor boss;
        [Tooltip("Intensity multiplier while the boss taunts")] public float tauntBoost = 1.5f;

        float baseIntensity, seed, boost = 1f, clock;
        bool cached;

        void OnEnable() { Init(); }

        /// <summary>Remember the light's authored intensity (OnEnable does this in play mode).</summary>
        public void Init()
        {
            if (cached) return;
            if (target == null) target = GetComponent<Light>();
            if (target == null) return;
            baseIntensity = target.intensity;
            Vector3 p = transform.position;
            seed = Mathf.Repeat(p.x * 0.37f + p.z * 0.71f, 100f);      // every fire flickers on its own
            cached = true;
        }

        void Update() { Tick(Time.deltaTime); }

        /// <summary>Advance the flicker by dt seconds (Update calls this every frame).</summary>
        public void Tick(float dt)
        {
            Init();
            if (!cached) return;
            clock += dt;
            float want = boss != null && boss.state == BossActor.State.Taunt ? tauntBoost : 1f;
            boost = Mathf.MoveTowards(boost, want, dt * 1.5f);
            float n = Mathf.PerlinNoise(clock * speed, seed) * 2f - 1f;                   // slow breathing
            float f = Mathf.PerlinNoise(clock * speed * 3.1f, seed + 17.3f) * 2f - 1f;    // quick flutter on top
            target.intensity = baseIntensity * boost * Mathf.Max(0f, 1f + amount * (0.7f * n + 0.3f * f));
        }

        void OnDisable() { if (cached && target != null) target.intensity = baseIntensity; }
    }
}
