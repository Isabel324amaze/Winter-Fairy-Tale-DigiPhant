"""Restore only omitted asset payloads. All Unity metadata stays in the submission."""
import argparse
import hashlib
import json
import os
import shutil
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--starter", type=Path, required=True)
    parser.add_argument("--team", type=Path, required=True)
    args = parser.parse_args()
    manifest = json.loads((ROOT / "restore-manifest.json").read_text())
    verified = 0
    for name, (source, expected) in manifest.items():
        dest = ROOT / name
        if dest.exists():
            if digest(dest) != expected:
                raise SystemExit(f"Existing file differs. Inspect it before retrying: {name}")
            verified += 1
            continue
        if source == "starter":
            relative = name.removeprefix("Assets/").removeprefix("DigiPhantStarter/")
            asset = args.starter / relative
        else:
            asset = args.team / name
        if not asset.is_file() or digest(asset) != expected:
            raise SystemExit(f"Missing or mismatched {source} asset: {asset}")
        dest.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.NamedTemporaryFile(dir=dest.parent, delete=False) as tmp:
            pending = Path(tmp.name)
        try:
            shutil.copyfile(asset, pending)
            if digest(pending) != expected:
                raise SystemExit(f"Incomplete copy: {name}")
            os.replace(pending, dest)
        finally:
            pending.unlink(missing_ok=True)
    print(f"Verified {len(manifest)} assets ({verified} already present).")


if __name__ == "__main__":
    main()
