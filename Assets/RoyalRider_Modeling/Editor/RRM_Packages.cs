// Installs Timeline + Cinemachine through Unity's Package Manager (versions chosen by Unity for this editor).
// This edits Packages/manifest.json and packages-lock.json, which came with the teammates' handoff:
// the change is documented in Team-Handoff/CutsceneSetup/README.md so everyone can apply the same two lines.
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;

namespace RoyalRiderModeling.EditorTools
{
    public static partial class RRM_Tools
    {
        static AddAndRemoveRequest pkgRequest;
        static string PkgLogPath => System.IO.Path.Combine(ProjectDir, "RRM_PACKAGES_LOG.txt");

        static void InstallCutscenePackages()
        {
            pkgRequest = Client.AddAndRemove(new[] { "com.unity.timeline", "com.unity.cinemachine" }, null);
            EditorApplication.update += PollPackages;
            Log("packages: requested com.unity.timeline + com.unity.cinemachine (result in RRM_PACKAGES_LOG.txt)");
        }

        static void PollPackages()
        {
            if (pkgRequest == null || !pkgRequest.IsCompleted) return;
            EditorApplication.update -= PollPackages;
            var sb = new StringBuilder("packages " + System.DateTime.Now.ToString("HH:mm:ss") + " status " + pkgRequest.Status + "\n");
            if (pkgRequest.Status == StatusCode.Success)
            {
                foreach (var p in pkgRequest.Result)
                    if (p.name == "com.unity.timeline" || p.name == "com.unity.cinemachine" || p.name == "com.unity.splines")
                        sb.AppendLine($"  {p.name} {p.version} ({p.source})");
            }
            else if (pkgRequest.Error != null) sb.AppendLine("  error: " + pkgRequest.Error.message);
            File.WriteAllText(PkgLogPath, sb.ToString());
            pkgRequest = null;
        }
    }
}
