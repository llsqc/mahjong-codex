"""Public regions only. All geometry is in the seated player's upright view."""
from dataclasses import dataclass

import cv2
import numpy as np

from src.domain import Observation, Tile
from src.domain.state import validate_move
from src.vision.regions import Scan

REGIONS = tuple(f"{kind}_{i}" for kind in ("river", "meld") for i in range(4)) + ("dora",)


@dataclass(frozen=True)
class Face:
    x: int
    bottom: int
    width: int
    sideways: bool
    tile: str
    confidence: float


def require(condition):
    if not condition:
        raise ValueError("ambiguous table")


def mask_quality(image):
    """Return the black fraction and an optional reason to withhold a crop."""
    h, w = image.shape[:2]
    black_mask = (~image.any(axis=2)).astype(np.uint8)
    black = np.count_nonzero(black_mask)
    if black == w * h:
        return 1., "masked"
    block = min(8, h, w)
    if black >= block**2 and cv2.erode(
            black_mask, np.ones((block, block), np.uint8),
            borderType=cv2.BORDER_CONSTANT, borderValue=0).any():
        return black / (w*h), "partial"
    return black / (w*h), None


class Faces:
    """One scale and background per ROI. Templates include the whole upright face."""

    def __init__(self, templates, background):
        require(bool(templates))
        self.templates = {}
        self.height, self.width = next(iter(templates.values())).shape[:2]
        require(self.height > self.width >= 8)
        for name, image in templates.items():
            if name != "back":
                Tile(name)
            require(image.shape == (self.height, self.width, 3) and image.dtype == np.uint8)
            self.templates[name] = image.copy()
        self.background = np.array(background, dtype=np.int16)
        require(self.background.shape == (3,) or
                (self.background.ndim == 3 and self.background.shape[2] == 3))

    def detect(self, image):
        require(self.background.shape in ((3,), image.shape))
        require(max(image.shape[:2]) >= self.height and min(image.shape[:2]) >= self.width)
        require(mask_quality(image)[1] is None)
        difference = np.abs(image.astype(np.int16) - self.background)
        mask = np.any(difference > 24, axis=2)
        # No component above threshold does not establish a known empty region.
        if not mask.any():
            require(not difference.any())
            return []
        stats = cv2.connectedComponentsWithStats(mask.astype(np.uint8))[2]
        faces = []
        for x, y, w, h, area in stats[1:].tolist():
            side = w > h
            a, b = sorted((w, h))
            require(abs(a - self.width) <= self.width * .08 and
                    abs(b - self.height) <= self.height * .08 and area >= .85 * w * h)
            crop = image[y:y+h, x:x+w]
            choices = (np.rot90(crop), np.rot90(crop, -1)) if side else (crop,)
            scores = {}
            for upright in choices:
                sample = cv2.resize(upright, (self.width, self.height))
                for tile, template in self.templates.items():
                    diff = cv2.absdiff(sample, template)
                    error = float(np.mean(diff)) / 255
                    # A patch of occlusion must not disappear in a global average.
                    peak = cv2.blur(diff, (self.width // 4, self.height // 4)).max()
                    if peak <= 75:
                        scores[tile] = min(scores.get(tile, 1.), error)
            ranked = sorted((error, tile) for tile, error in scores.items())
            require(ranked and ranked[0][0] <= .045)
            error, tile = ranked[0]
            require(len(ranked) == 1 or ranked[1][0] - error >= .008)
            faces.append(Face(x, y+h, w, side, tile, 1 - error))
        return faces


def river(faces, width):
    rows = []
    for face in sorted(faces, key=lambda f: f.bottom):
        require(face.tile != "back")
        if not rows or face.bottom - rows[-1][0].bottom > width * .25:
            if rows:
                require(len(rows[-1]) == 6)
            rows.append([])
        rows[-1].append(face)
    ordered = []
    for row in rows:
        row.sort(key=lambda f: f.x)
        for left, right in zip(row, row[1:]):
            require(0 <= right.x - left.x - left.width < width * .65)
        if ordered:
            require(abs(row[0].x - ordered[0].x) <= width * .5)
        ordered.extend(row)
    sideways = [i for i, f in enumerate(ordered) if f.sideways]
    require(len(sideways) <= 1)
    return dict(discards=[dict(tile=f.tile) for f in ordered],
                riichi_index=sideways[0] if sideways else None)


def group_move(actor, group, stack):
    tiles = [f.tile for f in group]
    sides = [i for i, f in enumerate(group) if f.sideways]
    if not sides:
        require(len(tiles) == 4 and stack is None)
        if tiles[0] == tiles[3] == "back":
            base = Tile(tiles[1]).base
            # A hidden five may be red. Never guess the consumed identities.
            require(base == Tile(tiles[2]).base and base not in ("5p", "5m", "5s"))
            tiles = [base] * 4
        move = dict(kind="ankan", consumed=tiles)
    else:
        require(len(sides) == 1 and len(group) in (3, 4))
        i = sides[0]
        offset = -1 if i == 0 else 1 if i == len(group)-1 else 2
        target = (actor + offset) % 4
        if stack:
            require(len(group) == 3 and abs(stack.x-group[i].x) <= 2)
            move = dict(kind="kakan", tile=stack.tile, consumed=tiles, target=target)
        else:
            called = tiles.pop(i)
            same = all(Tile(t).base == Tile(called).base for t in tiles)
            kind = "daiminkan" if len(group) == 4 else ("pon" if same else "chi")
            move = dict(kind=kind, tile=called, consumed=tiles, target=target)
    validate_move(move, actor, meld=True)
    return move


def melds(actor, faces, width):
    if not faces:
        return []
    baseline = max(f.bottom for f in faces)
    groups, upper = [], []
    for f in sorted(faces, key=lambda f: f.x):
        if baseline - f.bottom > width * .25:
            require(f.sideways and width <= baseline - f.bottom <= width * 1.5)
            upper.append(f)
            continue
        if not groups or f.x - previous.x - previous.width > width * .4:
            groups.append([])
        groups[-1].append(f)
        previous = f
    require(len(groups) <= 4)
    moves = []
    for group in groups:
        stacks = [s for s in upper if any(abs(f.x-s.x) <= 2 for f in group)]
        require(len(stacks) <= 1)
        stack = stacks[0] if stacks else None
        if stack:
            upper.remove(stack)
        moves.append(group_move(actor, group, stack))
    require(not upper)
    return moves


def read_region(name, pixels, model):
    seat = 0 if name == "dora" else int(name[-1])
    faces = model.detect(np.rot90(pixels, -seat))
    if name.startswith("river"):
        value = river(faces, model.width)
    elif name.startswith("meld"):
        value = melds(seat, faces, model.width)
    else:
        require(1 <= len(faces) <= 5 and not any(f.sideways for f in faces))
        require(max(f.bottom for f in faces) - min(f.bottom for f in faces) <= model.width * .25)
        value = [f.tile for f in sorted(faces, key=lambda f: f.x) if f.tile != "back"]
        require(value)
    return value, min((f.confidence for f in faces), default=1.)


class TableReader:
    """One instance per template pack. Invalid scan returns no observations."""

    def __init__(self, models):
        self.models = dict(models)
        self.version = None
        self.cache = {}

    def read(self, scan: Scan):
        if scan.full or not scan.calibration_id or self.version != scan.calibration_id:
            self.cache.clear()
        self.version = scan.calibration_id
        if not self.version:
            return {}
        result = {}
        for name in REGIONS:
            region = scan.regions.get(name)
            if region is None or name in scan.pending or self.models.get(name) is None:
                self.cache.pop(name, None)
            elif name in scan.refresh or name not in self.cache:
                try:
                    self.cache[name] = read_region(name, region.pixels, self.models[name])
                except ValueError:
                    self.cache[name] = None, 0.
            value, score = self.cache.get(name, (None, 0.))
            result[name] = Observation(dict(frame_seq=scan.frame_seq, region=name,
                                            calibration_id=self.version, value=value,
                                            confidence=min(score, scan.confidence)))
        return result


def called_discard(before, after, caller):
    """Link one observed call within a hand. Return a patch for 014's history only.

    Never append this patch to the current visible river. A pon upgraded to kakan
    replaces the group and cannot generate a second call.
    """
    key = f"meld_{caller}"
    if key not in before or key not in after:
        return None
    old, new = before[key], after[key]
    if (old.value is None or new.value is None or old.calibration_id != new.calibration_id
            or old.frame_seq >= new.frame_seq):
        return None
    remaining = list(new.value)
    for move in old.value:
        if move not in remaining:
            return None
        remaining.remove(move)
    if len(remaining) != 1 or remaining[0]["kind"] not in ("pon", "chi", "daiminkan"):
        return None
    move = remaining[0]
    source = move["target"]
    name = f"river_{source}"
    if name not in before or name not in after:
        return None
    left, right = before[name], after[name]
    if (left.value is None or right.value is None or left.frame_seq != old.frame_seq
            or right.frame_seq != new.frame_seq or
            left.calibration_id != old.calibration_id or right.calibration_id != new.calibration_id):
        return None
    prior = left.value["discards"]
    if prior and prior[-1]["tile"] == move["tile"] and prior[:-1] == right.value["discards"]:
        return dict(source=source, visible_index=len(prior)-1,
                    discard=dict(tile=move["tile"], called_by=caller))
    return None
