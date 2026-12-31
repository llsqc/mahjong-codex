import json
import unittest

from benchmarks.regression import __main__ as regression
from src.domain import Answer

import quality_delta as q


SAMPLES = {c.name: c for c in q.fixtures() if c.state["match_format"] == "east_only"}


def changed(**fields):
    def service(req):
        return Answer(dict(q.bench.simulate(req).to_dict(), **fields))
    return service


class QualityDelta(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.report = q.compare()

    def test_frozen_064_and_extension(self):
        # Only the pure quality function, never regression.main or suite.
        original = regression.quality()
        self.assertTrue(original["ok"])
        base = q.compare(samples=q.cases())
        for group in ("all", "east_only", "hanchan"):
            actual = base[group]["baseline"]
            expected = original["groups"][group]
            self.assertEqual(actual["total"], expected["total"])
            for key in ("complete", "legal", "goal", "accurate", "missing", "errors"):
                self.assertEqual(actual[key], expected[key]["count"])
        all_rows = self.report["all"]
        for side, goal in (("baseline", 18), ("candidate", 20)):
            self.assertEqual(all_rows[side], dict(total=24, complete=24, legal=22,
                             accurate=22, missing=2, goal=goal, errors=0, rejected=0))

    def test_strata_and_paired_means(self):
        for fmt in ("east_only", "hanchan"):
            for rank, size in enumerate((6, 4, 1, 1), 1):
                group = self.report[f"{fmt}/{rank}"]
                self.assertEqual(group["baseline"]["total"], size)
                self.assertEqual(group["candidate"]["total"], size)
            self.assertEqual(self.report[f"{fmt}/2"]["risk"], q.paired([]))
            self.assertEqual(self.report[f"{fmt}/1"]["risk"]["delta"], -0.333333)
        expected = dict(shanten=(12, 0.333333, 0.5, 0.166667, 10),
                        ukeire=(12, 12, 15.666667, 3.666667, 10),
                        risk=(10, 0.6, 0.4, -0.2, 8),
                        rank_gain=(22, 0, 0, 0, 22),
                        adopt=(22, 0.545455, 0.545455, 0, 22),
                        consistent=(22, 1, 1, 0, 22))
        for key, (n, a, b, delta, ties) in expected.items():
            self.assertEqual(self.report["all"][key], dict(
                n=n, baseline=a, candidate=b, delta=delta, ties=ties))

    def test_narrow_tradeoff_and_red_identity(self):
        a, before = q.measure(SAMPLES["narrow"], q.bench.simulate)
        b, after = q.measure(SAMPLES["narrow"], q.cautious)
        self.assertEqual((a["move"], b["move"]), ("riichi:9m", "discard:6s"))
        self.assertEqual([before[k] for k in ("shanten", "ukeire", "risk")], [0, 8, 1])
        self.assertEqual([after[k] for k in ("shanten", "ukeire", "risk")], [1, 30, 0])
        red, values = q.measure(SAMPLES["red"], q.cautious)
        self.assertEqual((red["move"], values["risk"], values["adopt"]), ("discard:0m", 0, 1))

    def test_tied_scores_deposit_and_ron(self):
        self.assertEqual(q.place([25000]*4, 0, (1, 0, 2, 3)), 2)
        for name, gain in (("open", -3), ("narrow", 0), ("direct", 1), ("indirect", 0)):
            _, values = q.measure(SAMPLES[name], q.bench.simulate)
            self.assertEqual(values["rank_gain"], gain)

    def test_missing_one_side_never_imputed(self):
        data = q.compare(lambda req: None, samples=[SAMPLES["direct"]])["all"]
        self.assertEqual(data["baseline"]["legal"], 1)
        self.assertEqual(data["candidate"]["missing"], 1)
        for key in ("shanten", "ukeire", "risk", "rank_gain", "adopt", "consistent"):
            self.assertEqual(data[key], dict(n=0, baseline=None, candidate=None,
                                             delta=None, ties=0))

    def test_stale_same_action_and_unknown_id(self):
        for service in (changed(decision_id=SAMPLES["bank"].decision_id),
                        changed(action_id="a999")):
            data = q.compare(service, samples=[SAMPLES["direct"]])["all"]
            self.assertEqual(data["candidate"]["rejected"], 1)
            self.assertEqual(data["candidate"]["legal"], 0)
            self.assertEqual(data["adopt"]["n"], 0)

    def test_raw_reason_before_local_repair(self):
        data = q.compare(changed(reason="private_marker"), samples=[SAMPLES["open"]])
        self.assertEqual(data["all"]["consistent"]["delta"], -1)
        self.assertEqual(data["all"]["candidate"]["accurate"], 1)
        self.assertNotIn("private_marker", json.dumps(data))

    def test_service_error_counted_without_payload(self):
        def fail(req):
            raise RuntimeError("private_marker")
        data = q.compare(fail, samples=[SAMPLES["press"]])
        self.assertEqual(data["all"]["candidate"]["errors"], 1)
        self.assertEqual(data["all"]["risk"]["n"], 0)
        self.assertNotIn("private_marker", json.dumps(data))

    def test_order_repeatability_and_duplicates(self):
        self.assertEqual(self.report, q.compare(samples=reversed(list(q.fixtures()))))
        with self.assertRaisesRegex(ValueError, "duplicate"):
            q.compare(samples=[SAMPLES["open"]]*2)

    def test_same_tile_different_action_and_reference(self):
        def discard_draw(req):
            action = next(a for a in req.actions if a.kind == "discard" and a.tile == "9m")
            key = f"ukeire.{action.id}"
            return Answer(dict(decision_id=req.decision_id, action_id=action.id,
                               fact_ids=[key], reason=req.facts[key].text))

        data = q.compare(discard_draw, samples=[SAMPLES["open"], SAMPLES["red"]])["all"]
        self.assertEqual(data["rank_gain"]["delta"], 1.5)
        self.assertEqual(data["adopt"]["delta"], -0.5)
        self.assertEqual(data["consistent"]["candidate"], 1)
        self.assertEqual(data["shanten"]["ties"], 1)
