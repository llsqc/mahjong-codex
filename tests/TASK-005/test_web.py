import sys
import unittest
from unittest.mock import patch

import numpy as np


@unittest.skipUnless(sys.platform == "win32", "Win32")
class WebTests(unittest.TestCase):
    def setUp(self):
        import web
        from src.capture.windows import Window
        self.web = web
        self.target = Window(123, 45, 67, "test")
        self.box = (61, 1084, 1575, 892)
        self.client = (61, 954, 1575, 1021)

    def test_local_reads_use_same_game_region(self):
        for mode, args in (("child", (99, 307, 176, 960, 540)),
                           ("client", (123, 307, 306, 960, 540))):
            probe = self.web.WebProbe(self.target, 99, self.box[2:], mode)
            before = (self.client, 144, None, None, self.box)
            pixels = np.full((540, 960, 3), 10, np.uint8)
            with patch.object(probe, "_inspect", return_value=before), \
                    patch.object(self.web, "read_region", return_value=pixels) as read:
                frame = probe.read()
                self.assertEqual(frame.rect, (368, 1260, 960, 540))
                self.assertTrue(frame.valid)
                read.assert_called_once_with(*args)

    def test_windowed_browser_rejected_before_wgc(self):
        web = self.web
        probe = web.WebProbe(self.target, 99, self.box[2:], "fullscreen")

        def name(hwnd, buf, length):
            buf.value = "Chrome_RenderWidgetHostHWND"

        def origin(hwnd, point):
            point.x, point.y = self.box[:2]
            return True

        with patch.object(web.WindowSource, "_inspect",
                          return_value=(self.client, 144, self.client, self.client)), \
                patch.object(web, "is_child", return_value=True), \
                patch.object(web, "visible", return_value=True), \
                patch.object(web, "class_name", side_effect=name), \
                patch.object(web, "screen", side_effect=origin), \
                patch.object(web, "bounds", return_value=self.box), \
                patch.object(probe, "_capture") as capture:
            frame = probe.read()
            self.assertEqual(frame.reason, "fullscreen_required")
            self.assertIsNone(frame.pixels)
            capture.assert_not_called()
