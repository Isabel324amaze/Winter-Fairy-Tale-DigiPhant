using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace DigiPhant.Editor
{
    // Include the native helper as a build input so it travels with the standalone game.
    internal sealed class DesktopGestureCameraBuild : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            var target=context.BuildPlayerOptions.target;
            if(target!=BuildTarget.StandaloneOSX && target!=BuildTarget.StandaloneWindows64 && target!=BuildTarget.StandaloneLinux64)return;
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            string name=target==BuildTarget.StandaloneWindows64?"GestureCamera.exe":"GestureCamera";
            string helper=Path.Combine(project,"Library","DesktopCamera",target.ToString(),name);
            bool native=(target==BuildTarget.StandaloneOSX && Application.platform==RuntimePlatform.OSXEditor)
                || (target==BuildTarget.StandaloneWindows64 && Application.platform==RuntimePlatform.WindowsEditor)
                || (target==BuildTarget.StandaloneLinux64 && Application.platform==RuntimePlatform.LinuxEditor);
            if(native){
                string folder=Path.Combine(project,"DigiPhantStarter","Tracking");
                string python=Path.Combine(folder,target==BuildTarget.StandaloneWindows64?".venv/Scripts/python.exe":".venv/bin/python");
                if(!File.Exists(python))throw new BuildFailedException("Set up the tracking environment in DigiPhantStarter/Tracking before building.");
                var info=new ProcessStartInfo(python,"build_desktop_bridge.py"){WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true};
                using var process=Process.Start(info);
                process.WaitForExit();
                if(process.ExitCode!=0)throw new BuildFailedException("Webcam packaging failed. Install PyInstaller in the tracking environment and run build_desktop_bridge.py for details.");
            }
            if(!File.Exists(helper))throw new BuildFailedException("Build the native tracking helper on the target OS and copy it to "+helper);
            context.AddAdditionalPathToStreamingAssets(helper,"DesktopCamera/"+name);
        }
    }
}
