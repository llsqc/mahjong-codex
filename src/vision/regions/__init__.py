"""Steam client-local region tracking. No capture, recognition or I/O."""
from collections.abc import Callable, Mapping
from dataclasses import dataclass, field
from types import MappingProxyType

import numpy as np

from src.capture import Frame, Rect, table_rect


@dataclass(frozen=True)
class Anchor:
    """Located table bounds relative to the captured image."""
    rect: Rect
    confidence: float


def corner_locator(top_left: tuple[int, int, int], bottom_right: tuple[int, int, int]):
    """Locate two distinct solid BGR corner markers, rejecting ambiguous matches."""
    if top_left == bottom_right:
        raise ValueError("distinct markers required")

    def locate(image: np.ndarray) -> Anchor | None:
        boxes = []
        for color in (top_left, bottom_right):
            mask = image[:, :, 0] == color[0]
            for channel in (1, 2):
                mask &= image[:, :, channel] == color[channel]
            ys, xs = np.nonzero(mask)
            if not xs.size:
                return None
            l, r = int(xs.min()), int(xs.max()) + 1
            t, b = int(ys.min()), int(ys.max()) + 1
            if xs.size != (r - l) * (b - t):
                return None
            boxes.append((l, t, r, b))
        x, y, right, bottom = boxes[0]
        left, top, r, b = boxes[1]
        if right > left or bottom > top:
            return None
        return Anchor((x, y, r - x, b - y), 1.0)

    return locate


@dataclass(frozen=True)
class Region:
    local: Rect
    screen: Rect
    pixels: np.ndarray = field(repr=False, compare=False)


@dataclass(frozen=True)
class Scan:
    frame_seq: int
    calibration_id: str | None
    confidence: float
    full: bool
    regions: Mapping[str, Region]
    refresh: tuple[str, ...]
    pending: tuple[str, ...]
    reason: str = ""


def _rect_ok(rect):
    return (isinstance(rect, tuple) and len(rect) == 4
            and all(type(n) is int for n in rect) and min(rect[2:]) > 0)


class SteamRegions:
    """One tracker per source. Clear downstream values for pending or invalid regions."""

    def __init__(self, base: tuple[int, int], layout: Mapping[str, Rect],
                 locate: Callable[[np.ndarray], Anchor | None], *,
                 full_interval=30, stable_frames=2, min_confidence=0.9):
        if (len(base) != 2 or not _rect_ok((0, 0, *base)) or not layout
                or not 0 < min_confidence <= 1
                or any(type(n) is not int or n < 1 for n in (full_interval, stable_frames))):
            raise ValueError("configuration")
        for name, rect in layout.items():
            if not isinstance(name, str) or not name.strip() or not _rect_ok(rect):
                raise ValueError("region")
            table_rect((0, 0, *base), rect, base)
        self._base = tuple(base)
        self._layout = dict(layout)
        self._locate = locate
        self._interval = full_interval
        self._stable = stable_frames
        self._threshold = min_confidence
        self._version = 0
        self._seq = self._stamp = -1
        self.invalidate()

    def invalidate(self):
        """Force reacquisition, e.g. after a call or a state inconsistency."""
        self._geometry = None
        self._cache = {}
        self._age = 0

    def scan(self, frame: Frame) -> Scan:
        def reject(reason):
            self.invalidate()
            return Scan(frame.seq, None, 0.0, False, {}, (), (), reason)

        if frame.valid is not True:
            # Keep ordering across capture loss without inspecting geometry or pixels.
            if type(frame.seq) is int and frame.seq > self._seq:
                self._seq = frame.seq
                if type(frame.captured_ms) is int:
                    self._stamp = max(self._stamp, frame.captured_ms)
            return reject(frame.reason or "invalid")
        if (type(frame.seq) is not int or type(frame.captured_ms) is not int
                or frame.seq <= self._seq or frame.captured_ms < max(0, self._stamp)):
            return reject("order")
        if frame.seq != self._seq + 1:
            self.invalidate()
        self._seq, self._stamp = frame.seq, frame.captured_ms
        image = frame.pixels
        if (not _rect_ok(frame.rect) or type(frame.dpi) is not int or frame.dpi <= 0
                or not isinstance(image, np.ndarray) or image.dtype != np.uint8
                or image.shape != (frame.rect[3], frame.rect[2], 3)):
            return reject("geometry")

        sx, sy, width, height = frame.rect
        anchor = self._locate(image)
        if (anchor is None or not self._threshold <= anchor.confidence <= 1
                or not _rect_ok(anchor.rect)):
            return reject("anchor")
        x, y, w, h = anchor.rect
        if x < 0 or y < 0 or x + w > width or y + h > height:
            return reject("anchor")
        geometry = (frame.rect, frame.dpi, anchor.rect)
        if geometry != self._geometry:
            self.invalidate()
            self._version += 1
            self._geometry = geometry

        full = self._age == 0
        self._age = (self._age + 1) % self._interval
        regions, refresh, pending = {}, [], []
        for name, box in self._layout.items():
            try:
                local = table_rect(anchor.rect, box, self._base)
            except ValueError:  # rounded edges collapsed at this scale
                return reject("scale")
            l, t, rw, rh = local
            crop = image[t:t + rh, l:l + rw]
            previous, count = self._cache.get(name, (None, 0))
            if previous is None or not np.array_equal(crop, previous.pixels):
                count = 0
            if full or count == 0:
                # Immutable snapshot even when the capture buffer is reused.
                pixels = np.frombuffer(crop.tobytes(), dtype=np.uint8).reshape(crop.shape)
                previous = Region(local, (sx + l, sy + t, rw, rh), pixels)
            count += 1
            self._cache[name] = previous, count
            if count < self._stable:
                pending.append(name)
            else:
                regions[name] = previous
                if full or count == self._stable:
                    refresh.append(name)
        return Scan(frame.seq, f"steam-{self._version}", anchor.confidence, full,
                    MappingProxyType(regions), tuple(refresh), tuple(pending))
