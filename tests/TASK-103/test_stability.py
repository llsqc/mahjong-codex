"""Only synthetic JSONL inside the benchmark's temporary directory."""
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest.mock import patch

from benchmarks.web_stability.runner import FAULTS, Flow, Meter, Run, distribution, game, run


class Stability(unittest.TestCase):
    def test_recovery_and_reclamation(self):
        warm = run("east_only", cycles=6, pause=.02)
        for fmt in ("east_only", "hanchan"):
            with self.subTest(fmt=fmt):
                result = run(fmt, cycles=12, burst=9, pause=.02)
                self.assertEqual(result["faults"], dict.fromkeys(FAULTS, 2))
                self.assertEqual(result["rows"], 8+2*(48+3+5+3*12+9*8))
                self.assertEqual(result["peak_unread"], 72)
                self.assertEqual(result["remaining"], 0)
                self.assertEqual(result["resets"], {"unreadable": 2, "replaced": 2})
                guard = result["guard"]
                self.assertEqual(guard["missing_hand"], 2)
                self.assertEqual(guard["unsynced"], 6)
                self.assertEqual(guard["history"], 4)
                self.assertEqual(guard["duplicate"], 144)
                self.assertEqual(guard["replay"], 12)
                self.assertEqual(result["requests"], 18)
                self.assertEqual(result["cancelled"], 6)
                self.assertEqual(result["decision_ms"]["n"], 12)
                self.assertEqual(result["total_ms"]["n"], 12)
                self.assertLess(result["total_ms"]["max"], 5000)
                self.assertGreater(result["read_ms"]["n"], 12)
                for field in ("stale", "duplicates", "threads_left"):
                    self.assertEqual(result[field], 0)
                self.assertIsNotNone(result["handles_after"])
                self.assertLessEqual(result["handles_after"], warm["handles_after"])

    def test_reject_redelivery_on_idle_poll(self):
        original = Flow.poll
        held = []

        def redeliver(flow):
            fresh = original(flow)
            if held:
                return [held.pop()]
            held.extend(fresh)
            return fresh

        with patch.object(Flow, "poll", redeliver):
            with self.assertRaises(AssertionError) as failure:
                run("east_only", cycles=1, pause=.01)
        result, = failure.exception.args
        self.assertEqual(result["stale"], 1)
        self.assertEqual(result["duplicates"], 1)

    def test_sequence_gap_after_read(self):
        # Drop a sanitized row between Tail and Guard, preserving Tail's cursor.
        read = Meter.poll

        def lose_hand(tail, *, now):
            rows = read(tail, now=now)
            return [row for row in rows if row["seq"] != 10]

        with TemporaryDirectory(dir=Path(__file__).parent) as directory:
            r = Run(directory, "east_only", 1)
            try:
                r.tick()
                r.append(game(20)[:4])
                with patch.object(Meter, "poll", lose_hand):
                    r.tick()
                r.exercise(1, .01)
                self.assertEqual(r.guard.reasons["gap"], 1)
                self.assertEqual(len(r.latencies), 1)
                self.assertEqual(len(r.client.requests), 1)
                self.assertEqual(r.stale, 0)
            finally:
                r.flow.close()

    def test_nearest_rank_ms(self):
        self.assertEqual(distribution([.005, .001, .003, .002]),
                         dict(n=4, p50=2, p95=5, p99=5, max=5))

    def test_load_limits(self):
        for options in (dict(cycles=0), dict(cycles=3001), dict(burst=129), dict(pause=0)):
            with self.assertRaises(ValueError):
                run("east_only", **options)
