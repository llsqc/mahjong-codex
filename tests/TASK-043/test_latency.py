import unittest
from dataclasses import replace
from unittest.mock import patch

from benchmarks.offline import latency as bench


class OfflineTests(unittest.TestCase):
    def test_rank_and_inclusive_budget(self):
        rows = [dict(ns={"full": i*1_000_000}, errors={"full": "bad"} if i == 20 else {})
                for i in range(20, 0, -1)]
        self.assertEqual(bench.summarize(rows, "full", 19),
                         dict(n=20, p50_ms=10.5, p95_ms=19, timeout=2, failed=1))

    def test_real_cache_and_injected_timer(self):
        _, before, state = bench.scenario(6)
        ticks = iter([0, 51, 55, 130, 131, 132])
        baseline, durations, errors = bench.measure(6, before, state, ticks.__next__)
        self.assertEqual(errors, {})
        self.assertTrue(any(a.kind == "riichi" for a in baseline.result.actions))
        self.assertEqual(durations, dict(full=51, cold=75, hit=1))

    def test_miss_and_changed_facts(self):
        _, before, state = bench.scenario(0)
        original = bench.full(0, state)
        with patch.object(bench, "DrawCache") as factory:
            cache = factory.return_value
            cache.lookup.side_effect = [None, replace(original, ukeire={})]
            _, _, errors = bench.measure(0, before, state)
            self.assertEqual(errors, dict(cold="miss", hit="mismatch"))
            cache.close.assert_called_once()

    def test_failed_baseline_kept_and_redacted(self):
        with patch.object(bench, "full", side_effect=ValueError("private")),                 patch.object(bench, "DrawCache"):
            report = bench.run(1)
        self.assertNotIn("private", str(report))
        self.assertEqual(report["equivalent"], 0)
        self.assertEqual(report["measured"]["full"]["failed"], 1)
        self.assertEqual(report["simulated"]["failed"], 1)
        self.assertEqual(report["simulated"]["inference"]["n"], 0)

    def test_scheduler_boundaries(self):
        ledger = bench.Metrics(43, "offline")
        for i, delay in enumerate(bench.DELAYS):
            prefix, _, state = bench.scenario(i)
            self.assertTrue(bench.simulate(prefix, bench.full(i, state), delay, ledger))
        stats = ledger.report()["overall"]
        self.assertEqual(stats["latency"]["cloud"], dict(n=5, median_ms=4250, p95_ms=5000))
        for key in ("fallback", "cloud_timeout", "failed", "timeout"):
            self.assertEqual(stats["counts"][key], 1)

    def test_invalid_parameters(self):
        for args in ((0, 1), (1, -1)):
            with self.assertRaises(ValueError):
                bench.run(*args)
