#!/usr/bin/env python3
"""Lock for the gesture recognition (see GESTURES_LOCKED.md at the project root).

gesture_lock.json records a SHA-256 fingerprint of every locked file. The Python tests, the git pre-commit hook,
GitHub Actions and the Unity editor (an error on load; builds refuse to start) all report a locked file that differs.

A change is accepted only through a double check:
  1. every Python test must pass, and
  2. a person confirms twice, typing CONFIRM CHANGE and then TESTED WITH THREE PLAYERS (three players have tested it with the webcam),
     and gives a reason. The reason and the files are kept in the history.

    python3 gesture_lock.py            check the locked files (same as `verify`)
    python3 gesture_lock.py status     list every locked file and whether it changed
    python3 gesture_lock.py approve    the double check above, then record the current files as the locked version
    python3 gesture_lock.py approve --add PATH / --remove PATH   lock one more file / release one

Line endings are normalised (CRLF -> LF) before hashing, so a Windows checkout verifies too.
"""
import argparse
from datetime import date
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MANIFEST_PATH = 'DigiPhantStarter/Tracking/gesture_lock.json'
MANIFEST = ROOT / MANIFEST_PATH
FIRST_CONFIRMATION = 'CONFIRM CHANGE'
SECOND_CONFIRMATION = 'TESTED WITH THREE PLAYERS'

# Everything that decides what a player's movement means: the camera and tracking, the rules for seats, arm raises
# and leans, how the game reacts to them, the tests and checks that guard them, and this lock itself.
DEFAULT_FILES = [
    # Camera, tracking and the movement rules
    'DigiPhantStarter/Tracking/bridge.py',
    'DigiPhantStarter/Tracking/computer_webcam.py',
    'DigiPhantStarter/Tracking/mac_webcam.swift',
    'DigiPhantStarter/Tracking/requirements.txt',
    'DigiPhantStarter/Tracking/pose_landmarker_full.task',
    # How the game reads the movements
    'Assets/DigiPhant/Runtime/DigiPhantController.cs',
    'Assets/DigiPhant/Runtime/DigiPhantCameraPreview.cs',
    'Assets/DigiPhant/Runtime/PlayerGestureConfirmation.cs',
    'Assets/DigiPhant/Runtime/GestureGuide.cs',
    'Assets/DigiPhant/Runtime/RideWaterShop.cs',
    'Assets/DigiPhant/Runtime/DigiPhantRhythmRide.cs',
    'Assets/DigiPhant/Runtime/GestureBeatLane.cs',
    'Assets/DigiPhant/Runtime/GiraffeDiamondRide.cs',
    # Tests and checks that guard the above, and the lock itself
    'DigiPhantStarter/Tracking/test_bridge.py',
    'DigiPhantStarter/Tracking/test_gesture_lock.py',
    'DigiPhantStarter/Tracking/gesture_lock.py',
    'Assets/DigiPhant/Editor/GestureLockCheck.cs',
    '.githooks/pre-commit',
    '.github/workflows/gesture-lock.yml',
    'GESTURES_LOCKED.md',
]


def file_hash(data):
    return hashlib.sha256(data.replace(b'\r\n', b'\n')).hexdigest()


def read_file(path, staged=False, root=ROOT):
    """Committed-to-be content (the git index) with staged=True, else the working tree. None if missing."""
    if staged:
        result = subprocess.run(['git', 'show', ':' + path], cwd=root, capture_output=True)
        return result.stdout if result.returncode == 0 else None
    full = Path(root) / path
    return full.read_bytes() if full.is_file() else None


def seal(manifest):
    """A fingerprint of the record itself, so an edit by hand instead of through `approve` shows up."""
    body = {k: manifest.get(k) for k in ('version', 'files', 'history')}
    return hashlib.sha256(json.dumps(body, sort_keys=True, separators=(',', ':'), ensure_ascii=False)
                          .encode('utf-8')).hexdigest()


def load_manifest(staged=False, root=ROOT):
    data = read_file(MANIFEST_PATH, staged, root)
    return None if data is None else json.loads(data.decode('utf-8'))


