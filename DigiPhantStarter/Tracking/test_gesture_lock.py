"""Gesture recognition is locked (GESTURES_LOCKED.md). These tests fail when a locked file or a locked value changes."""
import os
from pathlib import Path
import re
import unittest

import bridge
import gesture_lock

ROOT = Path(__file__).resolve().parents[2]

# The agreed values. Changing one here is part of the procedure in GESTURES_LOCKED.md, never a way round it.
LOCKED = {
    'READ_HANDS': False,
    'MAX_PLAYERS': 3,
    'ARM_UP': .45,
    'LEAN': .28,
    'SeatClaims.HOLD': 1.0,
    'SeatClaims.AUTO': 3.0,
    'SeatClaims.RETURN': 1.0,
    'SeatClaims.GRACE': .3,
    'SeatClaims.NEAR': .16,
    'SeatClaims.ROLE_OF_THIRD': (3, 1, 2),
    'SteadySigns': (4, 2, .3),
}
LOCKED_UNITY = {
    'Assets/DigiPhant/Runtime/PlayerGestureConfirmation.cs': {'Window': '2f', 'DropoutGrace': '.30f'},
    'Assets/DigiPhant/Runtime/GestureGuide.cs': {'DemoSeconds': '10', 'StandSeconds': '1.5f'},
    'Assets/DigiPhant/Runtime/RideWaterShop.cs': {'HoldSeconds': '1f', 'ReleaseSeconds': '.20f', 'LostGrace': '1.5f', 'AgreeingPlayers': '2'},
}


class GestureLockTests(unittest.TestCase):
    @unittest.skipIf(os.environ.get('GESTURE_LOCK_APPROVING') == '1', 'the files are what is being approved')
    def test_locked_files_are_exactly_as_approved(self):
        problems, changed = gesture_lock.check()
        self.assertEqual((problems, changed), ([], []), gesture_lock.explain(problems, changed))

    @unittest.skipIf(os.environ.get('GESTURE_LOCK_APPROVING') == '1', 'the record is what is being approved')
    def test_every_locked_file_is_in_the_record(self):
        manifest = gesture_lock.load_manifest() or {}
        self.assertEqual(sorted(manifest.get('files', {})), sorted(gesture_lock.DEFAULT_FILES))

    def test_a_hand_edited_record_is_caught(self):
        manifest = {'version': '1', 'files': {'a': '0' * 64}, 'history': []}
        manifest['seal'] = gesture_lock.seal(manifest)
        manifest['files']['a'] = '1' * 64
        self.assertNotEqual(manifest['seal'], gesture_lock.seal(manifest))

    def test_locked_values(self):
        steady = bridge.SteadySigns()
        actual = {
            'READ_HANDS': bridge.READ_HANDS,
            'MAX_PLAYERS': bridge.MAX_PLAYERS,
            'ARM_UP': bridge.ARM_UP,
            'LEAN': bridge.LEAN,
            'SteadySigns': (steady.frames, steady.needed, steady.memory),
        }
        for name in ('HOLD', 'AUTO', 'RETURN', 'GRACE', 'NEAR', 'ROLE_OF_THIRD'):
            actual['SeatClaims.' + name] = getattr(bridge.SeatClaims, name)
        self.assertEqual(actual, LOCKED)

    def test_locked_unity_values(self):
        for path, values in LOCKED_UNITY.items():
            text = (ROOT / path).read_text(encoding='utf-8')
            for name, value in values.items():
                match = re.search(rf'\b{name}\s*=\s*([^;,\s]+)', text)
                self.assertIsNotNone(match, f'{name} not found in {path}')
                self.assertEqual(match.group(1), value, f'{name} in {path}')


if __name__ == '__main__':
    unittest.main()
