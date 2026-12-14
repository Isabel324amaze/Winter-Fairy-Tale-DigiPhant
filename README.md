# Winter Fairy Tale

**Team members** — Lilian(Xintong) Li, Penny(Xinyu Ren), Isabel(Yexuan) Fu

[Watch the live three-player performance with English narration](https://drive.google.com/file/d/16zSvEaxmCBJrF4jy3jTInHe-moJKs5ax/view?usp=drivesdk) · [Performance map (PDF)](https://drive.google.com/file/d/1JACV91edG_QwC5oAs_dGpowyKtiRxxzb/view?usp=drivesdk) · [Team Drive folder](https://drive.google.com/drive/folders/1YcGp-ykwYyO3xgdICeWSObmSHdNotdPc)

Three players share a webcam. The centre player guides Phanny the elephant, while the two players beside them control the giraffes. On the coaster, the centre player matches the rhythm cues and the other two lean to collect diamonds.

## Watching the performance

The 11-minute, 24-second recording shows the performers on the left and the projected game on the right. The two views keep their original timing. A synthesized English narration replaces the room audio.

| Time | What to watch |
|---|---|
| 01:22 | A player matches a falling cue and Phanny raises her trunk to spray water. |
| 02:43 | The centre player drives the coaster while the outer players reach for diamonds. |
| 03:56 | The team learns how to select a shelf at the water shop. |
| 06:51 | Players take turns responding to the cues above their characters. |
| 10:10 | The riders reach the castle for Phanny’s birthday. |

The live recording shows an earlier build with a water shop and several firefighting encounters. This English project snapshot includes the later forest, mine and castle puzzle encounters, a gift machine and a team leaderboard. The [setup guide](DIGIPHANT_SETUP.md) describes the controls for this checkout.

## Player roles

The mirrored camera preview shows **P3 · P1 · P2** from left to right. Begin upright with arms relaxed.

| Player | On the coaster | In the forest in this checkout |
|---|---|---|
| P3 · left · Penny(Xinyu Ren) | Lean to collect diamonds on the left. | Raise the left arm to turn left. |
| P1 · centre · Lilian(Xintong) Li | Match the arm cue to move the train. | Raise both arms to walk forward. |
| P2 · right · Isabel(Yexuan) Fu | Lean to collect diamonds on the right. | Raise the right arm to turn right. |

The centre player sets the pace. Each outside player watches one side. In the forest, opposite turn commands cancel, so the team can keep moving straight while both side players release their arms.

## Running the project

Open [Unity-Project](Unity-Project) in Unity Hub after restoring the assets.

Download [Winter-Fairy-Tale-Team-Assets.zip](https://drive.google.com/file/d/14rU3b89-5bBplrdow4fmIvEbgRf4-vg1/view?usp=drivesdk) from the team Drive folder. Then follow [DIGIPHANT_SETUP.md](DIGIPHANT_SETUP.md) to clone this public project and restore its assets before opening Unity **6000.6.7f1**.

The [restore script](Unity-Project/restore_assets.py) checks 610 files against a [SHA-256 manifest](Unity-Project/restore-manifest.json). The [pinned starter](https://github.com/kommanderpi/studentstarter/tree/4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f) supplies 44 files including the elephant and pose model. The team ZIP supplies the other 566 files. No access to the original development repository is required.

| Project material | Where to find it |
|---|---|
| Enabled Unity scene | [Royal Rider](Unity-Project/Assets/WinterFairyTale/Scenes/WinterFairyTale_RoyalRider_Modeling.unity) · [Build settings](Unity-Project/ProjectSettings/EditorBuildSettings.asset) |
| Runtime and controls | [Unity scripts](Unity-Project/Assets/DigiPhant/Runtime/TDF) · [Gesture mappings](Unity-Project/GESTURES_LOCKED.md) |
| Python tracking | [Bridge](Unity-Project/DigiPhantStarter/Tracking/bridge.py) · [Dependencies](Unity-Project/DigiPhantStarter/Tracking/requirements.txt) |
| Unity configuration | [Packages](Unity-Project/Packages) · [Project settings](Unity-Project/ProjectSettings) |
| Design process | [Scene development notes](Unity-Project/Assets/WinterFairyTale/SCENE_GUIDE.md) |
| Tested improvement and remaining limitation | [Group reflection](GROUP_REFLECTION.md) |

Each student submits the [same team Git link](https://github.com/Isabel324amaze/Winter-Fairy-Tale-DigiPhant) under their own name.
