# Reproduce the showcase

## 1. Get the exact source and omitted assets

Install Git, Python 3.14, Unity Hub and Unity Editor **6000.6.7f1**. These commands are for macOS. Save [Winter-Fairy-Tale-Team-Assets.zip](https://drive.google.com/file/d/14rU3b89-5bBplrdow4fmIvEbgRf4-vg1/view?usp=drivesdk) to your Downloads folder and keep it compressed. The archive contains only the team assets. The supplied base elephant and pose model come from the pinned starter checkout.

Start in an empty parent directory. If the checksum check fails, download the archive again before continuing.

```sh
git clone --depth 1 https://github.com/Isabel324amaze/Winter-Fairy-Tale-DigiPhant.git Winter-Fairy-Tale-Submission
cd Winter-Fairy-Tale-Submission/Unity-Project
mkdir -p .restore
git init .restore/starter
git -C .restore/starter remote add origin https://github.com/kommanderpi/studentstarter.git
git -C .restore/starter fetch --depth 1 origin 4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f
git -C .restore/starter checkout --detach FETCH_HEAD
archive="$HOME/Downloads/Winter-Fairy-Tale-Team-Assets.zip"
echo "1921d8563ae2fa6fe660b43745c40cb955d602f3b680c5c9eef933d6c0b8d67a  $archive" | shasum -a 256 -c - &&
unzip -q "$archive" -d .restore &&
python3.14 restore_assets.py --starter .restore/starter --team .restore/TeamAssets
```

Expect “Verified 610 assets”. The [manifest](Unity-Project/restore-manifest.json) identifies the source and SHA-256 of each file. The starter supplies 44 payloads including the shared elephant assets and the full pose model. Team art, music, cutscenes and other omitted files come from the verified Drive archive. The restore script preserves the submitted Unity metadata and refuses to replace mismatched files. Keep the .restore folder outside version control. Open Unity only after the restore succeeds.

## 2. Start the webcam and the scene

On macOS install Apple Command Line Tools for the Swift camera helper. Use an internal or physical USB webcam, allow camera access when prompted and close other apps that hold the device. Install the tracking dependencies from the project root.

```sh
cd DigiPhantStarter/Tracking
python3.14 -m venv .venv
.venv/bin/python -m pip install -r requirements.txt
.venv/bin/python -m unittest discover -v
cd ../..
python3.14 DigiPhantStarter/Tracking/gesture_lock.py verify
```

Add the **Unity-Project** folder to Unity Hub. Let the pinned packages and assets finish importing. Open `Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity` and press Play. Enter a team name and start the ride. Fit all three players' upper bodies in the webcam image with space between their arms. The mirrored preview uses P3 on the left, P1 in the middle and P2 on the right. The Python bridge sends MediaPipe pose data to Unity via localhost UDP port 5055. Camera preview and bridge controls use ports 5057 and 5056. Check the live preview and slot labels first if a player cannot bind. The [bridge source](Unity-Project/DigiPhantStarter/Tracking/bridge.py), [requirements](Unity-Project/DigiPhantStarter/Tracking/requirements.txt) and [gesture lock](Unity-Project/DigiPhantStarter/Tracking/gesture_lock.json) ship here. The older COMPUTER_WEBCAM.md describes an earlier water-shop build. Use this guide for the final showcase.

## 3. What the players do

| Encounter | Input and visible result |
|---|---|
| Coaster and kitchen | P1 follows the rhythm cues to advance. The giraffes collect diamonds. In the kitchen, the player indicated by each falling cue performs the displayed action to trigger the elephant's water spray. |
| Forest | P3 raises the left arm to turn left, P2 raises the right to turn right and P1 raises both arms to walk. Follow the light through the forest to the station. |
| Mine | P1 aims, P2 raises the right arm to lower the rope and P3 raises the left arm to grab. Purple ore is the target. |
| Castle puzzle | P3 selects a piece. P1 raises the right arm to confirm. P2 positions it with body lean and hand height, then locks it with the left arm. P3 raises both arms to place it. |
| Gifts and scoring | A giraffe player uses the displayed shelf gesture. The six prices range from 30 to 230 diamonds out of 246 available. The score weights diamond collection and encounter completion time equally. Play Again returns to team entry. Previous scores remain until the app exits. |

## 4. Record and verify

To record the Game view, open the tracking panel (Tab during play), choose **Record performance** and then **Stop recording and save**. See the [recording guide](Unity-Project/DigiPhantStarter/RECORDING.md). This capture path does not record game sound. For a performance submission with original audio, use a capture setup that records the game output and listen to the exported file before sharing it. Keep footage and intermediate frames outside the Git submission.

For this handoff we restored all 610 payloads into a separate checkout. A background Unity import opened the performance scene, traversed 6,858 transforms including inactive objects and found zero missing script components. Four runtime music clips loaded. The tracking suite passed all 61 tests, including the localhost preview test. This was an editor and automated test pass on macOS. Live three-player recognition, TV audio and Windows hardware were not retested in this pass.
