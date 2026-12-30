"""Synthetic markers and layout only. No game assets."""
from dataclasses import replace
import unittest

import numpy as np

from src.capture import ReplaySource, Sample
from src.domain import Observation
from src.vision.regions import Anchor, SteamRegions, corner_locator

BASE = (160, 90)
LAYOUT = {
    "hand": (20, 76, 100, 12), "draw": (124, 76, 8, 12),
    "buttons": (105, 60, 45, 9), "clock": (140, 45, 10, 10),
    "scores": (68, 39, 24, 12), "dora": (10, 6, 30, 8),
    "river.bottom": (60, 52, 40, 15), "river.top": (60, 23, 40, 15),
    "river.left": (45, 28, 14, 34), "river.right": (101, 28, 14, 30),
    "meld.bottom": (134, 76, 24, 12), "meld.top": (62, 2, 36, 10),
    "meld.left": (2, 19, 10, 40), "meld.right": (148, 3, 10, 40),
}
TL, BR = (1, 2, 250), (249, 4, 5)
locate = corner_locator(TL, BR)


def tracker(**kwargs):
    return SteamRegions(BASE, LAYOUT, locate, **kwargs)


def sample(size=BASE, offset=(5, 7), origin=(-450, -20), dpi=144, padding=(20, 20)):
    w, h = size
    cw, ch = w + padding[0], h + padding[1]
    x, y = origin
    surface = np.full((ch + 8, cw + 6, 3), 255, np.uint8)
    client = surface[4:4 + ch, 3:3 + cw]
    client[:] = 15
    l, t = offset
    table = client[t:t + h, l:l + w]
    table[:] = (40, 90, 50)
    table[:2, :2] = TL
    table[-2:, -2:] = BR
    for i, (a, b, rw, rh) in enumerate(LAYOUT.values(), 1):
        table[round(b*h/90):round((b+rh)*h/90),
              round(a*w/160):round((a+rw)*w/160)] = (i, 120, 200)
    return Sample(surface, (x-3, y-4, cw+6, ch+8), (x, y, cw, ch), dpi)


def source(*samples):
    return ReplaySource(samples, clock=lambda: 100_000_000)


