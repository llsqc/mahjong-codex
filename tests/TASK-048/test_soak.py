import unittest
from collections import Counter
from types import SimpleNamespace
from unittest.mock import Mock, patch

from benchmarks import soak


class SoakTests(unittest.TestCase):
    def test_invalid_limits_never_start(self):
        with patch.object(soak, "phase") as phase:
            for limits in ((0, 2), (21, 2), (1, 1), (1, 1001), (True, 2), (1, 2.5)):
                with self.assertRaises(ValueError):
                    soak.run(*limits)
            phase.assert_not_called()

    def test_phases_alternate_and_retain_unreached_opportunities(self):
        with (patch.object(soak, "play", side_effect=TimeoutError("sensitive_payload")) as play,
              patch.object(soak, "memory_bytes", side_effect=[999, 100, 110]),
              patch.object(soak, "perf_counter", side_effect=[0, 1, 3, 4, 9, 10])):
            report = soak.run(1, 2)
        self.assertFalse(report["passed"])
        self.assertNotIn("sensitive_payload", str(report))
        self.assertEqual([call.args[1] for call in play.call_args_list], list(soak.FORMATS)*3)
        self.assertEqual(len({call.args[0] for call in play.call_args_list}), 6)
        self.assertEqual(report["seconds"], 10)
        self.assertIsNone(report["warmup"]["delta_bytes"])
        steady = report["steady"]
        self.assertEqual(steady["seconds"], 5)
        self.assertEqual(steady["delta_bytes"], 10)
        self.assertEqual(steady["errors"]["TimeoutError"], 4)
        for fmt, planned in zip(soak.FORMATS, (30, 54)):
            self.assertEqual(steady["formats"][fmt]["planned"], planned)
            self.assertEqual(steady["formats"][fmt]["failed"], planned)

    def test_stale_and_duplicate_are_failures(self):
        app, client, run = Mock(), Mock(), Mock()
        run.ticket.result = SimpleNamespace(action=None, fallback_reason="cancelled")
        run.ticket.late = 1
        for mode in ("switch", "close", "cancel", "normal"):
            counts = Counter()
            app.poll.side_effect = [SimpleNamespace(decision_id="obsolete", source="none"), None]
            soak.finish(app, client, run, mode, counts)
            self.assertEqual(counts["stale_outputs"], 1)
            self.assertEqual(counts[mode], 0)
        app.poll.side_effect = [None, object()]
        counts = Counter()
        soak.finish(app, client, run, "cancel", counts)
        self.assertEqual(counts["stale_outputs"], 1)
        self.assertEqual(counts["cancel"], 0)

    def test_real_controller_pair(self):
        result = soak.phase(1, 0)
        self.assertFalse(result["errors"], result)
        for fmt, hands in zip(soak.FORMATS, (5, 9)):
            c = result["formats"][fmt]
            self.assertEqual(c["failed"], 0)
            self.assertEqual(c["records"], hands*3)
            self.assertEqual(c["late_replies"], hands*2)
            self.assertEqual(c["normal"], hands)
            self.assertEqual(c["cancel"], hands)
            self.assertEqual(c["switch"], hands-1)
            self.assertEqual(c["close"], 1)
            self.assertEqual(c["cache_hits"], 1)
            self.assertGreater(c["threads_peak_sample"], result["threads_before"])
            for key in ("stale_outputs", "expired_display", "retained_entries",
                        "retained_jobs", "remaining_threads"):
                self.assertEqual(c[key], 0)


if __name__ == "__main__":
    unittest.main()
