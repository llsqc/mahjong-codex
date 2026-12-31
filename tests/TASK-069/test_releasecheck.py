import hashlib
import io
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from scripts.releasecheck import __main__ as rc


class Preflight(unittest.TestCase):
    def setUp(self):
        scratch = rc.ROOT / "scratch"
        scratch.mkdir(exist_ok=True)
        temp = tempfile.TemporaryDirectory(dir=scratch)
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        self.package = self.root / "dist" / rc.NAME
        self.package.mkdir(parents=True)
        (self.package / "old").write_bytes(b"unchanged")

    def failed(self, stage):
        with patch.object(rc, "ROOT", self.root), patch("sys.stdout", new_callable=io.StringIO) as out:
            self.assertEqual(rc.main(), 1)
        self.assertNotIn("private", out.getvalue())
        report = json.loads(out.getvalue())
        self.assertFalse(report["ok"])
        self.assertEqual(report["stage"], stage)
        self.assertEqual((self.package / "old").read_bytes(), b"unchanged")
        return report

    def test_missing_evidence_and_unique_run(self):
        first = self.failed("evidence")
        self.assertEqual(first["error"], "FileNotFoundError")
        self.assertNotEqual(first["run"], self.failed("evidence")["run"])

    def test_invalid_evidence(self):
        path = self.root / "reports/TASK-043/results.json"
        path.parent.mkdir(parents=True)
        path.write_bytes(b"private")
        self.assertEqual(self.failed("evidence")["error"], "ValueError")

    def test_failed_regression_stops_before_build(self):
        expected = {"suites": {"042": {"ok": True}}}
        error = subprocess.CalledProcessError(7, "private", output=b'{"suites":{"private":{}}}')
        with patch.object(rc, "evidence", return_value=(expected, {})),                 patch.object(rc, "stage", return_value="snapshot"),                 patch.object(rc, "subprocess", wraps=subprocess) as child,                 patch.object(rc, "version", return_value="version"),                 patch.object(rc, "run", side_effect=error) as run:
            child.CalledProcessError = subprocess.CalledProcessError
            child.check_output.return_value = b"commit"
            report = self.failed("064")
            self.assertEqual(report["exit_code"], 7)
            self.assertEqual(report["failed_suites"], ["042"])
            run.assert_called_once()

    def test_unreviewed_files(self):
        allowed = {"old": ""}
        rc.inventory(self.package, allowed)
        for name in (".env", "private.key", "token.json", "debug.log", "model.onnx",
                     "weights.pth", "model.safetensors", "akagi-worker.exe", "extra.dll"):
            with self.subTest(name=name):
                file = self.package / name
                file.touch()
                with self.assertRaises(ValueError):
                    rc.inventory(self.package, allowed)
                file.unlink()

    def test_missing_and_replaced_native_dependency(self):
        allowed = {"old": "", "_internal/lib.dll": hashlib.sha256(b"ok").hexdigest()}
        with self.assertRaises(ValueError):
            rc.inventory(self.package, allowed)
        file = self.package / "_internal/lib.dll"
        file.parent.mkdir()
        file.write_bytes(b"ok")
        rc.inventory(self.package, allowed)
        file.write_bytes(b"private")
        with self.assertRaises(ValueError):
            rc.inventory(self.package, allowed)

    def test_skipped_suite(self):
        with patch.object(rc, "run", return_value=subprocess.CompletedProcess(
                [], 0, stderr=b"Ran 9 tests in 1s\nOK (skipped=1)")):
            with self.assertRaises(ValueError):
                rc.suite(self.root, "051/test_preview.py", 9)
