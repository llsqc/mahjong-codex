"""Read-only Steam pack preflight. Never writes pixels or learns templates."""
import json
from pathlib import Path
import re
import sys

import cv2
import numpy as np

from src.capture import Frame
from src.vision.regions import Anchor, SteamRegions
from . import REGIONS, TableReader, require

PROJECT = Path(__file__).resolve().parents[3]
if PROJECT.parent.name == ".worktrees":
    PROJECT = PROJECT.parent.parent
ROOT = PROJECT / "scratch/calibration/steam-v1"


def inspect_pack(root, models=None):
    root = root.resolve()
    current = root / "current.json"
    require(current.resolve().parent == root)
    data = json.loads(current.read_text(encoding="utf-8-sig"))
    version = data["calibration_id"]
    require(data["schema"] == 1 and data["source"] == "steam"
            and re.fullmatch(r"steam-[a-zA-Z0-9_-]+", version))
    batch = root / version
    require(batch.resolve() == batch)
    manifest = batch / "manifest.json"
    require(manifest.resolve() == manifest and
            json.loads(manifest.read_text(encoding="utf-8-sig")) == data)
    width, height = data["base"]
    dpi = data["dpi"]
    require(all(type(n) is int and n > 0 for n in (width, height, dpi)))
    layout = {k: tuple(v) for k, v in data["regions"].items()}
    rect = (0, 0, width, height)
    # Pack already provides verified client coordinates. No live anchor inference.
    tracker = SteamRegions((width, height), layout, lambda _: Anchor(rect, 1.))
    reader = TableReader(models or {})
    frames = data["frames"]
    require(isinstance(frames, list) and frames and len(set(frames)) == len(frames))
    present = sorted(set(layout).intersection(REGIONS))
    stable = dict.fromkeys(present, 0)
    recognized = stable.copy()
    for seq, relative in enumerate(frames):
        require(re.fullmatch(re.escape(version) + r"/[a-zA-Z0-9_-]+\.png", relative))
        path = root / relative
        require(path.resolve() == path)
        raw = path.read_bytes()
        require(raw.startswith(b"\x89PNG\r\n\x1a\n"))
        image = cv2.imdecode(np.frombuffer(raw, np.uint8), cv2.IMREAD_COLOR)
        require(image is not None and image.shape == (height, width, 3))
        scan = tracker.scan(Frame(seq, seq, rect, dpi, image, True))
        require(scan.calibration_id)
        observations = reader.read(scan)
        for name in present:
            stable[name] += int(name in scan.regions)
            recognized[name] += int(observations[name].value is not None)
    return dict(calibration_id=version, base=data["base"], dpi=dpi, frames=len(frames),
                stable=stable, recognized=recognized if models else None,
                missing=sorted(set(REGIONS) - set(present)))


if __name__ == "__main__":
    if not (ROOT / "current.json").is_file():
        sys.exit("BLOCKED: no published Steam pack")
    try:
        print(json.dumps(inspect_pack(ROOT)))
    except (OSError, ValueError, TypeError, KeyError, cv2.error):
        sys.exit("BLOCKED: invalid Steam pack")
