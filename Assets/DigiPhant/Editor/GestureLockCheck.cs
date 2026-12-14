using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DigiPhant
{
    // Gesture recognition is locked (GESTURES_LOCKED.md at the project root). When the editor loads, this compares the
    // locked files with DigiPhantStarter/Tracking/gesture_lock.json and reports any that changed, and a build refuses
    // to start while the lock is broken.
    [InitializeOnLoad]
    sealed class GestureLockCheck : IPreprocessBuildWithReport
    {
        static GestureLockCheck() => EditorApplication.delayCall += () => Verify(false);

        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            var changed = Changed(out string problem);
            if (problem != null || changed.Count > 0)
                throw new BuildFailedException(Message(changed, problem) + " The build is stopped.");
        }

        [MenuItem("Tools/DigiPhant/Verify Gesture Lock")]
        static void VerifyFromMenu() => Verify(true);

        static void Verify(bool reportSuccess)
        {
            var changed = Changed(out string problem);
            if (problem != null || changed.Count > 0) Debug.LogError(Message(changed, problem));
            else if (reportSuccess) Debug.Log("Gesture lock OK: every locked file is exactly as approved.");
        }

        static string Message(List<string> changed, string problem) =>
            "Gesture recognition is locked (GESTURES_LOCKED.md). " +
            (problem != null ? problem + " " : "") +
            (changed.Count > 0 ? "These locked files differ from the approved version: " + string.Join(", ", changed) + ". " : "") +
            "Undo the change, or have it agreed, tested by three players and approved with the double check (gesture_lock.py approve).";

        static List<string> Changed(out string problem)
        {
            problem = null;
            var changed = new List<string>();
            string root = Path.GetDirectoryName(Application.dataPath);
            string manifest = Path.Combine(root, "DigiPhantStarter/Tracking/gesture_lock.json");
            if (!File.Exists(manifest)) { problem = "gesture_lock.json is missing."; return changed; }
            var text = File.ReadAllText(manifest);
            int files = text.IndexOf("\"files\"");
            int end = files < 0 ? -1 : text.IndexOf('}', files);
            if (end < 0) { problem = "gesture_lock.json has no file list."; return changed; }
            foreach (Match entry in Regex.Matches(text.Substring(files, end - files), "\"([^\"]+)\"\\s*:\\s*\"([0-9a-f]{64})\""))
            {
                string path = Path.Combine(root, entry.Groups[1].Value);
                if (!File.Exists(path)) changed.Add(entry.Groups[1].Value + " (missing)");
                else if (Fingerprint(path) != entry.Groups[2].Value) changed.Add(entry.Groups[1].Value);
            }
            return changed;
        }

        // SHA-256 with Windows line endings read as Unix ones, matching gesture_lock.py.
        static string Fingerprint(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var unix = new List<byte>(bytes.Length);
            for (int i = 0; i < bytes.Length; i++)
                if (!(bytes[i] == '\r' && i + 1 < bytes.Length && bytes[i + 1] == '\n')) unix.Add(bytes[i]);
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(unix.ToArray());
            var hex = new System.Text.StringBuilder(64);
            foreach (var b in hash) hex.Append(b.ToString("x2"));
            return hex.ToString();
        }
    }
}
