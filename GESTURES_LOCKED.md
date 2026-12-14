# Gesture recognition lock

On December 3, 2026 three players tested the large-movement controls with a computer webcam. Carl asked the team to freeze recognition and require both automated tests and two explicit human confirmations for future changes.

## Files covered

| File or group | Responsibility |
|---|---|
| Tracking/bridge.py | Tracks a crop for each player, binds seats, detects arm raises and shoulder leans, votes across frames and routes input to the active stage. |
| Tracking/computer_webcam.py and mac_webcam.swift | Select and capture the physical camera. |
| Tracking/requirements.txt and pose_landmarker_full.task | Pin MediaPipe dependencies and the body model. |
| DigiPhantController.cs and DigiPhantCameraPreview.cs | Receive input, report visible players, launch tracking and show the preview and diagnostics. |
| PlayerGestureConfirmation.cs | Counts agreeing players, recognizes a held input and tolerates short dropouts. |
| GestureGuide.cs and RideWaterShop.cs | Control the opening, guide-page duration and water-shop voting. |
| DigiPhantRhythmRide.cs and GestureBeatLane.cs | Translate musical cues into raised-arm actions and display the beat lane. |
| GiraffeDiamondRide.cs | Converts a lean into a giraffe's reach for diamonds. |
| test_bridge.py, test_gesture_lock.py, gesture_lock.py, GestureLockCheck.cs, .githooks/pre-commit, .github/workflows/gesture-lock.yml and this guide | Test the mapping, verify the lock and check builds and commits. |

File fingerprints and the change history are in `DigiPhantStarter/Tracking/gesture_lock.json`.

## Controls and thresholds

Left and right refer to each player's own body. From left to right, the mirrored preview shows P3 (giraffe), P1 (elephant), P2 (giraffe).

| Stage | Input and timing |
|---|---|
| Bind | Raise both arms in the assigned spot for 1.0 second. Players may bind independently. A brief loss of up to 0.3 seconds keeps the hold. Three stationary players bind automatically after 3.0 seconds. |
| Return to a seat | The nearest player can reclaim the original role immediately within 0.16 frame widths. Returning farther away inside that seat takes 1.0 second. Other seat regions cannot claim it. Ambiguity pauses only the affected players. |
| Raise an arm | Wrist rises 0.45 shoulder widths above the shoulder line. |
| Lean | Use head offset from the shoulder midpoint plus half the shoulder tilt. A lean begins at 0.28 shoulder widths and reaches full strength at roughly twice the threshold. |
| Stabilize | Two of the latest four frames must agree, within 0.3 seconds. |
| Opening | Three bound seats start automatically. With fewer players, registered players lower and raise their arms again. The opening hold is 1.5 seconds. |
| Drive | Raise the left, right or both arms according to the rhythm icon. |
| Collect | Lean toward the diamond. A larger lean produces a longer reach. |
| Water kiosk | At least two players agree, or one if only one remains. The shelf with the most votes wins; a tie waits. Left arm selects 1, right arm 2, both arms 3, arms down and lean right 4. Hold for 1.0 second. Tracking can drop for 1.5 seconds. A visible release of about 0.3 seconds restarts the hold. Release together for 0.2 seconds before repeating an order. |
| Boss cues | Match the overhead left-arm, right-arm or both-arms cue within 1.5 seconds early or late. |
| Guide | The animated instruction page advances after 10 seconds. |
| Hand model | The showcase uses body pose. The hand detector switch is `READ_HANDS = False`. |

## Where the checks run

Python unit tests report mismatched files and parameters. Unity reports changes in the Console and refuses a release build with a failed lock. Run **Tools > DigiPhant > Verify Gesture Lock** for a manual check. Enable the pre-commit hook per clone with `git config core.hooksPath .githooks`. GitHub Actions runs the same check for pushes and pull requests. At the project root, run `DigiPhantStarter/Tracking/.venv/bin/python DigiPhantStarter/Tracking/gesture_lock.py status` for a file-by-file report.

The manifest has a seal that detects edits to the record. This audit mechanism makes changes visible and uses explicit approval instead of a password.

## Changing the mapping

1. Explain the change and its purpose to the team and obtain Carl's agreement, preferably agreement from all three members.
2. Make the change on a new branch. For deliberate parameter changes, update the LOCKED values in test_gesture_lock.py and the table above.
3. Have three players complete a webcam run and check that the change works.
4. Run `DigiPhantStarter/Tracking/.venv/bin/python DigiPhantStarter/Tracking/gesture_lock.py approve`. All Python tests must pass. Review the listed changes, type `CONFIRM CHANGE` to confirm team agreement, then `TESTED WITH THREE PLAYERS` to confirm the live test. Give the reason for the change.
5. Describe the changes in the commit. The person confirming the test enters both answers themselves.

The English distribution records translated file fingerprints separately in its history. The recognition parameters are the team's December 3 values.
