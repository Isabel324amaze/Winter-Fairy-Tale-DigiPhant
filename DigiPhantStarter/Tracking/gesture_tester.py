"""Live diagnostic for the single-rider hand classifier used by DigiPhant."""
import argparse
import time
from collections import Counter
from pathlib import Path

import cv2
import mediapipe as mp
from mediapipe.tasks.python import BaseOptions, vision

from bridge import (OPEN_PALM_FINGER, THUMB_SPREAD,
                    hand_measurements, rhythm_hand_mask, rider_hands)

ACTIONS = ("Unrecognized", "Palm up", "Palm down", "Palm left", "Palm right", "Fist", "Open palm")
WINDOW = "DigiPhant | Gesture test"
GREEN, AMBER, WHITE = (140, 235, 115), (70, 177, 255), (235, 235, 235)


def diagnostics(result, aspect):
    hands = rider_hands(result, [], {}, True, aspect)
    if not hands:
        return None, None, []
    _, image, world = max(hands, key=lambda h: h[0])
    mask = rhythm_hand_mask(image, world, aspect)
    measured = hand_measurements(world)
    if measured is None:
        return mask, image, [("Hand landmarks too close together", False)]
    angles, spread = measured
    checks = [(f"Thumb spread  {spread:.2f}  (want > {THUMB_SPREAD})", spread > THUMB_SPREAD)]
    for name, angle in zip(("Index", "Middle", "Ring", "Little"), angles):
        checks.append((name + "  extend", angle < OPEN_PALM_FINGER))
    return mask, image, checks


def show(frame, result, counts, trial):
    height, width = frame.shape[:2]
    mask, points, checks = diagnostics(result, width / height)
    matched = bool((mask or 0) & (1 << 5))
    labels = [name for i, name in enumerate(ACTIONS[1:]) if (mask or 0) & (1 << i)]
    if trial:
        counts[trial, "frames"] += 1
        counts[trial, "matches"] += int(matched)
        counts[trial, "missing"] += int(mask is None)
    view = cv2.resize(frame, (round(width * 480 / height), 480))
    if points:
        h, w = view.shape[:2]
        xy = [(int(p.x * w), int(p.y * h)) for p in points]
        for base in (1, 5, 9, 13, 17):
            for a, b in zip((0, base, base+1, base+2), range(base, base+4)):
                cv2.line(view, xy[a], xy[b], GREEN, 2, cv2.LINE_AA)
        for pt in xy:
            cv2.circle(view, pt, 3, WHITE, -1)
    side = view.shape[1]
    canvas = cv2.copyMakeBorder(view, 0, 0, 0, 445, cv2.BORDER_CONSTANT, value=(33, 30, 29))

    def line(y, message, color=WHITE):
        cv2.putText(canvas, message, (side+12, y), cv2.FONT_HERSHEY_SIMPLEX, .55, color, 1, cv2.LINE_AA)

    line(30, "Detected: " + ("No hand" if mask is None else " / ".join(labels) or ACTIONS[0]),
         GREEN if matched else AMBER)
    for i, (name, passed) in enumerate(checks):
        line(70+28*i, ("OK    " if passed else "CHECK ") + name, GREEN if passed else AMBER)
    line(235, "1: holding Open palm    2: other gesture")
    line(261, "Space: pause sample    R: reset    Q: quit")
    line(305, "Sampling: " + (trial or "paused"))
    for i, label in enumerate(("Open palm", "Other")):
        total = counts[label, "frames"]
        hits = counts[label, "matches"]
        metric = "Open palm hits" if label == "Open palm" else "False hits"
        line(349+62*i, f"{metric}: {hits}/{total}" + (f" ({100*hits/total:.0f}%)" if total else ""))
        line(372+62*i, f"Frames without a hand: {counts[label, 'missing']}")
    cv2.imshow(WINDOW, canvas)


def main():
    from computer_webcam import open_webcam
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--camera", type=int, default=0)
    args = parser.parse_args()
    model = Path(__file__).with_name("hand_landmarker.task")
    options = vision.HandLandmarkerOptions(base_options=BaseOptions(model_asset_path=str(model)),
                                            running_mode=vision.RunningMode.VIDEO, num_hands=4)
    counts, trial, timestamp = Counter(), None, -1
    camera = open_webcam(args.camera)
    try:
        with vision.HandLandmarker.create_from_options(options) as detector:
            while True:
                ok, frame = camera.read()
                if not ok:
                    raise SystemExit("The camera did not return a frame.")
                timestamp = max(timestamp+1, time.monotonic_ns()//1_000_000)
                rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
                result = detector.detect_for_video(mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb), timestamp)
                show(frame, result, counts, trial)
                key = cv2.waitKey(1) & 255
                if key in (27, ord("q")) or cv2.getWindowProperty(WINDOW, cv2.WND_PROP_VISIBLE) < 1:
                    break
                if key in (ord("1"), ord("2"), ord(" ")):
                    trial = {ord("1"): "Open palm", ord("2"): "Other", ord(" "): None}[key]
                elif key == ord("r"):
                    counts.clear()
                    trial = None
    finally:
        camera.release()
        cv2.destroyAllWindows()


if __name__ == "__main__":
    main()
