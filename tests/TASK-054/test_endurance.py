import json
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch

from benchmarks import endurance
from benchmarks.endurance.audit import audit


def successful(match, fmt, c):
    n = {"east_only": 5, "hanchan": 9}[fmt]
    c.update(normal=n, cancel=n, switch=n-1, close=1, closed=1, records=n*3,
             metric_success=n, metric_cancelled=n*2, late_replies=n*2,
             populated_entries=37, cache_hits=1, threads_peak_sample=4,
             retained_entries=0, retained_jobs=0, expired_display=0, stale_outputs=0)


class EnduranceTests(unittest.TestCase):
    def setUp(self):
        folder = TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = Path(folder.name) / "run.jsonl"
        self.play = self.enterContext(patch.object(endurance.soak, "play", side_effect=successful))
        self.clock = self.enterContext(patch.object(endurance, "time")).monotonic_ns
        self.clock.side_effect = range(100)
        self.enterContext(patch.object(endurance.soak, "memory_bytes", side_effect=[500, 110, 100]))

    def rows(self):
        return [json.loads(line) for line in self.path.read_text().splitlines()]

    def test_bounds_and_existing_evidence(self):
        for invalid in (-1, 7201, True, 1.5, "30"):
            with self.assertRaises(ValueError):
                endurance.run(self.path, invalid)
        self.path.write_text("previous")
        with self.assertRaises(FileExistsError):
            endurance.run(self.path)
        self.play.assert_not_called()
        self.assertEqual(self.path.read_text(), "previous")

    def test_short_is_not_long(self):
        result = endurance.run(self.path)
        self.assertTrue(result["passed"])
        self.assertFalse(result["long_passed"])
        self.assertEqual(audit(self.path, 0)["pairs"], 1)
        with self.assertRaises(ValueError):
            audit(self.path)

    def test_exact_threshold_after_warmup(self):
        ns = 10**9
        self.clock.side_effect = [0, 2000*ns, 2001*ns, 3801*ns-1, 3801*ns, 3801*ns+1]
        result = endurance.run(self.path, 1800)
        self.assertTrue(result["long_passed"])
        self.assertEqual(result["elapsed_ns"], 1800*ns+1)
        self.assertEqual(result["trend_bytes"]["delta"], -10)
        self.assertEqual(audit(self.path)["pairs"], 2)
        self.assertEqual([a.args[1] for a in self.play.call_args_list], ["east_only", "hanchan"]*3)
        self.assertEqual(len({a.args[0] for a in self.play.call_args_list}), 6)
        rows = self.rows()
        for field in ("index", "elapsed_ns", "end_ns"):
            changed = rows.copy()
            changed[2] = dict(rows[2], **{field: -1})
            self.path.write_text("\n".join(map(json.dumps, changed)))
            with self.assertRaises(ValueError):
                audit(self.path)

    def test_cap_never_passes_early(self):
        with patch.object(endurance, "MAX_PAIRS", 2):
            result = endurance.run(self.path, 1800)
        self.assertFalse(result["reached"])
        self.assertFalse(result["passed"])
        self.assertFalse(result["long_passed"])

    def test_failure_denominator_and_redaction(self):
        def fail(match, fmt, counts):
            if match == "soak-1-east_only":
                raise TimeoutError("private_payload")
            successful(match, fmt, counts)
        self.play.side_effect = fail
        result = endurance.run(self.path, 1800)
        self.assertFalse(result["passed"])
        self.assertEqual(result["errors"]["TimeoutError"], 1)
        self.assertEqual(result["formats"]["east_only"]["failed"], 15)
        self.assertEqual(result["formats"]["hanchan"]["planned"], 27)
        self.assertNotIn("private_payload", self.path.read_text())
        self.assertEqual(self.play.call_count, 4)

    def test_interruption_keeps_completed_pair(self):
        def stop(match, fmt, counts):
            if match == "soak-2-east_only":
                raise KeyboardInterrupt("sensitive")
            successful(match, fmt, counts)
        self.play.side_effect = stop
        with self.assertRaises(KeyboardInterrupt):
            endurance.run(self.path, 1800)
        self.assertEqual([r["event"] for r in self.rows()], ["start", "warmup", "pair", "interrupted"])
        self.assertNotIn("sensitive", self.path.read_text())
        with self.assertRaises(ValueError):
            audit(self.path)

    def test_warmup_stale_stops_before_measurement(self):
        def stale(match, fmt, counts):
            successful(match, fmt, counts)
            counts["stale_outputs"] += 1
        self.play.side_effect = stale
        result = endurance.run(self.path)
        self.assertEqual(result["pairs"], 0)
        self.assertFalse(result["passed"])
        self.assertIsNone(result["trend_bytes"])
        self.assertEqual(self.rows()[1]["formats"]["hanchan"]["stale_outputs"], 1)
