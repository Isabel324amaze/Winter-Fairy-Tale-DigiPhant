using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using WinterFairyTale;

namespace DigiPhant
{
    // TDF: the new rigged friend models from the team repo (xintongli-0201/WinterFairyTale, main):
    //   coal    Little Coal (tall)   ExternalModels/XiaoMeiQiu.fbx, Team-Handoff/CoalFriend
    //   candle  candle companion        ExternalModels/CandleFriend.fbx, BlenderModels/CandleFriend
    //   ghost   ghost companion        BlenderModels/GhostFriend/GhostFriend.fbx
    // set up by Tools > TDF > Set Up Friends (TDF_Friends.cs) as prefabs in Resources/Friends with legacy clips
    // Sit / Idle / Walk. The generated friendly forms stay in the boss prefabs (other scripts measure and animate
    // their parts), but their parts are switched off and the rigged model sits in the friendly form instead, the way
    // the team's builder places it: origin on the seat point, facing forward, playing Sit with its paws on the lap
    // bar (the team turns it 180 degrees because it bakes the axis conversion; this import does not). The walkers (CompanionStride: boarding, station walk, ending parade, disembark) use
    // the same models with their Walk clip. The giant's friend has no new model and is unchanged.
    public static class FriendRemodel
    {
        public sealed class Spec
        {
            public string id, prefab;
            public float seatScale;     // scale in the friendly form (team builder: CoalRigScale 0.30, candle / ghost 1)
            public float walkScale;     // scale under a walker so it stands as tall as the old walker model did
        }

        public const string ModelName = "Friend model (TDF)";

        // prefab names differ from the FBX names: Resources.Load would return the FBX for a shared path
        // walkScale = old CompanionWalks height / new model height (Blender, standing): coal 1.22 / 2.65,
        // candle 1.35 / 0.94, ghost 1.33 / 1.16
        static readonly Spec[] Specs =
        {
            new() { id = "coal", prefab = "Friends/XiaoMeiQiu/XiaoMeiQiu (TDF)", seatScale = .30f, walkScale = .46f },
            new() { id = "candle", prefab = "Friends/CandleFriend/CandleFriend (TDF)", seatScale = 1f, walkScale = 1.43f },
            new() { id = "ghost", prefab = "Friends/GhostFriend/GhostFriend (TDF)", seatScale = 1f, walkScale = 1.15f },
        };

        static readonly Dictionary<Transform, Vector3> seatedScale = new();

        public static Spec For(string id)
        {
            foreach (var s in Specs) if (s.id == id) return s;
            return null;
        }

        /// <summary>The set-up prefab for a boss's friend, or null (no new model, or Set Up Friends not run).</summary>
        public static GameObject Prefab(string id)
        {
            var s = For(id);
            return s == null ? null : Resources.Load<GameObject>(s.prefab);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Subscribe()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            OnScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnScene(Scene scene, LoadSceneMode mode)
        {
            seatedScale.Clear();
            foreach (var boss in Object.FindObjectsByType<BossActor>(FindObjectsInactive.Include))
                if (boss.cuteForm) Apply(boss.cuteForm, boss.bossId);
        }

        /// <summary>Puts the rigged friend into a friendly form (idempotent). False if there is no model for this boss.</summary>
        public static bool Apply(Transform cuteForm, string id)
        {
            var spec = For(id);
            if (!cuteForm || spec == null) return false;
            var model = cuteForm.Find(ModelName);
            if (!model)
            {
                var prefab = Resources.Load<GameObject>(spec.prefab);
                if (!prefab) return false;
                var go = Object.Instantiate(prefab, cuteForm, false);
                go.name = ModelName;
                go.SetActive(true);
                model = go.transform;
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.identity;   // imported legacy without baked axes it faces +Z, like the seat
                model.localScale = Vector3.one * spec.seatScale;
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = cuteForm.gameObject.layer;
            }
            foreach (Transform part in cuteForm)
                if (part != model && part.gameObject.activeSelf) part.gameObject.SetActive(false);
            if (!seatedScale.ContainsKey(cuteForm)) seatedScale[cuteForm] = cuteForm.localScale;
            Sit(model.gameObject);
            return true;
        }

        static void Sit(GameObject model)
        {
            var anim = model.GetComponent<Animation>();
            var sit = anim ? anim.GetClip("Sit") : null;
            if (!sit) return;
            if (Application.isPlaying) { anim.clip = sit; anim.Play("Sit"); }
            else sit.SampleAnimation(model, 0);
        }

        /// <summary>Whether a friendly form shows a rigged friend.</summary>
        public static bool Remodelled(Transform cuteForm) => cuteForm && cuteForm.Find(ModelName);

        /// <summary>The friendly form's scale in the seat: as authored when it shows a rigged friend (sized for the
        /// seat by the team's rig), otherwise the old value.</summary>
        public static Vector3 SeatScale(Transform cuteForm, Vector3 old) =>
            Remodelled(cuteForm) && seatedScale.TryGetValue(cuteForm, out var s) ? s : old;
    }
}
