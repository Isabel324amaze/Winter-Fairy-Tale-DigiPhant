// Winter Fairy Tale - batch-mode entry points (no editor window): the story build on the Snow Ridge map, Pastel look.
//   Unity -batchmode -projectPath . -executeMethod WinterFairyTale.EditorTools.WFT_Builder.BatchBuildStory [-wftPreviews] -quit -logFile <log>
// The scene choice is set for this process only (the Snow Ridge EditorPrefs value, shared by every project on the
// machine, is not written), so a Unity editor open on another copy of the project keeps its own choice.
using System;
using UnityEditor;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        public static void BatchBuildStory()
        {
            snowRidgeCache = true;
            bool previews = Array.IndexOf(Environment.GetCommandLineArgs(), "-wftPreviews") >= 0;
            if (!PastelLook) Log("  WARN batch: look is " + Look + " (the team builds Pastel only)");
            BuildAll(previews);
        }

        /// <summary>The simulated ride (ride-test) on the Snow Ridge scene: WFT_PLAYTEST_LOG.txt.</summary>
        public static void BatchRideTestStory()
        {
            snowRidgeCache = true;
            RunRideTest();
        }

        public static void BatchPreviewsStory()
        {
            snowRidgeCache = true;
            CaptureOnly();
        }
    }
}
