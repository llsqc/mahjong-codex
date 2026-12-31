"""Check a synthetic validation-center layout, without acquiring any window data."""
import argparse
from itertools import combinations
import json
from math import isfinite
from pathlib import Path
import sys


BANDS = ("top", "middle", "bottom")
ITEMS = ("mode target environment status stats latency preview region events faults "
         "detect start pause resume stop emergency").split()


def require(ok, message):
    if not ok:
        raise ValueError(message)


def fields(obj, names, path):
    require(type(obj) is dict, f"{path}: expected object")
    for name in names:
        require(name in obj, f"{path}.{name}: missing")
    require(len(obj) == len(names), f"{path}: unexpected field")


def pair(values, path, *, pixels=False):
    require(type(values) is list and len(values) == 2, f"{path}: expected width,height")
    for value in values:
        valid = type(value) is int or (not pixels and type(value) is float and isfinite(value))
        require(valid and 0 < value <= 2**31 - 1, f"{path}: invalid dimension")
    return values


def bounds(rect, host, path):
    require(type(rect) is list and len(rect) == 4 and all(type(v) is int for v in rect),
            f"{path}: expected integer x,y,width,height")
    x, y, w, h = rect
    left, top, right, bottom = host
    require(left <= x < x + w <= right and top <= y < y + h <= bottom,
            f"{path}: empty or outside parent")
    return x, y, x + w, y + h


def validate(data):
    fields(data, ("client_px", "viewport_dip", "dpi", "bands", "items"), "layout")
    dpi = data["dpi"]
    require(type(dpi) is int and 0 < dpi <= 2**31 - 1, "dpi: expected positive integer")
    client = pair(data["client_px"], "client_px", pixels=True)
    viewport = pair(data["viewport_dip"], "viewport_dip")
    for px, dip in zip(client, viewport):
        require(abs(px - dip * dpi / 96) <= 1, "viewport_dip: client_px/DPI mismatch")

    fields(data["bands"], BANDS, "bands")
    bands = {}
    previous_bottom = 0
    for name in BANDS:
        box = bounds(data["bands"][name], (0, 0, *client), f"bands.{name}")
        require(box[1] >= previous_bottom, f"bands.{name}: overlap or wrong order")
        previous_bottom = box[3]
        bands[name] = box

    items = data["items"]
    fields(items, ITEMS, "items")
    boxes = {}
    for name in ITEMS:
        item = items[name]
        path = f"items.{name}"
        fields(item, ("rect", "band", "need_dip"), path)
        band = item["band"]
        require(band in BANDS, f"{path}.band: unknown")
        boxes[name] = bounds(item["rect"], bands[band], f"{path}.rect")
        needed = pair(item["need_dip"], f"{path}.need_dip")
        for axis, actual, dip in zip(("width", "height"), item["rect"][2:], needed):
            require(actual + 1 >= dip * dpi / 96, f"{path}: clipped {axis}")
    for band in BANDS:
        require(any(item["band"] == band for item in items.values()), f"bands.{band}: no items")
    for (a, first), (b, second) in combinations(boxes.items(), 2):
        x, y, r, bottom = first
        u, v, right, end = second
        require(r <= u or right <= x or bottom <= v or end <= y,
                f"items.{a} overlaps items.{b}")


def unique(pairs):
    obj = {}
    for key, value in pairs:
        require(key not in obj, "duplicate JSON key")
        obj[key] = value
    return obj


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("layout", type=Path)
    path = parser.parse_args().layout
    try:
        require(not path.drive.startswith("\\"), "local file required")
        data = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)
        validate(data)
    except (OSError, ValueError, RecursionError) as exc:
        print("FAIL", exc if isinstance(exc, ValueError) else type(exc).__name__, file=sys.stderr)
        return 1
    print("PASS synthetic geometry only", *data["client_px"], "DPI", data["dpi"])
    return 0


if __name__ == "__main__":
    sys.exit(main())
