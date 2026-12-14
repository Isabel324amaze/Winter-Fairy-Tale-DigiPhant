// Winter Fairy Tale - skeletal animation for a boss form or friendly form that is a rigged model
// (the coal boss's friendly form Little Coal, which loops its "Sit" clip in the coaster seat).
// BossActor calls Pose(time, taunt) from ApplyMotions and Hit() from Hit():
//   play mode    the Animator plays the clips itself (if a taunt / hit clip is set: bool "Taunt", trigger "Hit")
//   edit mode    the editor's previews and ride-test step BossActor.Tick by hand, where no Animator runs, so the
//                idle (or taunt) clip is sampled at the boss's own clock instead
using UnityEngine;

namespace WinterFairyTale
{
    public class BossRig : MonoBehaviour
    {
        public Animator animator;
        [Tooltip("looping clip shown by default (the friendly form: Sit)")] public AnimationClip idle;
        [Tooltip("optional: looping clip while the train is at the station (Animator bool \"Taunt\")")] public AnimationClip taunt;
        [Tooltip("optional: hit reaction (Animator trigger \"Hit\")")] public AnimationClip hit;
        [Tooltip("optional: walk cycle (not used by the ride yet)")] public AnimationClip walk;

        static readonly int TauntId = Animator.StringToHash("Taunt"), HitId = Animator.StringToHash("Hit");

        bool Live { get { return Application.isPlaying && animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null; } }

        /// <summary>Show the idle (or taunt) animation; time = the boss's animation clock, used outside play mode.</summary>
        public void Pose(float time, bool tauntOn)
        {
            if (animator == null) return;
            if (Live) { if (taunt != null) animator.SetBool(TauntId, tauntOn); return; }
            var clip = tauntOn && taunt != null ? taunt : idle;
            if (clip != null) clip.SampleAnimation(animator.gameObject, Mathf.Repeat(time, clip.length));
        }

        /// <summary>Play the hit reaction (play mode, only when a hit clip is set).</summary>
        public void Hit()
        {
            if (Live && hit != null) animator.SetTrigger(HitId);
        }
    }
}