class RegionsTest(unittest.TestCase):
    def test_physical_coordinates_and_dpi(self):
        for size, dpi, hand in [((160, 90), 96, (25, 83, 100, 12)),
                                ((320, 180), 144, (45, 159, 200, 24)),
                                ((240, 135), 192, (35, 121, 150, 18)),
                                ((257, 123), 120, (37, 111, 161, 16))]:
            with self.subTest(size=size):
                f = source(sample(size, dpi=dpi, padding=(70, 45))).read()
                s = tracker(stable_frames=1).scan(f)
                self.assertEqual(s.regions["hand"].local, hand)
                l, t, w, h = hand
                self.assertEqual(s.regions["hand"].screen, (l-450, t-20, w, h))
                for i, name in enumerate(LAYOUT, 1):
                    self.assertTrue(np.all(s.regions[name].pixels == (i, 120, 200)))
                obs = Observation(dict(frame_seq=s.frame_seq, region="hand", value=None,
                                       calibration_id=s.calibration_id, confidence=s.confidence))
                self.assertIsNone(obs.value)

    def test_recovery(self):
        bad = [Sample(reason="occluded"), Sample(reason="minimized"), sample(), sample()]
        bad[2].pixels[:] = 0
        bad[3].pixels[:] = 33
        for gap, reason in zip(bad, ["occluded", "minimized", "black", "anchor"]):
            with self.subTest(reason=reason):
                stream = source(sample(), sample(), gap, sample(), sample())
                tr = tracker()
                self.assertTrue(tr.scan(stream.read()).full)
                before = tr.scan(stream.read())
                self.assertEqual(set(before.refresh), set(LAYOUT))
                invalid = tr.scan(stream.read())
                self.assertEqual(invalid.reason, reason)
                self.assertIsNone(invalid.calibration_id)
                self.assertFalse(invalid.regions)
                after = tr.scan(stream.read())
                self.assertTrue(after.full)
                self.assertNotEqual(after.calibration_id, before.calibration_id)
                self.assertEqual(set(after.pending), set(LAYOUT))
                self.assertEqual(set(tr.scan(stream.read()).refresh), set(LAYOUT))
                self.assertEqual(tr.scan(stream.read()).reason, "eof")

    def test_geometry_and_explicit_invalidation(self):
        stream = source(sample(), sample(dpi=96), sample(dpi=96, origin=(10, 10)),
                        sample(dpi=96, origin=(10, 10), offset=(1, 1)),
                        sample((300, 150), (1, 1), (10, 10), 96))
        tr = tracker(stable_frames=1)
        for i in range(1, 6):
            f = stream.read()
            s = tr.scan(f)
            self.assertTrue(s.full)
            self.assertEqual(s.calibration_id, f"steam-{i}")
            self.assertEqual(set(s.refresh), set(LAYOUT))
        tr.invalidate()
        self.assertEqual(tr.scan(replace(f, seq=6)).calibration_id, "steam-6")
        self.assertTrue(tr.scan(replace(f, seq=8)).full)

    def test_stability_periodic_and_reused_buffer(self):
        tr = tracker(full_interval=4)
        f = source(sample()).read()
        tr.scan(f)
        initial = tr.scan(replace(f, seq=2))
        f.pixels[83, 25, 2] += 1
        s = tr.scan(replace(f, seq=3))
        self.assertEqual(s.pending, ("hand",))
        self.assertNotIn("hand", s.regions)
        self.assertFalse(s.refresh)
        self.assertEqual(initial.regions["hand"].pixels[0, 0, 2], 200)
        self.assertFalse(initial.regions["hand"].pixels.flags.writeable)
        self.assertEqual(tr.scan(replace(f, seq=4)).refresh, ("hand",))
        self.assertEqual(set(tr.scan(replace(f, seq=5)).refresh), set(LAYOUT))
        self.assertFalse(tr.scan(replace(f, seq=6)).refresh)

    def test_incremental_matches_full(self):
        inc, full = tracker(full_interval=7), tracker(full_interval=1)
        f = source(sample()).read()
        cache = {}
        for seq in range(1, 51):
            if seq % 3 == 0:
                f.pixels[67, 110, 0] ^= 1
            if seq % 5 == 0:
                f.pixels[52, 146, 1] ^= 1
            f.pixels[0, 0] = seq
            current = replace(f, seq=seq)
            a, b = inc.scan(current), full.scan(current)
            self.assertEqual(a.pending, b.pending)
            for name in a.pending:
                cache.pop(name, None)
            for name in a.refresh:
                cache[name] = a.regions[name].pixels.tobytes()
            self.assertEqual(cache, {k: b.regions[k].pixels.tobytes() for k in b.refresh})
            for name, region in b.regions.items():
                l, t, w, h = region.local
                self.assertEqual(cache[name], f.pixels[t:t+h, l:l+w].tobytes())

    def test_invalid_order_and_pixels(self):
        f = source(sample()).read()
        for changes in [dict(seq=1), dict(captured_ms=99), dict(dpi=0),
                        dict(pixels=None), dict(pixels=f.pixels.astype(float)),
                        dict(pixels=f.pixels[:, :-1]), dict(rect=(0, 0, 0, 0))]:
            tr = tracker(stable_frames=1)
            tr.scan(f)
            bad = tr.scan(replace(f, **{"seq": 2, **changes}))
            self.assertTrue(bad.reason)
            self.assertFalse(bad.regions)
            self.assertTrue(tr.scan(replace(f, seq=3)).full)

    def test_anchor_and_configuration(self):
        f = source(sample()).read()
        for anchor in (Anchor((-1, 0, 40, 40), 1), Anchor((1, 1, 200, 100), 1),
                       Anchor((0, 0, 160, 90), 0.2), Anchor((0, 0, 1, 1), 1)):
            s = SteamRegions(BASE, LAYOUT, lambda _: anchor).scan(f)
            self.assertIn(s.reason, ("anchor", "scale"))
        f.pixels[0, 0] = TL
        self.assertEqual(tracker().scan(f).reason, "anchor")
        with self.assertRaises(ValueError):
            SteamRegions(BASE, {"hand": (150, 1, 15, 10)}, locate)
        with self.assertRaises(ValueError):
            tracker(full_interval=0)

    def test_capture_loss_preserves_order(self):
        tr = tracker(stable_frames=1)
        f = source(sample()).read()
        tr.scan(f)
        gap = replace(f, valid=False, seq=3, captured_ms=105, reason="lost",
                      pixels=None, dpi=0, rect=(0, 0, 0, 0))
        self.assertEqual(tr.scan(gap).reason, "lost")
        self.assertEqual(tr.scan(replace(f, seq=2, captured_ms=105)).reason, "order")
        self.assertEqual(tr.scan(replace(f, seq=4)).reason, "order")
        self.assertTrue(tr.scan(replace(f, seq=5, captured_ms=106)).full)

    def test_animation_across_full_scans(self):
        tr = tracker(full_interval=2, stable_frames=3)
        f = source(sample()).read()
        for seq in range(1, 9):
            f.pixels[67, 110, 1] = seq
            s = tr.scan(replace(f, seq=seq))
            self.assertIn("buttons", s.pending)
            self.assertNotIn("buttons", s.refresh)
            if seq >= 3:
                self.assertIn("hand", s.regions)
        self.assertNotIn("buttons", tr.scan(replace(f, seq=9)).regions)
        self.assertEqual(tr.scan(replace(f, seq=10)).refresh, ("buttons",))
