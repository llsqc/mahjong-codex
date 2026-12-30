import unittest
import numpy as np

from src.capture import ReplaySource, Sample


class TestSource(unittest.TestCase):
    def test_crop_move_resize_dpi(self):
        p = np.arange(12*14*3, dtype=np.uint8).reshape(12, 14, 3)
        src = ReplaySource([
            Sample(p, (-10, 0, 14, 12), (-9, 2, 6, 4), 96),
            Sample(p, (20, 30, 14, 12), (21, 32, 12, 8), 192)
        ], region=(1, 1, 4, 2), base=(6, 4))
        a, b = src.read(), src.read()
        self.assertEqual(a.rect, (-8, 3, 4, 2))
        self.assertEqual((b.rect, b.dpi), ((23, 34, 8, 4), 192))
        np.testing.assert_array_equal(a.pixels, p[3:5, 2:6])
        np.testing.assert_array_equal(b.pixels, p[4:8, 3:11])
        self.assertFalse(np.shares_memory(a.pixels, p))

    def test_loss_recovery(self):
        r = (3, 4, 2, 2)
        p = np.full((2, 2, 3), 99, dtype=np.uint8)
        ok = Sample(p, r, r, 120)
        reasons = ["lost", "minimized", "occluded", "identity", "timeout"]
        samples = [ok, *(Sample(reason=k) for k in reasons), Sample(p*0, r, r, 120),
                   Sample(p, r, (2, 3, 2, 2), 120), ok]
        src = ReplaySource(samples, clock=iter(range(1000000, 13000000, 1000000)).__next__)
        for n, key in enumerate(["", *reasons, "black", "geometry", "", "eof"], 1):
            f = src.read()
            self.assertEqual((f.seq, f.captured_ms, f.reason), (n, n, key))
            self.assertEqual(f.valid, not key)
            self.assertEqual(f.pixels is None, bool(key))
        src.close()
        self.assertEqual(src.read().reason, "closed")

    def test_invalid_region_and_black_table(self):
        p = np.full((4, 4, 3), 255, dtype=np.uint8)
        p[1:3, 1:3] = 0
        s = Sample(p, (0, 0, 4, 4), (0, 0, 4, 4), 96)
        for r in [(-1, 1, 2, 2), (0, 0, 0, 1), (1, 1, 4, 2)]:
            self.assertEqual(ReplaySource([s], region=r).read().reason, "region")
        self.assertEqual(ReplaySource([s], region=(1, 1, 2, 2)).read().reason, "black")
