using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using WinterFairyTale;

namespace DigiPhant
{
    // TDF: a light touch of depth of field, like a real lens.
    //  - riding: only the far distance (castle, mountains, far forest) goes a little soft; the train and the track stay sharp
    //  - in front of a boss (station stop or battle): the boss stays sharp and only what stands behind it softens
    // Only things behind the subject ever blur (Gaussian far blur), so riders and the boss are never smeared.
    // Follows the TDF look switch (F9, WorldPolish.Enabled). New file, nothing else in the project is changed.
    public sealed class LensDepth : MonoBehaviour
    {
        /// <summary>Tests can set this to compare the picture with and without the lens.</summary>
        public static bool Suppressed;

        // riding: far distance only
        const float RideStart = 110f, RideEnd = 420f, RideRadius = .55f;
        // boss in view: soft from a few metres behind the boss
        const float BossRadius = .75f;

        static LensDepth instance;
        Volume volume;
        DepthOfField dof;
        DigiPhantLocomotion loco;
        float start = RideStart, end = RideEnd, radius = RideRadius;
        float nextSearch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Subscribe()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (instance || mode != LoadSceneMode.Single) return;
            if (scene.name != "DigiPhant" && scene.name != "WinterFairyTale_RoyalRider" &&
                scene.name != "WinterFairyTale_Environment" && scene.name != "WinterFairyTale_RoyalRider_Modeling") return;
            var go = new GameObject("TDF Lens Depth");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LensDepth>();
        }

        void Awake()
        {
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 25;                       // above the TDF grade (20); it only adds depth of field
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "TDF Lens Depth";
            dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.highQualitySampling.Override(true);
            dof.gaussianStart.Override(start);
            dof.gaussianEnd.Override(end);
            dof.gaussianMaxRadius.Override(radius);
            volume.sharedProfile = profile;
        }

        void OnDestroy()
        {
            if (volume && volume.sharedProfile) Destroy(volume.sharedProfile);
            if (instance == this) instance = null;
        }

        void LateUpdate()
        {
            volume.enabled = WorldPolish.Enabled && !Suppressed;
            if (!volume.enabled) return;

            float wantStart = RideStart, wantEnd = RideEnd, wantRadius = RideRadius;
            if (FindSubject(out float distance, out float size))
            {
                wantStart = distance + size + Mathf.Max(3f, distance * .4f);
                wantEnd = wantStart + Mathf.Max(25f, distance * 2f);
                wantRadius = BossRadius;
            }
            // ease between the riding look and the boss look instead of snapping (about half a second)
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 5f);
            start = Mathf.Lerp(start, wantStart, k);
            end = Mathf.Lerp(end, wantEnd, k);
            radius = Mathf.Lerp(radius, wantRadius, k);
            dof.gaussianStart.Override(start);
            dof.gaussianEnd.Override(Mathf.Max(end, start + 1f));
            dof.gaussianMaxRadius.Override(radius);
        }

        /// <summary>The boss the player is looking at: distance from the camera and the boss's half width.</summary>
        bool FindSubject(out float distance, out float size)
        {
            distance = size = 0f;
            var battle = BossBattle.Active;
            if (battle)
                return battle.LensCamera && battle.LensSubject && Measure(battle.LensCamera, battle.LensSubject, out distance, out size);

            if (!loco && Time.unscaledTime > nextSearch) { nextSearch = Time.unscaledTime + 2f; loco = FindAnyObjectByType<DigiPhantLocomotion>(); }
            if (!loco || !loco.Shop || !loco.Shop.HandlingStop || !loco.followCamera) return false;
            float best = float.MaxValue; bool found = false;
            foreach (var boss in FindObjectsByType<BossActor>(FindObjectsSortMode.None))
            {
                if (!boss.isActiveAndEnabled || !boss.bossForm || !boss.bossForm.gameObject.activeInHierarchy) continue;
                if (!Measure(loco.followCamera, boss.bossForm, out float d, out float s)) continue;
                if (d < best) { best = d; distance = d; size = s; found = true; }
            }
            return found;
        }

        static bool Measure(Camera cam, Transform subject, out float distance, out float size)
        {
            distance = size = 0f;
            bool any = false; Bounds b = default;
            foreach (var r in subject.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.forceRenderingOff || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return false;
            Vector3 vp = cam.WorldToViewportPoint(b.center);
            if (vp.z < 1f || vp.z > 70f || vp.x < .05f || vp.x > .95f || vp.y < -.1f || vp.y > 1.1f) return false;
            distance = vp.z;
            size = Mathf.Max(b.extents.x, b.extents.z);
            return true;
        }
    }

    // What the lens needs from a running fight: its camera and its copy of the boss.
    internal sealed partial class BossBattle
    {
        internal Camera LensCamera => cam;
        internal Transform LensSubject => actors[0] ? actors[0].transform : null;
    }
}
