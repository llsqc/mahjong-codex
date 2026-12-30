import importlib.util
import os
import subprocess
import sys
import unittest
from pathlib import Path


@unittest.skipUnless(sys.platform == "win32" and importlib.util.find_spec("PySide6"),
                     "Windows and desktop dependencies required")
class NativeTests(unittest.TestCase):
    def test_windows(self):
        for factor in ("1", "1.5"):
            with self.subTest(scale=factor):
                env = dict(os.environ, QT_SCALE_FACTOR=factor, QT_QPA_PLATFORM="windows")
                subprocess.run([sys.executable, "-B", str(Path(__file__).with_name("native.py"))],
                               check=True, env=env, timeout=30)
