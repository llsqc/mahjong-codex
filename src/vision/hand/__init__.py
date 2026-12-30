"""Upright, tightly calibrated Steam hand and optional draw slots."""
from collections import Counter

import cv2
import numpy as np

from src.domain import Observation, Tile
from src.vision.regions import Scan


def split_row(image, count):
    """Use edge rounding for equally spaced slots, excluding the draw gap."""
    if count not in (1, 4, 7, 10, 13) or image.shape[1] < count * 6:
        raise ValueError("slots")
    edges = [round(i * image.shape[1] / count) for i in range(count + 1)]
    return [image[:, a:b] for a, b in zip(edges, edges[1:])]


def feature(image):
    if (image.dtype != np.uint8 or image.ndim != 3 or image.shape[2] != 3
            or min(image.shape[:2]) < 6):
        raise ValueError("tile image")
    # Keep BGR, since red and regular fives may share the same glyph.
    return cv2.resize(image, (24, 32), interpolation=cv2.INTER_AREA).astype(np.float32)


class Templates:
    """One or more labeled upright crops per code. Scores are similarities."""
    def __init__(self, samples, *, threshold=0.92, margin=0.018):
        self.codes = []
        vectors = []
        for code, crop in samples:
            self.codes.append(Tile(code))
            vectors.append(feature(crop))
        if len(set(self.codes)) < 2 or not (0 < threshold <= 1 and 0 < margin <= 1):
            raise ValueError("templates")
        self.bank = np.stack(vectors)
        self.threshold, self.margin = threshold, margin

    def match(self, image):
        delta = self.bank - feature(image)
        scores = 1 - np.sqrt(np.mean(delta * delta, axis=(1, 2, 3))) / 255
        best = {}
        for code, score in zip(self.codes, scores):
            best[code] = max(best.get(code, 0), float(score))
        first, second = sorted(best, key=best.get, reverse=True)[:2]
        score = best[first]
        if score < self.threshold or score - best[second] < self.margin:
            return None, 0.0
        return first, score


class HandReader:
    """One per layout and batch. Feed scans from SteamRegions(stable_frames>=2)."""
    def __init__(self, templates, calibration_id, *, count=13, draw=True):
        if count not in (1, 4, 7, 10, 13) or not calibration_id:
            raise ValueError("layout")
        self.templates = templates
        self.batch = calibration_id
        self.count, self.draw = count, draw
        self.previous = None
        self.cache = {}

    def read(self, scan: Scan):
        names = ("hand", "draw") if self.draw else ("hand",)
        key = (scan.calibration_id, scan.frame_seq)
        if self.previous != (scan.calibration_id, scan.frame_seq - 1) or scan.full:
            self.cache.clear()
        self.previous = key

        def observation(name, value=None, score=0.0):
            return Observation(dict(frame_seq=scan.frame_seq, region=name, value=value,
                                    confidence=score, calibration_id=self.batch))

        def reject():
            self.cache.clear()
            return tuple(observation(name) for name in ("hand", "draw"))

        if (scan.reason or not scan.calibration_id or not 0 < scan.confidence <= 1
                or any(n in scan.pending or n not in scan.regions for n in names)
                or (not self.draw and ("draw" in scan.regions or "draw" in scan.pending))):
            return reject()
        tiles, confidence = [], scan.confidence
        for name in names:
            if name in scan.refresh or name not in self.cache:
                try:
                    slots = split_row(scan.regions[name].pixels, self.count if name == "hand" else 1)
                    self.cache[name] = [self.templates.match(slot) for slot in slots]
                except ValueError:
                    return reject()
            for tile, score in self.cache[name]:
                if tile is None:
                    return reject()
                tiles.append(tile)
                confidence = min(confidence, score)
        if (max(Counter(t.base for t in tiles).values()) > 4
                or any(tiles.count(red) > 1 for red in ("0m", "0p", "0s"))):
            return reject()
        return (observation("hand", tiles, confidence),
                observation("draw", tiles[-1], confidence) if self.draw else observation("draw"))
