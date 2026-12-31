"""Read stable TASK-010 crops locally. One Hud per source and template set."""
import re

import cv2
import numpy as np

from src.domain import Observation
from src.vision.regions import Scan

SCORES = tuple(f"score_{i}" for i in range(4))
REGIONS = ("center", *SCORES, "buttons", "timer")
UNKNOWN = (None, 0.0)
MIN_CONFIDENCE = .90
MAX_TIMER_AGE_MS = 1000
BUTTONS = {"chi", "pon", "kan", "riichi", "ron", "tsumo", "pass"}


def _mask(image):
    gray = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY)
    if int(gray.max()) - int(gray.min()) < 45:
        return np.zeros_like(gray)
    return cv2.threshold(gray, 0, 255, cv2.THRESH_BINARY | cv2.THRESH_OTSU)[1]


def _tight(mask):
    x, y, w, h = cv2.boundingRect(mask)
    return mask[y:y+h, x:x+w]


def _templates(bank, allowed):
    result = {}
    for key, image in bank.items():
        glyph = _tight(_mask(image))
        if key not in allowed or not glyph.size or glyph.min() == 255:
            raise ValueError("invalid HUD template")
        result[key] = glyph
    return result


def _best(matches, threshold):
    ranked = sorted(matches, key=lambda pair: pair[1], reverse=True)
    if not ranked or ranked[0][1] < threshold:
        return UNKNOWN
    if len(ranked) > 1 and ranked[0][1] - ranked[1][1] < .04:
        return UNKNOWN
    return ranked[0]


def _search(mask, bank):
    for label, glyph in bank.items():
        h, w = glyph.shape
        if h <= mask.shape[0] and w <= mask.shape[1]:
            result = cv2.matchTemplate(mask, glyph, cv2.TM_CCOEFF_NORMED)
            _, score, _, (x, y) = cv2.minMaxLoc(result)
            yield label, min(score, 1.0), (x, y, w, h)


def _digit(mask, glyph):
    # Scale one isolated symbol, penalizing incompatible aspect ratios.
    h, w = mask.shape
    gh, gw = glyph.shape
    ratio = w * gh / (h * gw)
    if not .72 <= ratio <= 1.4:
        return 0.
    resized = cv2.resize(mask, (gw, gh), interpolation=cv2.INTER_AREA)
    return 1 - float(cv2.norm(resized, glyph, cv2.NORM_L1)) / (255 * gw * gh)


class Templates:
    """Bright BGR labels on dark backgrounds, in calibrated orientation and scale."""

    def __init__(self, *, digits=None, rounds=None, formats=None, buttons=None,
                 idle=None, score_turns=None):
        # Only use externally confirmed counterclockwise quarter turns.
        self.score_turns = dict(score_turns or {})
        if any(k not in SCORES or type(v) is not int or v not in range(4)
               for k, v in self.score_turns.items()):
            raise ValueError("score orientation")
        self.digits = _templates(digits or {}, set("0123456789-"))
        self.rounds = _templates(rounds or {}, {(w, i) for w in "ESWN" for i in range(1, 5)})
        self.formats = _templates(formats or {}, {"east_only", "hanchan"})
        self.buttons = _templates(buttons or {}, BUTTONS)
        self.idle = None if idle is None else idle.copy()

    def number(self, image, timer):
        mask = _mask(image)
        columns = mask.any(axis=0)
        edges = np.flatnonzero(np.diff(np.r_[False, columns, False]))
        if not 0 < len(edges) <= (4 if timer else 14):
            return UNKNOWN
        text, confidence = "", 1.
        for left, right in edges.reshape(-1, 2):
            part = _tight(mask[:, left:right])
            label, score = _best(((k, _digit(part, g)) for k, g in self.digits.items()), .88)
            if label is None:
                return UNKNOWN
            text += label
            confidence = min(confidence, score)
        if not re.fullmatch(r"[0-9]{1,2}" if timer else r"-?[0-9]{1,6}", text):
            return UNKNOWN
        return int(text), confidence

    def actions(self, image):
        if self.idle is not None and np.array_equal(image, self.idle):
            return [], 1.
        mask = _mask(image)
        hits = sorted((box, label, score) for label, score, box in _search(mask, self.buttons)
                      if score >= .9)
        if not hits:
            return UNKNOWN
        end = 0
        for (x, y, w, h), _, _ in hits:
            if x < end:
                return UNKNOWN
            mask[y:y+h, x:x+w] = 0
            end = x + w
        if mask.any():  # partial or duplicate button set
            return UNKNOWN
        return [k for _, k, _ in hits], min(s for _, _, s in hits)

    def read(self, region, image):
        if region == "center":
            mask = _mask(image)
            def find(bank):
                return _best(((k, s) for k, s, _ in _search(mask, bank)), .92)

            pair, score = find(self.rounds)
            wind, number = pair or (None, None)
            return {"match_format": find(self.formats), "round_wind": (wind, score),
                    "round_number": (number, score)}
        if region == "buttons":
            return {region: self.actions(image)}
        if turns := self.score_turns.get(region):
            image = np.ascontiguousarray(np.rot90(image, turns))
        return {region: self.number(image, region == "timer")}


