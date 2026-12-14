# DigiPhant computer webcam playtest

These instructions describe the earlier water-shop prototype. For the packaged showcase, use the [showcase setup guide](DIGIPHANT_SETUP.md).

## Open the project

The original full webcam ZIP used a script named `restore_project.py`. Extract that snapshot into a new directory and run `python3 restore_project.py` (Windows: `py -3 restore_project.py`). Wait for the SHA-256 checks to print “Verified” and the restored project path. For this lightweight bundle, follow the asset restoration steps in DIGIPHANT_SETUP.md instead.

Add the restored project to Unity Hub, select Unity 6000.6.7f1 and allow the first package download. Open `Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity`. Play starts the opening. To test the first kiosk directly in the earlier prototype, exit Play and select **Tools > RoyalRider Modeling > Test first water shop with webcam**.

## Install local tracking

Install Python 3.14 on each player's computer that will host the game. On macOS, check `swift --version` and install the Apple Command Line Tools with `xcode-select --install` if needed. Allow access to the webcam. The original full snapshot included the MediaPipe models.

```sh
cd DigiPhantStarter/Tracking
python3.14 -m venv .venv
.venv/bin/python -m pip install -r requirements.txt
.venv/bin/python -m unittest discover -v
```

On Windows, allow desktop apps to access the webcam in Privacy & security > Camera. From PowerShell:

```powershell
cd DigiPhantStarter/Tracking
py -3.14 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
.\.venv\Scripts\python.exe -m unittest discover -v
```

Enter Play again. On Mac the app prefers the built-in camera and accepts physical USB webcams. It filters out iPhone Continuity Camera and Desk View. Windows also filters phone and virtual devices. Solo and group mode use one computer webcam. If the computer has no eligible device, connect a USB webcam before entering Play.

## Test the first kiosk in the earlier build

Shelf numbers 1 to 4 correspond to upper left, upper right, lower left and lower right. Hold up the number with one hand for about half a second. A successful purchase dispenses a bucket and increases the water gauge. The shortcut grants 60 test diamonds. In the original ride, the price depends on that ride's collection. Players can add another order briefly if they have enough diamonds. When selection stops, the train advances, then the camera frames both the boss and the seats.

P1 drives the elephant with rhythm gestures. P2 and P3 collect diamonds with the giraffes in row two. Solo mode can help diagnose the camera. The original team verified built-in camera frames and gesture packets on an Apple Silicon Mac. Windows device filtering received unit tests; physical Windows camera operation still needs a hardware test.

The webcam entry point is `DigiPhantStarter/Tracking/computer_webcam.py`. Mac capture uses `mac_webcam.swift` in the same folder. Preserve physical-camera filtering and Unity metadata when integrating a teammate's changes.
