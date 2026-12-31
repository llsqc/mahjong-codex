"""Offline evaluation. One labeled stable decision per immutable batch."""
from argparse import ArgumentParser
from collections import Counter
import json
from pathlib import Path
from time import perf_counter_ns

import numpy as np

from src.capture import Frame
from src.domain import Tile
from src.vision.regions import Anchor, SteamRegions
from . import HandReader, Templates, split_row
from .package import ROOT, check, read_batch


def crops(info, image):
    for name in ("hand", "draw"):
        if name in info["regions"]:
            x, y, w, h = info["regions"][name]
            yield image[y:y+h, x:x+w]


def predict(info, images, templates, count):
    base = tuple(info["base"])
    layout = {k: tuple(v) for k, v in info["regions"].items() if k in ("hand", "draw")}
    rect = (0, 0, *base)
    tracker = SteamRegions(base, layout, lambda _: Anchor(rect, 1.0))
    reader = HandReader(templates, info["calibration_id"], count=count, draw="draw" in layout)
    for i, image in enumerate(images):
        result = reader.read(tracker.scan(Frame(i, i, rect, info["dpi"], image, True)))
    return result


def evaluate(labels, root=ROOT):
    train, test, samples = set(), set(), []
    seen = set()
    cases = []
    for item in labels:
        batch, match = item["batch"], item["match"]
        check(batch and match and batch not in seen and item["split"] in ("train", "test"))
        seen.add(batch)
        info, images = read_batch(root, batch)
        check("hand" in info["regions"] and len(images) >= 2)
        row = list(map(Tile, item["row"]))
        draw = Tile(item["draw"]) if item["draw"] is not None else None
        check((draw is not None) == ("draw" in info["regions"]))
        hand, *extra = crops(info, images[0])
        slots = split_row(hand, len(row))
        if item["split"] == "train":
            train.add(match)
            samples.extend(zip(row, slots))
            if draw:
                samples.append((draw, extra[0]))
        else:
            test.add(match)
            cases.append((info, images, row, draw))
    check(train and test and train.isdisjoint(test))
    templates = Templates(samples)
    correct = rejected = 0
    elapsed, errors = [], Counter()
    for info, images, row, draw in cases:
        start = perf_counter_ns()
        hand, last = predict(info, images, templates, len(row))
        elapsed.append((perf_counter_ns()-start)/1e6)
        expected = tuple(row + ([draw] if draw else []))
        if hand.value is None:
            rejected += 1
        elif hand.value == expected and last.value == draw:
            correct += 1
        else:
            errors.update(f"{a}->{b}" for a, b in zip(expected, hand.value) if a != b)
    n = len(cases)
    return dict(total=n, correct=correct, rejected=rejected, accuracy=correct/n,
                rejection=rejected/n, confusion=dict(errors), p50_ms=float(np.median(elapsed)),
                p95_ms=float(np.percentile(elapsed, 95)), template_classes=len(set(templates.codes)))


if __name__ == "__main__":
    parser = ArgumentParser()
    parser.add_argument("--labels", type=Path)
    args = parser.parse_args()
    if args.labels:
        print(json.dumps(evaluate(json.loads(args.labels.read_bytes()))))
    else:
        info, images = read_batch()
        print(json.dumps(info))
