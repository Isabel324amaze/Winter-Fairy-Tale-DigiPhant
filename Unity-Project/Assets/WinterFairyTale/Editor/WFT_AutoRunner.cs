// Winter Fairy Tale - helper that lets the scene be (re)built by dropping a request file
// named WFT_BUILD_REQUEST.txt into the project root. Normal use: menu Tools > Winter Fairy Tale.
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    [InitializeOnLoad]
    static class WFT_AutoRunner
    {
        const string RequestFile = "WFT_BUILD_REQUEST.txt";
        const string CompileLog = "WFT_COMPILE_LOG.txt";
        static double nextCheck;

        static WFT_AutoRunner()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            CompilationPipeline.assemblyCompilationFinished -= OnAssemblyCompiled;
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
        }

        static void OnAssemblyCompiled(string assemblyPath, CompilerMessage[] messages)
        {
            try
            {
                var sb = new StringBuilder();
                bool any = false;
                foreach (var m in messages)
                {
                    if (m.type == CompilerMessageType.Error || (m.file != null && m.file.Contains("WinterFairyTale")))
                    {
                        sb.AppendLine("  " + m.type + " " + m.file + ":" + m.line + " " + m.message);
                        any = true;
                    }
                }
                File.AppendAllText(CompileLog, DateTime.Now.ToString("HH:mm:ss") + " " + Path.GetFileName(assemblyPath) +
                    (any ? "\n" + sb : " OK\n"));
            }
            catch (Exception) { }
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 2.0;
            if (!File.Exists(RequestFile)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;

            string content = File.ReadAllText(RequestFile);
            if (!content.Contains("refreshed"))
            {
                File.WriteAllText(RequestFile, content + "\nrefreshed");
                AssetDatabase.Refresh();
                return;
            }
            File.Delete(RequestFile);
            if (EditorUtility.scriptCompilationFailed)
            {
                // the old assemblies are still loaded: building now would silently use stale code
                File.WriteAllText("WFT_BUILD_LOG.txt", "COMPILE FAILED - nothing was built, see " + CompileLog + "\n");
                return;
            }
            // scene variant first: ride-test / play-test / previews-only run on the chosen variant's scene
            if (content.Contains("scene=snowridge")) WFT_Builder.SnowRidge = true;
            else if (content.Contains("scene=classic")) WFT_Builder.SnowRidge = false;
            if (content.Contains("demo-video")) { WFT_Builder.RunDemoVideo(); return; }
            if (content.Contains("ride-test")) { WFT_Builder.RunRideTest(); return; }
            if (content.Contains("play-test")) { WFT_Builder.RunPlayTest(); return; }
            if (content.Contains("digiphant-extract")) { WFT_DigiPhantExtract.Run(content.Contains("input-both")); return; }
            if (content.Contains("input-both")) { WFT_DigiPhantExtract.RunInputOnly(); return; }
            if (content.Contains("look=storybook")) WFT_Builder.Look = WFT_Builder.LookStyle.Storybook;
            else if (content.Contains("look=dream")) WFT_Builder.Look = WFT_Builder.LookStyle.DreamY2K;
            else if (content.Contains("look=pastel")) WFT_Builder.Look = WFT_Builder.LookStyle.Pastel;
            if (content.Contains("grade=classic")) WFT_Builder.Grade = WFT_Builder.GradeStyle.Classic;
            else if (content.Contains("grade=cinematic")) WFT_Builder.Grade = WFT_Builder.GradeStyle.Cinematic;
            if (content.Contains("quality=laptop")) WFT_Builder.Quality = WFT_Builder.QualityTier.Laptop;
            else if (content.Contains("quality=high")) WFT_Builder.Quality = WFT_Builder.QualityTier.High;
            if (content.Contains("castle=fbx")) WFT_Builder.UseExternalCastle = true;
            else if (content.Contains("castle=procedural")) WFT_Builder.UseExternalCastle = false;
            if (content.Contains("inspect-model")) { WFT_Builder.InspectExternalCastle(); return; }
            WFT_Builder.BossSheetRequested = content.Contains("boss-sheet");
            bool previewsOnly = content.Contains("previews-only");
            bool capture = !content.Contains("no-previews");
            if (previewsOnly && !WFT_Builder.BossSheetRequested) WFT_Builder.CaptureOnly();   // character sheets need the freshly built prefabs
            else WFT_Builder.BuildAll(capture);
        }
    }
}
