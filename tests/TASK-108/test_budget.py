import unittest
from dataclasses import astuple

from budget import TARGET, WINDOW, groups, run, summary


class BudgetTests(unittest.TestCase):
    def test_targets_and_full_service_allowance(self):
        self.assertEqual(astuple(TARGET), (100, 200, 200, 3800, 200, 500))
        self.assertEqual(sum(astuple(TARGET)), WINDOW)
        r = run(auth=3100)
        self.assertEqual(sum(ms for _, ms in r.trace.stages), TARGET.service)
        self.assertEqual((r.trace.code, r.shown_at), ("ok", 4300))

    def test_parallel_join(self):
        for ref, compute, wait in [(200, 200, 0), (300, 200, 100), (150, 300, 0)]:
            r = run(reference=ref, compute=compute, auth=100)
            self.assertEqual(r.trace.stages[0], ("reference", wait))
            self.assertEqual(r.shown_at, 100 + max(ref, compute) + 800 + 200)

    def test_original_script_costs(self):
        cold, warm = run(), run(warm=True)
        self.assertEqual((cold.prep_ms, warm.prep_ms), (0, 4456))
        for r, remaining in [(cold, 3800), (warm, 94)]:
            self.assertEqual(r.trace.stages[-1], ("quota" if r.trace.warm else "auth", remaining))
            self.assertFalse(r.trace.sent)
            self.assertEqual((r.fallback_at, r.shown_at), (4300, 4500))

    def test_verify_at_cutoff(self):
        for delta in (-1, 0, 1):
            r = run(auth=3300 + delta)
            self.assertTrue(r.trace.sent)
            self.assertEqual(r.trace.stages[-1][0], "verify")
            self.assertEqual(r.trace.code, "ok" if delta < 0 else "timeout")
            self.assertEqual(r.fallback_at, None if delta < 0 else 4300)
            self.assertEqual(r.shown_at, 4499 if delta < 0 else 4500)

    def test_cancellation_wins_even_at_cutoff(self):
        for t in (0, 99, 200, 4200, 4300):
            r = run(warm=True, auth=3300, inference=1000, cancel=t)
            self.assertEqual((r.trace.code, r.end_ms), ("cancelled", t))
            self.assertIsNone(r.fallback_at)
            self.assertIsNone(r.shown_at)

    def test_cancel_during_display(self):
        for auth, end in [(3200, 4400), (3300, 4500)]:
            self.assertIsNone(run(auth=auth, cancel=end).shown_at)
            self.assertEqual(run(auth=auth, cancel=end + 1).shown_at, end)

    def test_reference_must_precede_cutoff(self):
        missing = run(reference=None)
        self.assertEqual(missing.trace.code, "missing_reference")
        self.assertFalse(missing.trace.sent)
        self.assertIsNone(missing.shown_at)
        self.assertEqual(run(reference=4199).fallback_at, 4300)
        for delay in (4200, 4201):
            r = run(reference=delay)
            self.assertEqual((r.trace.code, r.end_ms), ("timeout", 4300))
            self.assertFalse(r.trace.sent)
            self.assertIsNone(r.shown_at)

    def test_operation_deadline_and_reserve(self):
        for mode in ("east_only", "hanchan"):
            r = run(warm=True, operation=5000, mode=mode)
            self.assertEqual((r.fallback_at, r.shown_at), (3500, 3700))
        self.assertIsNone(run(operation=1500).shown_at)
        self.assertIsNone(run(read=5000).shown_at)
        slow = run(display=500)
        self.assertEqual((slow.fallback_at, slow.shown_at), (4000, 4500))

    def test_invalid_inputs(self):
        for value in (-1, True, 0.5, float("nan")):
            with self.assertRaises(ValueError):
                run(reference=value)
        with self.assertRaises(ValueError):
            run(warm=True, auth=5000)
        with self.assertRaises(ValueError):
            summary([])

    def test_deterministic_nearest_rank(self):
        trials = dict(groups())
        self.assertEqual(trials, dict(groups()))
        self.assertEqual({k: summary(v) for k, v in trials.items()}, {
            "cold": (20, 4490, 4500, .5, 10, 20),
            "warm": (20, 4240, 4330, 0, 0, 20),
            "late": (20, 4500, 4500, 1, 20, 20),
            "cancel": (20, 3900, 3900, 0, 0, 0),
            "missing": (20, 300, 300, 0, 0, 0),
            "web-warm": (20, 3700, 3700, 1, 20, 20),
        })
