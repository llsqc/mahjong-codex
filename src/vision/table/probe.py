"""Read-only Steam pack preflight. Emit aggregate diagnostics, never pixels."""
import argparse
from dataclasses import replace
import json
from pathlib import Path
import re
import sys

import cv2
import numpy as np

from src.capture import Frame
from src.vision.regions import Anchor, SteamRegions
from . import REGIONS, TableReader, mask_quality, require

PROJECT = Path(__file__).resolve().parents[3]
if PROJECT.parent.name == ".worktrees":
    PROJECT = PROJECT.parent.parent
ROOT = PROJECT / "scratch/calibration/steam-v1"
ALLOWED = set(REGIONS) | {"hand", "draw", "center", "buttons", "timer",
                          *(f"score_{i}" for i in range(4))}


def unique_fields(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs))
    return result


def load_manifest(path):
    require(path.resolve() == path)
    data = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_fields)
    require(isinstance(data, dict))
    return data


def decode(root, version, relative, width, height):
    require(re.fullmatch(re.escape(version) + r"/[a-zA-Z0-9_-]+\.png", relative))
    path = root / relative
    require(path.resolve() == path)
    raw = path.read_bytes()
    require(raw.startswith(b"\x89PNG\r\n\x1a\n") and raw[12:16] == b"IHDR")
    require(int.from_bytes(raw[16:20], "big") == width and
            int.from_bytes(raw[20:24], "big") == height)
    image = cv2.imdecode(np.frombuffer(raw, np.uint8), cv2.IMREAD_COLOR)
    require(image is not None and image.shape == (height, width, 3))
    return image


def inspect_pack(root, models=None, *, expected_id=None):
    root = root.resolve()
    data = load_manifest(root / "current.json")
    version = data["calibration_id"]
    require(type(data["schema"]) is int and data["schema"] == 1 and data["source"] == "steam"
            and re.fullmatch(r"steam-[a-zA-Z0-9_-]+", version))
    if expected_id is not None and expected_id != version:
        raise ValueError("version_changed")
    batch = root / version
    require(batch.resolve() == batch and load_manifest(batch / "manifest.json") == data)
    width, height = data["base"]
    dpi = data["dpi"]
    require(all(type(n) is int and n > 0 for n in (width, height, dpi)))
    regions = data["regions"]
    require(isinstance(regions, dict) and regions.keys() <= ALLOWED)
    layout = {k: tuple(v) for k, v in regions.items()}
    rect = (0, 0, width, height)
    # The immutable pack supplies client coordinates. Validate even non-table boxes.
    locate = lambda _: Anchor(rect, 1.)
    SteamRegions((width, height), layout, locate)
    present = sorted(set(layout).intersection(REGIONS))
    public = {name: layout[name] for name in present}
    tracker = SteamRegions((width, height), public, locate) if present else None
    reader = TableReader({k: v for k, v in (models or {}).items() if v is not None})
    frames = data["frames"]
    require(isinstance(frames, list) and frames and all(isinstance(f, str) for f in frames)
            and len({f.casefold() for f in frames}) == len(frames))
    stable = dict.fromkeys(present, 0)
    usable = stable.copy()
    recognized = {name: 0 for name in present if name in reader.models}
    diagnostics = {name: {"latest": "missing", "counts": {"missing": len(frames)}
                         if name not in public else {}} for name in REGIONS}
    masked = stable.copy()
    partial = stable.copy()
    uniform = stable.copy()
    max_black = stable.copy()
    outside = np.ones((height, width), dtype=np.uint8)
    for x, y, w, h in layout.values():
        outside[y:y+h, x:x+w] = 0
    for seq, relative in enumerate(frames):
        image = decode(root, version, relative, width, height)
        require(not any(cv2.mean(image, mask=outside)))
        if tracker is None:
            continue
        scan = tracker.scan(Frame(seq, seq, rect, dpi, image, True))
        require(scan.calibration_id)
        accepted = {}
        for name, (x, y, w, h) in public.items():
            pixels = image[y:y+h, x:x+w]
            fraction, reason = mask_quality(pixels)
            max_black[name] = max(max_black[name], round(fraction, 4))
            partial[name] += int(reason == "partial")
            flat = not np.any(pixels != pixels[0, 0])
            masked[name] += int(reason == "masked")
            uniform[name] += int(flat)
            stable[name] += int(name in scan.regions)
            # Exact equality of two redaction masks isn't usable table evidence.
            if reason or flat:
                diagnostics[name]["latest"] = reason or "uniform"
            elif name not in scan.regions:
                diagnostics[name]["latest"] = "pending"
            else:
                accepted[name] = scan.regions[name]
                usable[name] += 1
        observations = reader.read(replace(scan, calibration_id=version, regions=accepted))
        for name in present:
            entry = diagnostics[name]
            if name in accepted:
                value = observations[name].value
                if name not in reader.models:
                    entry["latest"] = "unmodeled"
                elif value is None:
                    entry["latest"] = "rejected"
                else:
                    recognized[name] += 1
                    items = value["discards"] if name.startswith("river") else value
                    entry["latest"] = "recognized" if items else "empty"
            status = entry["latest"]
            counts = entry["counts"]
            counts[status] = counts.get(status, 0) + 1
    return dict(calibration_id=version, base=data["base"], dpi=dpi, frames=len(frames),
                present=present, missing=sorted(set(REGIONS) - set(present)),
                stable=stable, usable=usable, masked=masked, partial=partial, uniform=uniform,
                max_black_fraction=max_black, recognized=recognized or None, diagnostics=diagnostics,
                unmodeled=sorted(set(present) - set(reader.models)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--calibration-id", help="reject a different published batch")
    args = parser.parse_args()
    if not (ROOT / "current.json").is_file():
        sys.exit("BLOCKED: no published Steam pack")
    try:
        print(json.dumps(inspect_pack(ROOT, expected_id=args.calibration_id)))
    except (OSError, ValueError, TypeError, KeyError, cv2.error) as error:
        if error.args == ("version_changed",):
            sys.exit("BLOCKED: calibration version changed")
        sys.exit("BLOCKED: invalid Steam pack")
