"""Package the local tracking environment for a desktop Unity build of the same OS/CPU."""
from pathlib import Path
import hashlib
import os
import platform
import plistlib
import subprocess
import sys

root = Path(__file__).resolve().parent
project = root.parent.parent
system = platform.system()
target = {"Darwin": "StandaloneOSX", "Windows": "StandaloneWindows64", "Linux": "StandaloneLinux64"}[system]
output = project / "Library" / "DesktopCamera" / target
output.mkdir(parents=True, exist_ok=True)
exe = output / ("GestureCamera.exe" if system == "Windows" else "GestureCamera")
files = ["bridge.py", "computer_webcam.py", "hand_landmarker.task", "pose_landmarker_full.task",
         "gesture_recognizer.task", "requirements.txt", "build_desktop_bridge.py", "mac_webcam.swift"]
digest = hashlib.sha256((sys.version + platform.machine()).encode())
for f in files:
    digest.update((root / f).read_bytes())
stamp = output / "inputs.sha256"
if exe.exists() and stamp.is_file() and stamp.read_text() == digest.hexdigest():
    sys.exit(0)
args = [sys.executable, "-m", "PyInstaller", "--onefile", "--noconfirm", "--name", "GestureCamera",
        "--distpath", str(output), "--workpath", str(output / "work"), "--specpath", str(output),
        "--collect-all", "mediapipe", "--exclude-module", "tkinter"]
for model in files[2:5]:
    args.extend(["--add-data", str(root / model) + os.pathsep + "."])
if system == "Darwin":
    helper = output / "ComputerWebcam"
    plist = output / "WebcamInfo.plist"
    plist.write_bytes(plistlib.dumps(dict(CFBundleIdentifier="game.digiphant.webcam",
        NSCameraUsageDescription="Read hand gestures to play DigiPhant.")))
    subprocess.run(["xcrun", "swiftc", "-O", str(root / "mac_webcam.swift"), "-o", str(helper),
                    "-Xlinker", "-sectcreate", "-Xlinker", "__TEXT", "-Xlinker", "__info_plist",
                    "-Xlinker", str(plist)], check=True)
    args.extend(["--add-binary", str(helper) + os.pathsep + "."])
subprocess.run(args + [str(root / "bridge.py")], check=True)
subprocess.run([str(exe), "--check-models"], check=True)
stamp.write_text(digest.hexdigest())
