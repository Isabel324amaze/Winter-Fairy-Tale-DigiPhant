"""Capture from the computer's built-in or wired USB webcam."""
from pathlib import Path
import struct
import subprocess
import sys


class MacWebcam:
    def __init__(self, index):
        native = Path(__file__).with_name("ComputerWebcam")
        command = [str(native)] if native.is_file() else ["/usr/bin/swift", str(Path(__file__).with_name("mac_webcam.swift"))]
        self.process = subprocess.Popen(
            command + [str(index)],
            stdout=subprocess.PIPE,
        )

    def read(self):
        import cv2
        import numpy as np
        pipe = self.process.stdout
        header = pipe.read(12)
        if len(header) != 12:
            return False, None
        width, height, stride = struct.unpack("<III", header)
        data = pipe.read(stride * height)
        if len(data) != stride * height:
            return False, None
        image = np.ndarray((height, width, 4), np.uint8, data, strides=(stride, 4, 1))
        return True, cv2.cvtColor(image, cv2.COLOR_BGRA2BGR)

    def release(self):
        self.process.stdout.close()
        if self.process.poll() is None:
            self.process.terminate()
        self.process.wait()


def physical_windows_camera(device):
    path, name = (device.path or "").lower(), (device.name or "").lower()
    excluded = ("iphone", "ipad", "android", "mobile", "phone", "virtual", "droidcam", "epoccam", "iriun", "camo")
    return ("usb#vid_" in path or "acpi#" in path or "pci#ven_" in path) and not any(
        word in name for word in excluded
    )


def configure_hd(camera, cv2):
    for width, height in ((1920, 1080), (1280, 720)):
        camera.set(cv2.CAP_PROP_FRAME_WIDTH, width)
        camera.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
        if camera.get(cv2.CAP_PROP_FRAME_WIDTH) >= width and camera.get(cv2.CAP_PROP_FRAME_HEIGHT) >= height:
            break
    return camera


def open_webcam(index=0):
    import cv2
    if index < 0:
        raise SystemExit("Choose a non-negative computer webcam index.")
    if sys.platform == "darwin":
        return MacWebcam(index)
    if sys.platform == "win32":
        from cv2_enumerate_cameras import enumerate_cameras
        devices = [d for d in enumerate_cameras(cv2.CAP_MSMF) if physical_windows_camera(d)]
        devices.sort(key=lambda d: (not any(word in d.name.lower() for word in ("integrated", "built-in", "internal")), d.path))
        if index < len(devices):
            chosen = devices[index]
            camera = cv2.VideoCapture(chosen.index, chosen.backend)
            # A hotplug during enumeration must not silently change the selected device.
            same = any(d.index == chosen.index and d.path == chosen.path for d in enumerate_cameras(chosen.backend))
            if same and camera.isOpened():
                print("Computer webcam:", chosen.name, flush=True)
                return configure_hd(camera, cv2)
            camera.release()
    elif sys.platform.startswith("linux"):
        devices = [p for p in sorted(Path("/dev/v4l/by-id").glob("usb-*-video-index0"))
                   if not any(s in p.name.lower() for s in ("iphone", "android", "phone", "droidcam", "virtual"))]
        if index < len(devices):
            camera = cv2.VideoCapture(str(devices[index]), cv2.CAP_V4L2)
            if camera.isOpened():
                print("Computer webcam:", devices[index].name, flush=True)
                return configure_hd(camera, cv2)
            camera.release()
    raise SystemExit("No matching computer webcam. Connect a physical USB webcam and check camera permissions.")