def check(staged=False, root=ROOT):
    """(problems, changed files). No problems and nothing changed = every locked file is exactly as approved."""
    manifest = load_manifest(staged, root)
    if manifest is None:
        return [f'{MANIFEST_PATH} is missing'], []
    problems, changed = [], []
    if manifest.get('seal') != seal(manifest):
        problems.append('gesture_lock.json was edited by hand instead of through `gesture_lock.py approve`')
    for path, digest in sorted(manifest.get('files', {}).items()):
        data = read_file(path, staged, root)
        if data is None or file_hash(data) != digest:
            changed.append(path)
    return problems, changed


def explain(problems, changed):
    lines = ['', '🔒 Gesture recognition is locked (GESTURES_LOCKED.md).']
    lines += ['   ' + p for p in problems]
    if changed:
        lines.append('   Changed locked file(s):')
        lines += ['     - ' + c for c in changed]
    lines += ['   Undo the change (git checkout -- <file>), or have it agreed, tested by three players, and approved',
              '   with the double check: python3 DigiPhantStarter/Tracking/gesture_lock.py approve', '']
    return '\n'.join(lines)


def write(files, version, history):
    manifest = {'version': version, 'files': {}, 'history': history}
    for path in sorted(set(files)):
        data = read_file(path)
        if data is None:
            sys.exit(f'{path} does not exist; nothing recorded.')
        manifest['files'][path] = file_hash(data)
    manifest['seal'] = seal(manifest)
    MANIFEST.write_text(json.dumps(manifest, indent=2, sort_keys=True, ensure_ascii=False) + '\n', encoding='utf-8')
    return manifest


def tests_pass():
    """Double check, part one: every Python test, with only the file comparison set aside (it is what is being approved)."""
    print('Running every Python test...')
    env = dict(os.environ, GESTURE_LOCK_APPROVING='1')
    result = subprocess.run([sys.executable, '-m', 'unittest', 'discover'], cwd=Path(__file__).parent, env=env)
    return result.returncode == 0


def confirmed(changed, added, removed):
    """Double check, part two: two typed confirmations and a reason."""
    print()
    print('Locked files that differ from the approved version:' if changed else 'No locked file has changed.')
    for path in changed:
        print('  - ' + path)
    for path in added:
        print('  + lock ' + path)
    for path in removed:
        print('  - release ' + path)
    if input(f'First confirmation. Has this change been agreed by the team? Type {FIRST_CONFIRMATION}: ').strip() != FIRST_CONFIRMATION:
        return None
    if input(f'Second confirmation. Have three players tested this version with the webcam? Type {SECOND_CONFIRMATION}: ').strip() != SECOND_CONFIRMATION:
        return None
    reason = input('Reason (what changed and who agreed): ').strip()
    return reason if len(reason) >= 4 else None


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('command', nargs='?', default='verify', choices=('verify', 'status', 'approve'))
    parser.add_argument('--staged', action='store_true', help='check what is staged for the next commit (pre-commit hook)')
    parser.add_argument('--add', action='append', default=[], metavar='PATH', help='approve: lock another file')
    parser.add_argument('--remove', action='append', default=[], metavar='PATH', help='approve: release a file')
    args = parser.parse_args(argv)

    if args.command in ('verify', 'status'):
        problems, changed = check(args.staged)
        if args.command == 'status':
            manifest = load_manifest(args.staged) or {}
            print(f"Gesture lock {manifest.get('version', '?')}: {len(manifest.get('files', {}))} locked files")
            for path in sorted(manifest.get('files', {})):
                print(('  CHANGED  ' if path in changed else '  ok       ') + path)
        if problems or changed:
            print(explain(problems, changed), file=sys.stderr)
            return 1
        if args.command == 'verify':
            print('🔒 Gesture lock: all locked files are exactly as approved.')
        return 0

    manifest = load_manifest() or {'version': '1', 'files': {}, 'history': []}
    files = (set(manifest.get('files', {})) | set(args.add)) - set(args.remove)
    changed = check()[1]
    if not tests_pass():
        print('Some tests fail; nothing approved. Fix them first.', file=sys.stderr)
        return 1
    reason = confirmed(changed, args.add, args.remove)
    if reason is None:
        print('Not confirmed; nothing approved.', file=sys.stderr)
        return 1
    history = list(manifest.get('history') or [])
    history.append({'date': date.today().isoformat(), 'reason': reason, 'files': changed + args.add + args.remove})
    write(files, str(int(manifest.get('version', '0')) + 1) if str(manifest.get('version', '0')).isdigit() else '1', history)
    print(f'Approved. {len(files)} locked files recorded.')
    return 0


if __name__ == '__main__':
    sys.exit(main())
