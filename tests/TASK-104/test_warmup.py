import unittest

from src.codex_client.warmup import Clock, Script, Simulation, Step


def experiment(**overrides):
    times = dict(initialize=150, isolation=50, auth=3906, quota=300,
                 model=50, thread=30, inference=100, verify=20)
    steps = {name: [Step(ms)] * 4 for name, ms in times.items()}
    steps.update(overrides)
    return Simulation(Script(**steps), Clock())


def turn(sim, mode="east_only", key="east/1/1", **kwargs):
    options = dict(started=sim.clock.now, reference=(key, 100))
    options.update(kwargs)
    return sim.decide(mode, key, **options)


class Timing(unittest.TestCase):
    def test_070_cold_and_warm(self):
        cold = experiment()
        a = turn(cold)
        self.assertEqual((a.code, a.elapsed_ms, a.sent), ("timeout", 4500, False))
        self.assertEqual(a.stages[-2:], (("auth", 3906), ("quota", 294)))
        self.assertEqual(cold.service.closed, 1)

        sim = experiment()
        prep = sim.warmup(deadline=5000)
        self.assertEqual((prep.code, prep.elapsed_ms, prep.sent), ("ok", 4456, False))
        self.assertIsNone(prep.thread)
        b = turn(sim)
        self.assertEqual((b.code, b.elapsed_ms, b.warm, b.sent), ("ok", 4456, True, True))
        self.assertEqual(sim.clock.now, 8912)
        self.assertEqual(sim.service.calls, [
            "initialize", "isolation", "auth", "quota", "model",
            "auth", "quota", "thread", "inference", "verify"])
        sim.close()

    def test_web_window_includes_reference_and_prior_delay(self):
        for warm in (False, True):
            sim = experiment()
            if warm:
                sim.warmup(deadline=5000)
            start = sim.clock.now
            sim.clock.advance(60)
            out = turn(sim, started=start, deadline=start + 5000)
            self.assertEqual(out.stages[0], ("reference", 40))
            self.assertEqual(out.stages[-1], ("auth", 3400 if warm else 3200))
            self.assertEqual((out.code, out.elapsed_ms, out.sent), ("timeout", 3500, False))
            sim.close()

    def test_exact_cutoff_rejects_verification(self):
        for ms, code in [(63, "ok"), (64, "timeout"), (65, "timeout")]:
            sim = experiment(verify=[Step(ms)])
            sim.warmup(deadline=5000)
            out = turn(sim, deadline=sim.clock.now + 9000)
            self.assertEqual((out.code, out.sent), (code, True))
            self.assertLessEqual(out.elapsed_ms, 4500)

    def test_missing_or_stale_reference(self):
        for ref in (None, ("old", 10)):
            sim = experiment()
            self.assertEqual(turn(sim, reference=ref).code, "missing_reference")
            self.assertFalse(sim.service.calls)

    def test_no_start_at_boundary(self):
        for opts in [dict(deadline=1500), dict(cancel_at=0),
                     dict(reference=("east/1/1", 4500))]:
            sim = experiment()
            result = turn(sim, **opts)
            self.assertEqual(result.code, "cancelled" if "cancel_at" in opts else "timeout")
            self.assertFalse(sim.service.calls)

    def test_preflight_failures(self):
        for stage, code in [("initialize", "disconnected"), ("isolation", "mcp_enabled"),
                            ("auth", "requires_chatgpt_pro"), ("quota", "unknown_quota"),
                            ("quota", "quota_exhausted")]:
            sim = experiment(**{stage: [Step(5, code)]})
            out = sim.warmup(deadline=5000)
            self.assertEqual((out.code, out.sent, sim.service.closed), (code, False, 1))
            self.assertEqual(sim.service.calls[-1], stage)
            self.assertEqual(sim.service.calls.count(stage), 1)

    def test_warmup_cancel_and_timeout(self):
        for cancel, code in [(None, "timeout"), (300, "cancelled"), (299, "cancelled")]:
            sim = experiment()
            out = sim.warmup(deadline=300, cancel_at=cancel)
            self.assertEqual((out.code, out.elapsed_ms), (code, cancel or 300))
            self.assertEqual(sim.service.calls, ["initialize", "isolation", "auth"])
            self.assertEqual(sim.service.closed, 1)

    def test_no_cached_quota_or_thread(self):
        for stage, code in [("quota", "unknown_quota"), ("thread", "unsafe_thread")]:
            steps = [Step(10)] if stage == "quota" else []
            sim = experiment(**{stage: steps + [Step(10, code)]})
            sim.warmup(deadline=5000)
            out = turn(sim)
            self.assertEqual((out.code, out.warm, out.sent), (code, True, False))
            self.assertNotIn("inference", sim.service.calls)
            self.assertEqual(sim.service.closed, 1)
            self.assertEqual(turn(sim).code, "duplicate_or_stale")

    def test_lost_send_stays_charged_after_replacement(self):
        for step, cancel, code in [(Step(10, "disconnected"), None, "disconnected"),
                                   (Step(5000), None, "timeout"),
                                   (Step(500), 700, "cancelled")]:
            sim = experiment(auth=[Step(10)], inference=[step])
            out = turn(sim, cancel_at=cancel)
            self.assertEqual((out.code, out.sent), (code, True))
            self.assertEqual(sim.service.closed, 1)
            sim.close()
            other = Simulation(sim.service, sim.clock)
            self.assertEqual(turn(other).code, "duplicate_or_stale")
            self.assertEqual(turn(other, key="east/1/2").code, "budget_exhausted")
            self.assertEqual(sim.service.calls.count("inference"), 1)

    def test_reuse_and_terminal_close(self):
        sim = experiment(auth=[Step(10)] * 3)
        first = turn(sim)
        second = turn(sim, "hanchan", "south/1/1")
        self.assertEqual((first.thread, second.thread), (1, 2))
        self.assertFalse(first.warm)
        self.assertTrue(second.warm)
        self.assertEqual(sim.service.calls.count("initialize"), 1)
        self.assertEqual(sim.service.calls.count("quota"), 2)
        sim.close()
        sim.close()
        self.assertEqual(sim.service.closed, 1)
        self.assertEqual(sim.warmup(deadline=10000).code, "closed")
        self.assertEqual(turn(sim).code, "closed")
        self.assertEqual(sim.service.calls.count("inference"), 2)

    def test_cancel_at_quota_never_replays(self):
        sim = experiment()
        out = turn(sim, cancel_at=4500)
        self.assertEqual((out.code, out.sent, out.stages[-1]),
                         ("cancelled", False, ("quota", 294)))
        self.assertEqual(turn(sim).code, "duplicate_or_stale")
        self.assertEqual(sim.service.calls, ["initialize", "isolation", "auth", "quota"])
        self.assertEqual(sim.service.closed, 1)

    def test_failure_drops_transport_before_next_format(self):
        sim = experiment(auth=[Step(10)] * 2,
                         inference=[Step(2, "disconnected"), Step(20)])
        first = turn(sim)
        second = turn(sim, "hanchan", "south/1/1")
        self.assertEqual((first.code, second.code), ("disconnected", "ok"))
        self.assertFalse(second.warm)
        self.assertNotEqual(first.thread, second.thread)
        self.assertEqual(sim.service.calls.count("initialize"), 2)
        sim.close()
        self.assertEqual(sim.service.closed, 2)

    def test_invalid_time(self):
        for value in (-1, True, float("nan"), float("inf")):
            with self.assertRaises(ValueError):
                experiment().warmup(deadline=value)