class Hud:
    """Supply capture time in ms and the pinned batch ID for shared replays."""

    def __init__(self, templates: Templates, *, live_clock=False):
        self._live_clock = live_clock is True
        self.templates = templates
        self.reset()

    def reset(self):
        self._version = self._last = self._clock = self._actions = None
        self._cache = {}
        self._deadline = self._limit = self._tick_ms = None

    def deadline_ms(self, now_ms: int) -> int | None:
        """Optional game expiry estimate, only for the latest live observation."""
        if self._deadline is None or type(now_ms) is not int:
            return None
        age = now_ms - self._tick_ms
        if self._last[1] <= now_ms < self._deadline and age < MAX_TIMER_AGE_MS:
            return self._deadline
        return None

    def observe(self, scan: Scan, captured_ms: int, batch_id=None) -> dict[str, Observation]:
        self._deadline = None
        if (scan.reason or not scan.calibration_id
                or type(captured_ms) is not int or captured_ms < 0):
            self.reset()
            return {}
        version = batch_id, scan.calibration_id
        if version != self._version:
            self.reset()
        if self._last:
            seq, stamp = self._last
            if scan.frame_seq <= seq or captured_ms < stamp:
                self._cache.clear()
                return {}
            if scan.frame_seq != seq + 1:
                self.reset()
        self._last = scan.frame_seq, captured_ms
        self._version = version
        values = {}
        for name in REGIONS:
            if name not in scan.regions or name in scan.pending:
                self._cache.pop(name, None)
                continue
            if scan.full or name in scan.refresh or name not in self._cache:
                self._cache[name] = self.templates.read(name, scan.regions[name].pixels)
            values.update(self._cache[name])

        actions = values.get("buttons", UNKNOWN)[0]
        if min(scan.confidence, values.get("buttons", UNKNOWN)[1]) < MIN_CONFIDENCE:
            actions = None
        if actions is not None and actions != self._actions:
            if not actions or not self._actions:
                self._limit = self._clock = None
            self._actions = actions
        seconds, quality = values.get("timer", UNKNOWN)
        if (min(quality, scan.confidence) < MIN_CONFIDENCE or actions == []
                or (actions is None and (self._live_clock or self._actions
                    or "buttons" in scan.pending or "buttons" in scan.regions))):
            values["timer"] = UNKNOWN
        elif seconds is not None:
            # Integer rounding can shift the apparent expiry by one tick.
            # Compare to the first sample too, so successive drops cannot drift.
            expiry = captured_ms + seconds * 1000
            if self._clock is None:
                self._tick_ms = captured_ms
                self._clock = seconds, expiry
            else:
                old, initial = self._clock
                if seconds > old or expiry < initial - 1000 or (
                        seconds > 0 and expiry > initial + 1200):
                    values["timer"] = UNKNOWN
                else:
                    if seconds < old:
                        self._tick_ms = captured_ms
                    self._clock = seconds, initial

        # A later sample may shorten the estimate, never restart the countdown.
        if self._live_clock and actions and values.get("timer", UNKNOWN)[0] is not None:
            estimate = captured_ms + seconds * 1000
            self._limit = estimate if self._limit is None else min(self._limit, estimate)
            if seconds > 0 and captured_ms < self._limit:
                self._deadline = self._limit

        output = {}
        for key in ("match_format", "round_wind", "round_number", *SCORES, "buttons", "timer"):
            value, confidence = values.get(key, UNKNOWN)
            output[key] = Observation(dict(frame_seq=scan.frame_seq, region=key, value=value,
                                           confidence=min(confidence, scan.confidence),
                                           calibration_id=batch_id or scan.calibration_id))
        return output
