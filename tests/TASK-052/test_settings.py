import json
import os
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from src.settings import Settings, SettingsError, load, save


class SettingsTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.path = self.root / "设置.json"

    def test_missing_does_not_create_parent(self):
        path = self.root / "未创建" / self.path.name
        settings = load(path)
        self.assertEqual(settings, Settings(1, None, "deep", 5000, "balanced"))
        self.assertFalse(path.parent.exists())
        save(path, settings)
        self.assertEqual(load(path), settings)

    def test_corruption_is_preserved(self):
        for data in (b"", b"\xff", b"{", b"[]", b"null", b"{}",
                     b'{"schema_version":1,"schema_version":1}',
                     b"[" * 3000, b" " * 262145):
            with self.subTest(size=len(data)):
                self.path.write_bytes(data)
                with self.assertRaises(SettingsError):
                    load(self.path)
                self.assertEqual(self.path.read_bytes(), data)

    def test_extras_and_sensitive_input(self):
        for key in ("future", "credentials", "token", "password", "api_key"):
            self.path.write_text(json.dumps({"schema_version": 1, key: "PRIVATE"}))
            with self.assertRaisesRegex(SettingsError, "^unknown_key$"):
                load(self.path)
        with self.assertRaisesRegex(SettingsError, "^invalid_settings$"):
            save(self.path, {"token": "PRIVATE"})

    def test_validation(self):
        invalid = {
            "schema_version": [2, True, 1.0, "1", None],
            "decision_mode": ["other", 1, None, [], {}],
            "play_style": [True, 1, None, [], {}],
            "timeout_ms": [True, False, "1", 1.0, None, 0, -1, 5001, float("inf")],
            "akagi_path": [True, 1, [], {}, "", " ", "..", "folder/", "a\0b", "\ud800",
                           "https://example.invalid", r"\\server\share\worker.exe"],
        }
        for key, values in invalid.items():
            for value in values:
                with self.subTest(field=key, kind=type(value)):
                    self.path.write_text(json.dumps({"schema_version": 1, key: value}))
                    with self.assertRaises(SettingsError):
                        load(self.path)

    def test_defaults_and_unknown_style(self):
        self.path.write_text('{"schema_version":1,"play_style":"other"}')
        self.assertEqual(load(self.path), Settings())

    def test_reserved_roundtrip_and_budget(self):
        worker = r"D:\合成 路径\模型\akagi-worker.exe"
        for mode in ("smart", "fast"):
            for style in ("safe", "high_value"):
                for timeout in (1, 4200, 5000):
                    stored = Settings(1, worker, mode, timeout, style)
                    save(self.path, stored)
                    self.assertIn("合成", self.path.read_text(encoding="utf-8"))
                    loaded = load(self.path)
                    self.assertEqual(loaded, stored)
                    self.assertNotIn("合成", repr(loaded))
                    self.assertEqual(loaded.effective(), Settings(1, worker, "deep", timeout))
                    self.assertEqual(load(self.path), stored)

    def test_atomic_replace(self):
        save(self.path, Settings())
        new = Settings(timeout_ms=2000)
        replace = os.replace

        def observe(source, target):
            self.assertEqual(Path(source).parent, self.root)
            self.assertEqual(load(target), Settings())
            self.assertEqual(load(Path(source)), new)
            replace(source, target)

        with patch("src.settings.os.replace", side_effect=observe) as call:
            save(self.path, new)
            call.assert_called_once()
        self.assertEqual(load(self.path), new)
        self.assertEqual(list(self.root.iterdir()), [self.path])

    def test_failed_writes_leave_old_bytes(self):
        save(self.path, Settings())
        original = self.path.read_bytes()
        for stage in ("fsync", "replace"):
            with patch("src.settings.os." + stage, side_effect=OSError("PRIVATE")):
                with self.assertRaisesRegex(SettingsError, "^write_failed$"):
                    save(self.path, Settings(timeout_ms=2))
            self.assertEqual(self.path.read_bytes(), original)
            self.assertEqual(list(self.root.iterdir()), [self.path])

    def test_save_revalidates_before_writing(self):
        settings = Settings()
        object.__setattr__(settings, "timeout_ms", 5001)
        with self.assertRaisesRegex(SettingsError, "^invalid_timeout$"):
            save(self.path, settings)
        self.assertFalse(self.path.exists())

    def test_io_error_is_not_missing(self):
        with self.assertRaisesRegex(SettingsError, "^read_failed$"):
            load(self.root)
