import argparse
from contextlib import redirect_stdout
from io import StringIO
import json
import subprocess
import unittest
from unittest.mock import patch

from benchmarks.quality import __main__ as bench
from benchmarks.regression import __main__ as reg
from src.replay import Replay
from src.replay.simulation import snapshot
from src.replay.simulation.scenarios import scenario


class Regression(unittest.TestCase):
    def invoke(self, *args):
        stream = StringIO()
        with redirect_stdout(stream):
            code = reg.main(args)
        self.assertNotIn("private_marker", stream.getvalue())
        return code, json.loads(stream.getvalue())

    @patch.object(reg, "suite", return_value={"ok": True})
    def test_full_baseline_and_private_drift(self, suite):
        data = bench.run()
        with patch.object(bench, "run", return_value=data):
            code, report = self.invoke()
            self.assertEqual(code, 0)
            self.assertEqual(set(report["suites"]), set(reg.BASE))
            counts = report["quality"]["groups"]["all"]
            self.assertEqual(counts["missing"]["count"], 2)
            self.assertEqual(counts["goal"]["rate"], round(16/22, 6))
            self.assertEqual(report["review"]["rates"]["disagree"], [0, 0])
            # Same totals, changed individual answer.
            data["rows"][0]["raw"]["reason"] = "private_marker"
            code, changed = self.invoke()
            self.assertEqual(code, 1)
            self.assertFalse(changed["quality"]["ok"])
            self.assertEqual(changed["quality"]["groups"], report["quality"]["groups"])
            for key in ("rows", "input", "turns", "hand", "reason", "actions", "raw"):
                self.assertNotIn(f'"{key}"', json.dumps(report))

    def test_optional_files_only(self):
        for bad in ("064:test_recursive.py", "008:test_replay.py", "060:../test.py",
                    "061:test_*.py", "062", "063:worker.py"):
            with self.assertRaises(argparse.ArgumentTypeError):
                reg.extra(bad)
        with patch.object(reg, "quality", return_value={"ok": True}), \
                patch.object(reg, "review", return_value={"ok": True}), \
                patch.object(reg, "suite", return_value={"ok": True}) as run:
            args = [v for n in range(60, 64) for v in ("--include", f"0{n}:test_mock.py")]
            self.assertEqual(self.invoke(*args, *args)[0], 0)
            self.assertEqual(run.call_count, len(reg.BASE) + 4)
            for n in range(60, 64):
                run.assert_any_call(f"0{n}", "test_mock.py", 1)

    def test_missing_suite_and_exception(self):
        def fail():
            print("private_marker")
            raise RuntimeError("private_marker")

        with patch.object(reg, "quality", fail), patch.object(reg, "BASE", {}):
            code, report = self.invoke("--include", "060:test_private_marker_missing.py")
            self.assertEqual(code, 1)
            self.assertFalse(report["suites"]["060.1"]["ok"])
            self.assertEqual(report["quality"]["status"], "error")

    @patch.object(reg.subprocess, "run")
    def test_suite_failure_propagation(self, run):
        for rc, stderr in [(0, b"Ran 0 tests in 0s\n\nOK"),
                           (0, b"Ran 9 tests in 1s\n\nOK (skipped=1)"),
                           (1, b"Ran 9 tests in 1s\n\nFAILED private_marker")]:
            run.return_value = subprocess.CompletedProcess([], rc, stderr=stderr)
            with patch.object(reg, "quality", return_value={"ok": True}), \
                    patch.object(reg, "review", return_value={"ok": True}), \
                    patch.object(reg, "BASE", {"046": ("melds", 9)}):
                self.assertEqual(self.invoke()[0], 1)
        run.side_effect = subprocess.TimeoutExpired("private_marker", 1)
        self.assertEqual(reg.suite("046", "test_melds.py", 9)["status"], "timeout")

    def test_prefix_independence(self):
        def checkpoint(fmt, hidden, future):
            events = list(scenario(fmt))[:4]
            events[1]["tehais"][1] = [hidden] * 13
            events[3]["pai"] = future
            replay = Replay("synthetic", 0, fmt)
            _, prefix, after = replay.play(events)
            self.assertEqual(after.events[-1].payload["tile"], future)
            self.assertEqual(len(prefix.events), 1)
            return prefix.decision_id, snapshot(prefix).to_dict(), prefix.events

        for fmt in ("east_only", "hanchan"):
            control = checkpoint(fmt, "2m", "1m")
            self.assertEqual(control, checkpoint(fmt, "8m", "1m"))
            self.assertEqual(control, checkpoint(fmt, "2m", "3m"))
