import json
import tempfile
import unittest
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from threading import Event
from unittest.mock import Mock

from src.decision.observer.__main__ import CASES, Simulation, synthetic
from src.domain import State
from src.mahjong.actions import ActionRules, Window
from src.replay.reviewlog import ReviewLog


class Lifecycle(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app, cls.trace, cls.calls = synthetic()
        cls.report = cls.app.review.report()
        cls.rows = dict(zip(CASES, cls.report["turns"], strict=True))

    def test_parity(self):
        off, trace, calls = synthetic(enabled=False)
        self.assertIsNone(off.review)
        self.assertEqual(self.app.observation_errors, 0)
        self.assertEqual((trace, calls), (self.trace, self.calls))
        self.assertEqual([kind for kind, _ in calls].count("client"), 11)
        self.assertEqual([kind for kind, _ in calls].count("ref"), 12)

    def test_comparable(self):
        rates = self.report["rates"]
        for field, n, d in (("agree", 2, 3), ("disagree", 1, 3), ("corrected", 1, 3),
                            ("player_changed", 1, 2), ("timeout", 1, 12),
                            ("cancelled", 1, 12), ("fallback", 7, 12)):
            self.assertEqual(rates[field], dict(count=n, denominator=d, rate=n/d))
        self.assertEqual(self.report["missing_codex"], 8)
        self.assertEqual(self.report["late_count"], 3)

    def test_actions(self):
        row = self.rows["normal"]
        self.assertTrue(row["agree"])
        self.assertFalse(row["corrected"])
        self.assertEqual(row["returned_ms"], 125)
        self.assertEqual(row["displayed"], row["player"])
        change = self.rows["change"]
        self.assertTrue(change["disagree"])
        self.assertTrue(change["player_changed"])
        self.assertEqual(change["codex"], change["displayed"])
        self.assertEqual(change["akagi"], change["player"])
        rewrite = self.rows["rewrite"]
        self.assertTrue(rewrite["corrected"])
        self.assertIsNone(rewrite["player_changed"])
        self.assertNotEqual(self.trace[2][2].reason, "offline")

    def test_rejected_after_valid_return(self):
        row = self.rows["reject"]
        self.assertEqual(row["code"], "invalid")
        self.assertIsNotNone(row["codex"])
        self.assertEqual(row["elapsed_ms"], row["returned_ms"])
        self.assertIsNone(row["corrected"])
        self.assertIsNone(row["agree"])

    def test_absent_and_late(self):
        for case in ("missing", "failure", "wrong_id", "illegal", "no_ref",
                     "timeout", "short", "cancel"):
            row = self.rows[case]
            self.assertIsNone(row["codex"])
            self.assertIsNone(row["disagree"])
            self.assertIsNone(row["corrected"])
        self.assertIsNone(self.rows["no_ref"]["akagi"])
        self.assertTrue(self.rows["timeout"]["timeout"])
        self.assertIsNone(self.rows["cancel"]["displayed"])
        self.assertTrue(self.rows["cancel"]["cancelled"])
        for case in ("timeout", "short", "cancel"):
            self.assertTrue(self.rows[case]["late"])

    def test_failing_log(self):
        log = Mock(spec=ReviewLog)
        for method in (log.finish, log.returned, log.played, log.late):
            method.side_effect = RuntimeError("secret")
        app, trace, calls = synthetic(log=log)
        self.assertGreater(app.observation_errors, 0)
        self.assertEqual((trace, calls), (self.trace, self.calls))

    def test_retired_worker(self):
        entered, release = Event(), Event()
        with ThreadPoolExecutor(3) as pool:
            sim = Simulation(mode="hanchan", executor=pool)
            try:
                old = sim.start("normal")
                sim.interrupt = lambda: (entered.set(), release.wait(10))
                old.ticket.ref_job.result(5)
                self.assertIsNone(sim.app.poll(old))
                self.assertTrue(entered.wait(5))
                new = sim.start("normal")
                new.ticket.ref_job.result(5)
                self.assertIsNone(sim.app.poll(new))
                new.ticket.cloud.result(5)
                self.assertEqual(sim.app.poll(new).source, "cloud")
                self.assertIsNone(sim.app.poll(old))
                self.assertIsNone(sim.app.poll(new))
                sim.app.played(old.ticket.decision_id, old.ticket.reference)
                self.assertEqual(sim.app.observation_errors, 1)
            finally:
                release.set()
                sim.app.close()
        first, second = sim.app.review.report()["turns"]
        self.assertTrue(first["late"])
        self.assertTrue(first["cancelled"])
        self.assertIsNone(first["codex"])
        self.assertIsNone(second["player"])
        self.assertTrue(second["agree"])
        self.assertIsNone(second["late"])
        self.assertEqual(second["match_format"], "hanchan")

    def test_duplicate_and_reference_timeout(self):
        sim = Simulation()
        self.addCleanup(sim.app.close)
        run = sim.start("normal")
        again = sim.app.start(sim.state, Window("draw", frozenset()),
                              ActionRules("synthetic", "strict", "off"),
                              started=0, deadline=4)
        self.assertIs(run, again)
        sim.now = 2.5
        self.assertEqual(sim.app.poll(run).fallback_reason, "missing_reference")
        sim.executor.drain()
        row, = sim.app.review.report()["turns"]
        self.assertTrue(row["timeout"])
        self.assertIsNone(row["akagi"])
        self.assertEqual(sim.calls, [])

    def test_unknown_fact_and_incomplete(self):
        sim = Simulation()
        self.addCleanup(sim.app.close)
        sim.run("bad_fact")
        sim.state = State(dict(sim.state.to_dict(), remaining=None))
        run = sim.start("normal")
        self.assertIsNone(sim.app.poll(run).action)
        self.assertEqual(sim.app.observation_errors, 0)
        report = sim.app.review.report()
        self.assertEqual(report["total"], 2)
        self.assertEqual(report["missing_codex"], 2)
        self.assertEqual(report["rates"]["agree"]["denominator"], 0)
        self.assertTrue(all(row["code"] == "invalid" for row in report["turns"]))

    def test_export(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "review.json"
            self.app.review.export(path)
            raw = path.read_text(encoding="utf8")
            self.assertEqual(json.loads(raw), self.report)
            for value in ("private", "offline", "reason", "fact_ids", "scores", "hand_id"):
                self.assertNotIn(value, raw)
            with self.assertRaises(FileExistsError):
                self.app.review.export(path)
            with self.assertRaises(ValueError):
                self.app.review.export("//invalid/share/file.json")
