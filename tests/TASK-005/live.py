"""Read-only Steam probe. Supply the verified process and window IDs."""
import argparse
from collections import Counter
from statistics import median
from time import perf_counter, sleep

import numpy as np

from src.capture.windows import (WindowSource, client_rect, dpi, identify,
                                 physical, screen, w)


def check_frame(frame, hwnd, inset):
    with physical():
        r, p = w.RECT(), w.POINT()
        if not client_rect(hwnd, r) or not screen(hwnd, p):
            raise RuntimeError("client unavailable")
        width, height = r.right, r.bottom
        expected = (p.x, p.y, width, height)
        if inset:
            expected = (p.x + width//4, p.y + height//4, width//2, height//2)
        if frame.rect != expected or frame.dpi != dpi(hwnd):
            raise RuntimeError("geometry changed or incorrect")
    pixels = frame.pixels
    if (pixels.shape != (expected[3], expected[2], 3)
            or pixels.dtype != np.uint8 or not pixels.flags.owndata
            or pixels.max() <= 3 or pixels.min() == pixels.max()):
        raise RuntimeError("invalid pixels")


def run(target, count, wait):
    source = WindowSource(target)
    reasons = Counter()
    times = []
    previous = last = None
    deadline = perf_counter() + wait
    try:
        while len(times) < count and perf_counter() < deadline:
            start = perf_counter()
            frame = source.read()
            elapsed = (perf_counter() - start)*1000
            if frame.seq != sum(reasons.values()) + 1 or (
                    previous is not None and frame.captured_ms < previous):
                raise RuntimeError("sequence or clock")
            previous = frame.captured_ms
            reason = frame.reason or "ok"
            reasons[reason] += 1
            if reasons[reason] == 1 or reason != last:
                print(frame.seq, reason, frame.rect[2:], frame.dpi, round(elapsed, 2))
            last = reason
            if frame.valid:
                check_frame(frame, target.hwnd, False)
                times.append(elapsed)
            elif frame.pixels is not None:
                raise RuntimeError("pixels on failure")
            elif source.failure:
                break
            else:
                sleep(.5)
    finally:
        source.close()
        print(dict(reasons))
    if len(times) > 1:
        warm = sorted(times[1:])
        print("warm min/median/p95/max ms", *(round(v, 2) for v in
              (warm[0], median(warm), warm[(95*len(warm)-1)//100], warm[-1])))
    if len(times) != count:
        raise SystemExit("incomplete")
    width, height = frame.rect[2:]
    inset = WindowSource(target, region=(width//4, height//4, width//2, height//2),
                         base=(width, height))
    try:
        crop = inset.read()
        if not crop.valid:
            raise SystemExit(crop.reason)
        check_frame(crop, target.hwnd, True)
        print("center ok", crop.rect[2:], crop.dpi)
    finally:
        inset.close()


def monitor(target, wait):
    source = WindowSource(target)
    counts = Counter()
    last = None
    end = perf_counter() + wait
    try:
        while perf_counter() < end:
            frame = source.read()
            state = (frame.reason or "ok", frame.dpi, frame.rect[2:], frame.pixels is None)
            counts[state] += 1
            if state != last:
                print(frame.seq, state)
                last = state
            if source.failure:
                break
            sleep(.25)
    finally:
        source.close()
        print(counts)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("pid", type=int)
    parser.add_argument("hwnd", type=lambda v: int(v, 0))
    parser.add_argument("--count", type=int, default=30)
    parser.add_argument("--wait", type=float, default=60)
    parser.add_argument("--monitor", action="store_true")
    args = parser.parse_args()
    target = identify(args.hwnd)
    if target.pid != args.pid or args.count < 1:
        parser.error("verify selection and count")
    if args.monitor:
        monitor(target, args.wait)
    else:
        run(target, args.count, args.wait)
