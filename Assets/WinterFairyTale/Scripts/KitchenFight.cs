// Winter Fairy Tale - level 1 (villa kitchen): turns the water-spray battle's progress into the three separate effects
// (built by WFT_Builder_Levels, on "Zone8_Levels/L1_Kitchen").
//   fight.SetProgress(p)   p = 0 at the start of the fight .. 1 when the coal imp is beaten (e.g. hits / hits needed)
//     stove fire   1 -> 0 over the first 85 % (the cooktop is doused first, it is the closest to the water)
//     soot smoke   a little all the time, a short extra puff while the fire is being doused, gone at the end
//     coal embers  stay bright until a quarter of the fight, then fade to nothing at the end
//   fight.Victory()        everything goes out (call it when the coal imp turns into its friendly form)
//   fight.ResetFight()     back to the start (fire, smoke and embers on)
//   fight.HideCoal() / CoalAppears()   the coal imp's embers off until it jumps out of the smoke (story: the party
//                          talks in the kitchen first, the stove already burning), then on
// The fight layout (where the coal imp, the elephant and the two giraffes stand, and the fight camera) is filled by the
// builder from the L1 marks and Cam30, so the real-kitchen fight (BossBattle), cutscene 1's last shot and cutscene 2's
// first frame all use the same places (WFT_CutsceneRef exports it to markers.json as "kitchenFight").
// The game owns the spray itself; the path it can follow is StagePath "L1_Path_Spray" (trunk -> coal imp).
using UnityEngine;

namespace WinterFairyTale
{
    public class KitchenFight : MonoBehaviour
    {
        public static bool HasBoardingPlatform(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.transform.Find("Zone9_Levels/L1_Kitchen/L1_BoardingSteps")) return true;
            return false;
        }

        public StageFX stoveFire;
        public StageFX smoke;
        public StageFX coalEmbers;
        [Range(0f, 1f)] public float progress;

        [Header("Fight layout (world coordinates, filled by the builder)")]
        public bool hasLayout;
        public Vector3 coalFoot, elephantFoot, giraffeLFoot, giraffeRFoot;
        public Vector3 cameraPos, cameraTarget;
        public float cameraFov = 62f;
        [Tooltip("Walker scale of the giraffes in the cutscenes (CompanionStride): the fight's giraffes stand at this size")] public float giraffeScale = 0.84f;

        /// <summary>The party's feet by fight role: 0 = coal imp, 1 = elephant (P1), 2 = P2's giraffe (giraffe R, on the fight
        /// camera's right), 3 = P3's giraffe (giraffe L, on its left) - the order of the players' mirrored preview.</summary>
        public Vector3 Foot(int i) => i == 0 ? coalFoot : i == 1 ? elephantFoot : i == 2 ? giraffeRFoot : giraffeLFoot;

        public void HideCoal() { if (coalEmbers != null) coalEmbers.SetLevel(0f, 0f); }
        public void CoalAppears(float seconds = 0.4f) { if (coalEmbers != null) coalEmbers.SetLevel(1f, seconds); }

        StageFX coalSmoke;

        public void StartCoalReveal()
        {
            if (!coalSmoke && smoke && smoke.particles)
            {
                // Reuse the kitchen smoke material and soft particle curves. Keep the base of the
                // cloud above the fire so the cooktop and the coal's glowing cracks read through it.
                var plume = Instantiate(smoke.particles, coalFoot + Vector3.up * 1.05f, Quaternion.identity, transform);
                plume.name = "Toasty reveal smoke";
                plume.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = plume.main;
                main.startSize = new ParticleSystem.MinMaxCurve(0.78f, 1.24f);
                main.maxParticles = 80;
                var shape = plume.shape;
                shape.scale = new Vector3(1.3f, 0.18f, 0.65f);
                var velocity = plume.velocityOverLifetime;
                velocity.y = new ParticleSystem.MinMaxCurve(0.24f, 0.45f);
                velocity.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.12f);
                var emission = plume.emission;
                emission.rateOverTime = 11f;
                coalSmoke = plume.gameObject.AddComponent<StageFX>();
                coalSmoke.kind = StageFX.Kind.Smoke;
                coalSmoke.particles = plume;
                plume.Play();
            }
            if (coalSmoke) coalSmoke.Ignite(1f);
            if (smoke) smoke.SetLevel(0.25f, 1f);
        }

        public void SetProgress(float p, float seconds = -1f)
        {
            progress = Mathf.Clamp01(p);
            float fire = 1f - Smooth(0f, 0.85f, progress);
            float puff = Mathf.Sin(Mathf.Clamp01(progress / 0.9f) * Mathf.PI) * 0.45f;
            float sm = Mathf.Clamp01((0.45f * (1f - progress) + puff) * (1f - Smooth(0.9f, 1f, progress)));
            float em = 1f - Smooth(0.25f, 1f, progress);
            if (stoveFire != null) stoveFire.SetLevel(fire, seconds);
            if (smoke != null) smoke.SetLevel(sm, seconds);
            if (coalSmoke) coalSmoke.SetLevel(1f - Smooth(0f, 0.8f, progress), seconds);
            if (coalEmbers != null) coalEmbers.SetLevel(em, seconds);
        }

        public void Victory(float seconds = 1.5f)
        {
            progress = 1f;
            if (stoveFire != null) stoveFire.Extinguish(seconds);
            if (smoke != null) smoke.Extinguish(seconds * 2f);
            if (coalSmoke) coalSmoke.Extinguish(seconds);
            if (coalEmbers != null) coalEmbers.Extinguish(seconds);
        }

        public void ResetFight() { SetProgress(0f, 0f); }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    }
}
