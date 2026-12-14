#if UNITY_EDITOR
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    // Editor-only hooks for Assets/DigiPhant/Editor/TDF_Tools.cs: drive the start screen, the story card, the film
    // and the fights with simulated gestures so screenshots can be taken without a camera. Not compiled into builds.
    public static class TDFTestDriver
    {
        public static bool GuideActive => GestureGuide.Active;
        public static bool StoryActive => StoryCard.Active;
        public static bool BattleActive => BossBattle.Active;
        public static float BattleClock => BossBattle.Active ? BossBattle.Active.TestClock : -1;
        public static string BattleState => BossBattle.Active ? BossBattle.Active.TestState : "none";

        /// <summary>Simulates all three players holding OK (any non-zero value) or lowering their hands (0).</summary>
        public static void Gesture(int guideMask)
        {
            float now = Time.realtimeSinceStartup;
            int ok = guideMask != 0 ? 7 : 0;
            if (GestureGuide.Active) GestureGuide.Observe(ok, now, 7, 7);
            if (StoryCard.Active) StoryCard.Observe(ok, now, 7);
        }

        public static bool SkipFilm()
        {
            var opening = Object.FindAnyObjectByType<ElephantOpening>();
            if (!opening) return false;
            opening.SkipFilmForTest();
            return true;
        }

        public static void BattleAutoHit() { if (BossBattle.Active) BossBattle.Active.TestAutoHit(); }

        public static bool BeginBattle(string bossId)
        {
            foreach (var boss in Object.FindObjectsByType<BossActor>(FindObjectsInactive.Exclude))
            {
                if (boss.bossId != bossId || boss.IsDefeated) continue;
                BossBattle.TestBegin(boss, boss);
                return BossBattle.Active;
            }
            return false;
        }

        public static bool RemodelGhost(Transform bossForm) => GhostRemodel.Apply(bossForm);
        public static string RemodelReport => GhostRemodel.LastReport;
        public static float GhostSize { get => GhostRemodel.SizeFactor; set => GhostRemodel.SizeFactor = value; }

        public static void Polish(bool on)
        {
            WorldPolish.Enabled = on;
            var w = Object.FindAnyObjectByType<WorldPolish>();
            if (w) w.TestApply();
        }
    }
}
#endif
