import unittest
from types import SimpleNamespace
from computer_webcam import physical_windows_camera


class ComputerCameraTests(unittest.TestCase):
    def test_hardware_and_virtual_devices(self):
        cases = [
            ("Integrated Camera", "usb#vid_04f2", True),
            ("USB Webcam", "USB#VID_046D", True),
            ("Integrated RGB", "ACPI#CAMERA", True),
            ("Windows Virtual Camera", "usb#vid_1234", False),
            ("Phone Link", "usb#vid_1234", False),
            ("Camera", "SWD#MobileDevice", False),
            ("iPhone", "usb#vid_05ac", False),
            ("OBS Virtual Camera", None, False),
        ]
        for name, path, allowed in cases:
            with self.subTest(name=name):
                self.assertEqual(physical_windows_camera(SimpleNamespace(name=name, path=path)), allowed)
