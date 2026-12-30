import sys
import unittest
from unittest.mock import patch


@unittest.skipUnless(sys.platform == "win32", "Win32")
class WindowTests(unittest.TestCase):
    def setUp(self):
        from src.capture import windows
        self.win = windows
        self.target = windows.Window(123, 45, 67, "test")
        self.src = windows.WindowSource(self.target)

    def test_reuse_requires_reselection(self):
        replacement = self.win.Window(123, 99, 67, "test")
        with patch.object(self.win, "identify", side_effect=[replacement, self.target]), \
                patch.object(self.src, "_capture") as capture:
            self.assertEqual(self.src.read().reason, "identity")
            self.assertEqual(self.src.read().reason, "identity")
            capture.assert_not_called()

    def test_geometry_change_during_capture(self):
        from src.capture import Sample
        with patch.object(self.src, "_inspect", side_effect=[1, 2]), \
                patch.object(self.src, "_capture", return_value=Sample()):
            f = self.src.read()
            self.assertEqual(f.reason, "changed")
            self.assertIsNone(f.pixels)

    def test_transient_failures_recover_without_reselection(self):
        import numpy as np
        from src.capture import Sample
        rect = (10, 20, 4, 2)
        ok = Sample(np.full((2, 4, 3), 42, np.uint8), rect, rect, 144)
        states = [self.win.Unavailable("minimized"), 1, 1,
                  self.win.Unavailable("occluded"), 2, 2]
        with patch.object(self.src, "_inspect", side_effect=states), \
                patch.object(self.src, "_capture", return_value=ok) as capture:
            for seq, reason in enumerate(("minimized", "", "occluded", ""), 1):
                frame = self.src.read()
                self.assertEqual((frame.seq, frame.reason), (seq, reason))
                self.assertEqual(frame.valid, not reason)
                self.assertEqual(frame.pixels is None, bool(reason))
            self.assertEqual(capture.call_count, 2)

    def test_no_monitor_default(self):
        with self.assertRaises(ValueError):
            self.win.WindowSource(self.win.Window(0, 0, 0, ""))

    def test_edge_contact_is_clear(self):
        self.assertFalse(self.win.overlaps((0, 0, 10, 10), (10, 0, 2, 2)))
        self.assertTrue(self.win.overlaps((0, 0, 10, 10), (9, 0, 2, 2)))
