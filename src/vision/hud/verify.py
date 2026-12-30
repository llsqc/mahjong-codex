"""Read a single published Steam batch. Print aggregate diagnostics only."""
import json
from pathlib import Path
import re

import cv2
import numpy as np

from src.capture import Frame
from src.vision.regions import Anchor, SteamRegions
from . import Hud, REGIONS, Templates

ROOT = Path("../../scratch/calibration/steam-v1")


def _file(root, name):
    path = root / name
    if path.resolve() != path or not path.is_file():
        raise ValueError("unsafe or missing file")
    return path


def verify(root, templates):
    root = root.resolve()
    manifest = json.loads(_file(root, "current.json").read_text("utf-8-sig"))
    batch = manifest["calibration_id"]
    if (manifest["schema"] != 1 or manifest["source"] != "steam"
            or not re.fullmatch(r"steam-[0-9]+", batch)):
        raise ValueError("batch")
    copy = _file(root, batch + "/manifest.json")
    if json.loads(copy.read_text("utf-8-sig")) != manifest:
        raise ValueError("manifest mismatch")
    width, height = manifest["base"]
    dpi = manifest["dpi"]
    if any(type(v) is not int or v < 1 for v in (width, height, dpi)):
        raise ValueError("geometry")
    layout = {k: tuple(v) for k, v in manifest["regions"].items() if k in REGIONS}
    # The published image is already aligned. No live anchor or temporal claims.
    rect = (0, 0, width, height)
    tracker = SteamRegions((width, height), layout, lambda _: Anchor(rect, 1.),
                           stable_frames=1) if layout else None
    frames = manifest["frames"]
    if not isinstance(frames, list) or not frames or len(set(frames)) != len(frames):
        raise ValueError("frames")
    counts = {}
    for i, name in enumerate(frames):
        if not re.fullmatch(batch + r"/[A-Za-z0-9_-]+\.png", name):
            raise ValueError("frame path")
        raw = _file(root, name).read_bytes()
        if not raw.startswith(b"\x89PNG\r\n\x1a\n"):
            raise ValueError("png")
        pixels = cv2.imdecode(np.frombuffer(raw, np.uint8), cv2.IMREAD_UNCHANGED)
        if pixels is None or pixels.shape != (height, width, 3) or pixels.dtype != np.uint8:
            raise ValueError("frame geometry")
        if tracker:
            scan = tracker.scan(Frame(i, i, rect, dpi, pixels, True))
            if scan.reason:
                raise ValueError("scan")
            for k, observation in Hud(templates).observe(scan, i, batch).items():
                counts[k] = counts.get(k, 0) + int(observation.value is not None)
    return dict(calibration_id=batch, base=[width, height], dpi=dpi, frames=len(frames),
                regions=sorted(layout), non_null=counts)


if __name__ == "__main__":
    if not (ROOT / "current.json").is_file():
        raise SystemExit("BLOCKED: no published current.json")
    print(json.dumps(verify(ROOT, Templates())))
    raise SystemExit("BLOCKED: geometry only; no validated Steam templates or holdout labels")
