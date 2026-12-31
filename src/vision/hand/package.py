"""Local Steam v1 package. No raw frame serialization."""
import json
import os
from pathlib import Path
import re
from tempfile import NamedTemporaryFile

import cv2
import numpy as np

ROOT = Path(r"D:\tools\MahjongCopilot\MahjongCodex\scratch\calibration\steam-v1")
REGION = re.compile(r"hand|draw|(?:river|meld|score)_[0-3]|dora|center|buttons|timer")


def check(ok):
    if not ok:
        raise ValueError("invalid calibration")


def validate(base, dpi, regions):
    check(isinstance(base, list) and len(base) == 2
          and all(type(v) is int and v > 0 for v in [*base, dpi]))
    check(isinstance(regions, dict) and regions)
    for name, rect in regions.items():
        check(REGION.fullmatch(name) and isinstance(rect, list) and len(rect) == 4
              and all(type(v) is int for v in rect))
        x, y, w, h = rect
        check(0 <= x < x + w <= base[0] and 0 <= y < y + h <= base[1])


def redact(image, regions):
    validate(list(image.shape[1::-1]), 1, regions)
    result = np.zeros_like(image)
    for x, y, w, h in regions.values():
        result[y:y+h, x:x+w] = image[y:y+h, x:x+w]
    return result


def read_batch(root=ROOT, batch=None):
    root = root.resolve()
    if batch is None:
        current = root / "current.json"
        check(current.resolve() == current)
        data = json.loads(current.read_bytes())
        batch = data["calibration_id"]
    else:
        data = None
    check(isinstance(batch, str) and re.fullmatch(r"steam-[0-9]{3,}", batch))
    folder = root / batch
    manifest = folder / "manifest.json"
    check(manifest.resolve() == manifest)
    info = json.loads(manifest.read_bytes())
    check((data is None or info == data) and info["calibration_id"] == batch
          and info["schema"] == 1 and info["source"] == "steam")
    validate(info["base"], info["dpi"], info["regions"])
    frames = info["frames"]
    check(isinstance(frames, list) and frames and all(isinstance(f, str) for f in frames)
          and len(set(frames)) == len(frames))
    images = []
    for name in frames:
        check(isinstance(name, str) and re.fullmatch(batch + r"/[A-Za-z0-9_-]+\.png", name))
        path = root / name
        check(path.resolve() == path)
        image = cv2.imdecode(np.frombuffer(path.read_bytes(), np.uint8), cv2.IMREAD_UNCHANGED)
        check(image is not None and image.dtype == np.uint8
              and image.shape == (*reversed(info["base"]), 3)
              and np.array_equal(image, redact(image, info["regions"])))
        images.append(image)
    return info, images


def publish(root, frames, regions):
    """Caller verifies privacy of every allowed rectangle on this exact group."""
    check(2 <= len(frames) <= 5)
    first = frames[0]
    base = list(first.rect[2:])
    validate(base, first.dpi, regions)
    clean = []
    for frame in frames:
        check(frame.valid and frame.rect == first.rect and frame.dpi == first.dpi
              and frame.pixels.dtype == np.uint8 and frame.pixels.shape == (*base[::-1], 3))
        image = redact(frame.pixels, regions)
        for x, y, w, h in regions.values():
            roi = image[y:y+h, x:x+w]
            check(roi.any())
            if clean:
                check(np.array_equal(roi, clean[0][y:y+h, x:x+w]))
        clean.append(image)

    number = 1 + max((int(p.name[6:]) for p in root.iterdir()
                      if re.fullmatch(r"steam-[0-9]{3,}", p.name)), default=0)
    batch = f"steam-{number:03d}"
    folder = root / batch
    folder.mkdir()
    names = []
    for i, image in enumerate(clean, 1):
        name = f"{batch}/frame-{i:03d}.png"
        ok, encoded = cv2.imencode(".png", image)
        check(ok)
        (root / name).write_bytes(encoded.tobytes())
        names.append(name)
    info = dict(schema=1, source="steam", calibration_id=batch, base=base,
                dpi=first.dpi, frames=names, regions=regions)
    raw = json.dumps(info, indent=2).encode()
    (folder / "manifest.json").write_bytes(raw)
    decoded, images = read_batch(root, batch)
    check(info == decoded and all(np.array_equal(a, b) for a, b in zip(images, clean)))
    with NamedTemporaryFile(dir=root, delete=False) as temp:
        temp.write(raw)
    try:
        os.replace(temp.name, root / "current.json")
    finally:
        Path(temp.name).unlink(missing_ok=True)
    return info
