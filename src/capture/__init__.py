"""Frame v1. Rectangles are physical screen (left, top, width, height)."""
from dataclasses import dataclass, field
from time import monotonic_ns
from typing import Callable, Iterable

import numpy as np

Rect = tuple[int, int, int, int]
EMPTY = (0, 0, 0, 0)


@dataclass(frozen=True)
class Frame:
    seq: int
    captured_ms: int
    rect: Rect
    dpi: int
    pixels: np.ndarray | None = field(repr=False)
    valid: bool
    reason: str = ""


@dataclass(frozen=True)
class Sample:
    """BGR surface, its screen bounds and client area in the same coordinates."""
    pixels: np.ndarray | None = field(default=None, repr=False)
    bounds: Rect = EMPTY
    client: Rect = EMPTY
    dpi: int = 0
    reason: str = ""


def table_rect(client: Rect, region: Rect | None, base: tuple[int, int] | None):
    """Scale client-local calibration by edges, avoiding cumulative rounding."""
    x, y, w, h = client
    if w <= 0 or h <= 0:
        raise ValueError("client")
    if region is None:
        return client
    a, b, rw, rh = region
    bw, bh = base or (w, h)
    if not (0 <= a < a + rw <= bw and 0 <= b < b + rh <= bh):
        raise ValueError("region")
    l, t = round(a*w/bw), round(b*h/bh)
    r, d = round((a+rw)*w/bw), round((b+rh)*h/bh)
    if r <= l or d <= t:
        raise ValueError("region")
    return x+l, y+t, r-l, d-t


class Source:
    def __init__(self, region=None, base=None, clock: Callable = monotonic_ns):
        self.region, self.base = region, base
        self.clock = clock
        self.closed = False
        self.seq = 0

    def _sample(self) -> Sample:
        raise NotImplementedError

    def read(self) -> Frame:
        s = Sample(reason="closed") if self.closed else self._sample()
        self.seq += 1
        stamp = self.clock() // 1_000_000
        rect = EMPTY

        def invalid(reason):
            return Frame(self.seq, stamp, rect, s.dpi, None, False, reason)

        if s.reason:
            return invalid(s.reason)
        try:
            rect = table_rect(s.client, self.region, self.base)
        except ValueError:
            return invalid("region")
        x, y, w, h = rect
        sx, sy, sw, sh = s.bounds
        i, j = x-sx, y-sy
        p = s.pixels
        if (s.dpi <= 0 or not isinstance(p, np.ndarray) or p.dtype != np.uint8
                or p.shape != (sh, sw, 3) or i < 0 or j < 0
                or i+w > sw or j+h > sh):
            return invalid("geometry")
        crop = p[j:j+h, i:i+w]
        if crop.max() <= 3:
            return invalid("black")
        return Frame(self.seq, stamp, rect, s.dpi, crop.copy(), True)

    def close(self):
        self.closed = True


class ReplaySource(Source):
    def __init__(self, samples: Iterable[Sample], **kwargs):
        super().__init__(**kwargs)
        self.samples = iter(samples)

    def _sample(self):
        return next(self.samples, Sample(reason="eof"))

    def close(self):
        super().close()
        self.samples = iter(())
