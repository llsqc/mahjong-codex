"""Read a single published Steam batch. Print aggregate diagnostics only."""
import argparse
from dataclasses import replace
import json
from pathlib import Path
import re

import cv2
import numpy as np

from src.capture import Frame
from src.vision.regions import Anchor, SteamRegions
from . import Hud, MIN_CONFIDENCE, REGIONS, SCORES, Templates

STATIC_FIELDS = ("match_format", "round_wind", "round_number", *SCORES)

ROOT = Path("../../scratch/calibration/steam-v1")


def _file(root, name):
    path = root / name
    if path.resolve() != path or not path.is_file():
        raise ValueError("unsafe or missing file")
    return path


def _manifest(path):
    def unique(pairs):
        obj = dict(pairs)
        if len(pairs) != len(obj):
            raise ValueError("duplicate key")
        return obj

    data = json.loads(path.read_text("utf-8-sig"), object_pairs_hook=unique)
    required = {"schema", "source", "calibration_id", "base", "dpi", "regions", "frames"}
    if (not isinstance(data, dict) or not required <= data.keys()
            or type(data["schema"]) is not int or data["schema"] != 1
            or data["source"] != "steam" or not isinstance(data["calibration_id"], str)
            or not re.fullmatch(r"steam-[0-9]+", data["calibration_id"])
            or not isinstance(data["regions"], dict)
            or not isinstance(data["base"], list) or len(data["base"]) != 2):
        raise ValueError("manifest")
    return data


def _static_labels(labels, frames, expected_batch):
    """Labels keyed by manifest path, including only independently known fields."""
    if labels is None:
        return {}
    if (not expected_batch or not isinstance(labels, dict) or not labels
            or not labels.keys() <= set(frames)):
        raise ValueError("unbound labels")
    for row in labels.values():
        if not isinstance(row, dict) or not row or not row.keys() <= set(STATIC_FIELDS):
            raise ValueError("static fields")
        for key, value in row.items():
            if key == "match_format":
                valid = value in ("east_only", "hanchan")
            elif key == "round_wind":
                valid = value in ("E", "S", "W", "N")
            else:
                valid = type(value) is int and (key in SCORES or 1 <= value <= 4)
            if not valid:
                raise ValueError("static label")
    return labels


def verify(root, templates, expected_batch=None, *, labels=None):
    root = root.resolve()
    manifest = _manifest(_file(root, "current.json"))
    batch = manifest["calibration_id"]
    if expected_batch is not None and batch != expected_batch:
        raise ValueError("unexpected batch")
    copy = _file(root, batch + "/manifest.json")
    if _manifest(copy) != manifest:
        raise ValueError("manifest mismatch")
    width, height = manifest["base"]
    dpi = manifest["dpi"]
    if any(type(v) is not int or v < 1 for v in (width, height, dpi)):
        raise ValueError("geometry")
    layout = {}
    for key, box in manifest["regions"].items():
        if (not isinstance(box, list) or len(box) != 4
                or any(type(v) is not int for v in box)):
            raise ValueError("region")
        x, y, w, h = box
        if not (0 <= x < x+w <= width and 0 <= y < y+h <= height):
            raise ValueError("bounds")
        if key in REGIONS:
            layout[key] = tuple(box)
    frames = manifest["frames"]
    if (not isinstance(frames, list) or not frames or not all(isinstance(f, str) for f in frames)
            or len(set(f.casefold() for f in frames)) != len(frames)):
        raise ValueError("frames")
    labels = _static_labels(labels, frames, expected_batch)
    results = {k: dict(total=0, matched=0, wrong=0, unknown=0, low_confidence=0)
               for k in STATIC_FIELDS}
    # The published image is already aligned. No live anchor or temporal claims.
    rect = (0, 0, width, height)
    tracker = SteamRegions((width, height), layout, lambda _: Anchor(rect, 1.),
                           stable_frames=1, full_interval=len(frames) + 1) if layout else None
    counts = dict.fromkeys(("match_format", "round_wind", "round_number", *REGIONS[1:]), 0)
    stats = {key: dict(size=list(box[2:]), black=0, low_contrast=0, signal=0, changes=0)
             for key, box in layout.items()}
    for i, name in enumerate(frames):
        if not re.fullmatch(batch + r"/[A-Za-z0-9_-]+\.png", name):
            raise ValueError("frame path")
        raw = _file(root, name).read_bytes()
        if (not raw.startswith(b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR")
                or int.from_bytes(raw[16:20]) != width
                or int.from_bytes(raw[20:24]) != height):
            raise ValueError("png")
        pixels = cv2.imdecode(np.frombuffer(raw, np.uint8), cv2.IMREAD_UNCHANGED)
        if pixels is None or pixels.shape != (height, width, 3) or pixels.dtype != np.uint8:
            raise ValueError("frame geometry")
        observations = {}
        if tracker:
            scan = tracker.scan(Frame(i, i, rect, dpi, pixels, True))
            if scan.reason:
                raise ValueError("scan")
            masked = set()
            for key, region in scan.regions.items():
                gray = cv2.cvtColor(region.pixels, cv2.COLOR_BGR2GRAY)
                if not region.pixels.any():
                    state = "black"
                    masked.add(key)
                elif int(gray.max()) - int(gray.min()) < 45:
                    state = "low_contrast"
                else:
                    state = "signal"
                stats[key][state] += 1
                if i and key in scan.refresh and not scan.full:
                    stats[key]["changes"] += 1
            # A privacy mask cannot confirm an idle button strip.
            if masked:
                scan = replace(scan, pending=tuple(masked))
            observations = Hud(templates).observe(scan, i, batch)
            for k, observation in observations.items():
                counts[k] += int(observation.value is not None)
        for key, expected in labels.get(name, {}).items():
            obs = observations.get(key)
            if obs is None or obs.value is None:
                outcome = "unknown"
            elif obs.confidence < MIN_CONFIDENCE:
                outcome = "low_confidence"
            else:
                outcome = "matched" if obs.value == expected else "wrong"
            results[key]["total"] += 1
            results[key][outcome] += 1
    for row in results.values():
        row["status"] = ("untested" if not row["total"] else
                         "pass" if row["matched"] == row["total"] else "fail")
    return dict(calibration_id=batch, base=[width, height], dpi=dpi, frames=len(frames),
                regions=sorted(layout), missing=sorted(set(REGIONS) - layout.keys()),
                diagnostics=stats, non_null=counts, static_fields=results,
                dynamic_clock="untested", deadline_ms=None)


if __name__ == "__main__":
    if not (ROOT / "current.json").is_file():
        raise SystemExit("BLOCKED: no published current.json")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--batch", help="require this current calibration_id")
    args = parser.parse_args()
    try:
        print(json.dumps(verify(ROOT, Templates(), args.batch)))
    except (ValueError, OSError, cv2.error):
        raise SystemExit("BLOCKED: invalid or mismatched package") from None
    raise SystemExit("BLOCKED: geometry only; no validated Steam templates or holdout labels")
