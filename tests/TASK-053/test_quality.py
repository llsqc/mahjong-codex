import json
import unittest
from dataclasses import replace
from unittest.mock import patch

from benchmarks.quality import __main__ as bench
from benchmarks.quality.cases import cases, REASONS
from src.domain import Answer


class Quality(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.result = bench.run()
        cls.rows = cls.result["rows"]
        cls.opening = next(cases())

    def test_repeatable_and_unique(self):
        self.assertEqual(self.result, bench.run())
        self.assertEqual(len({r["id"] for r in self.rows}), 22)
        self.assertEqual(len({json.dumps(r["input"], sort_keys=True)
                              for r in self.rows if not r["outage"]}), 20)

    def test_denominators(self):
        for fmt in ("east_only", "hanchan"):
            self.assertEqual(self.result["summary"][fmt],
                             dict(total=11, legal=10, accurate=10, goal=8,
                                  complete=11, errors=0, missing=1))
            self.assertEqual(self.result["summary"][fmt + "/control"]["missing"], 1)
        self.assertEqual({r["id"].split("-")[1].split("/")[0] for r in self.rows
                          if not r["goal"]}, {"missing", "indirect", "narrow"})

    def test_oracle_is_private(self):
        def inspect(req):
            self.assertEqual(set(req.to_dict()), {"schema_version", "decision_id", "mode",
                             "play_style", "state", "actions", "facts", "akagi"})
            return bench.simulate(req)

        changed = replace(self.opening, allowed=("discard:6s",))
        row = bench.evaluate(changed, inspect)
        self.assertEqual(row["raw"], self.rows[0]["raw"])
        self.assertTrue(row["legal"] and row["accurate"])
        self.assertFalse(row["goal"])

    def test_hard_moves_and_evidence(self):
        for r in self.rows:
            self.assertTrue(r["complete"])
            if r["outage"]:
                self.assertTrue(r["missing"])
                continue
            self.assertIn(r["move"], r["allowed"] if r["goal"] else ("ron", "riichi:9m"))
            if r["goal"]:
                self.assertEqual(r["delivered"]["reason"], REASONS[r["evidence"]])
            if r["payer"]:
                self.assertEqual(r["projection"], r["expected_projection"])
                self.assertEqual(sum(r["projection"][3]), 100000)
            if r["evidence"] == "safeRed":
                self.assertIn(dict(kind="discard", tile="0m", tsumogiri=False), r["hard_options"])
                self.assertNotIn(dict(kind="discard", tile="5m", tsumogiri=False), r["hard_options"])

    def test_calendar_and_rank_are_scored(self):
        east, south = [r for r in self.rows if "-east4/" in r["id"]]
        self.assertEqual(east["projection"][2], "end")
        self.assertEqual(south["projection"][2], "advance")
        direct = next(c for c in cases() if c.name == "direct")
        bad = replace(direct, projection=(2, 2, "end", direct.projection[3]))
        row = bench.evaluate(bad)
        self.assertTrue(row["legal"] and row["accurate"])
        self.assertFalse(row["goal"])

    def test_missing_rejected_and_error(self):
        def stale(req):
            return Answer(dict(bench.simulate(req).to_dict(), decision_id="old/1/1"))

        def fail(req):
            raise RuntimeError("sensitive detail")

        rows = [bench.evaluate(self.opening, service) for service in (lambda req: None, stale, fail)]
        self.assertEqual([r["status"] for r in rows], ["missing", "rejected", "error"])
        self.assertNotIn("sensitive detail", json.dumps(rows))
        self.assertEqual(bench.summarize(rows), dict(total=3, legal=0, goal=0,
                         accurate=0, missing=3, errors=1, complete=3))

    def test_invalid_enumeration_is_retained(self):
        case = replace(self.opening, state=dict(self.opening.state, remaining=None))
        row = bench.evaluate(case)
        self.assertTrue(row["missing"])
        self.assertEqual(row["stage"], "enumerate")

    def test_independent_reason_check_after_verifier(self):
        for change in (dict(reason="改善牌中未见88张。"), dict(fact_ids=[])):
            def corrupt(req, raw):
                return Answer(dict(raw.to_dict(), **change))

            with patch.object(bench, "verify", corrupt):
                row = bench.evaluate(self.opening)
            self.assertTrue(row["legal"] and row["goal"])
            self.assertFalse(row["accurate"])

    def test_missing_legal_option_detected(self):
        original = bench.legal_actions
        with patch.object(bench, "legal_actions", lambda s, p: original(s, p)[:-1]):
            row = bench.evaluate(self.opening)
        self.assertFalse(row["complete"])
