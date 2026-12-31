"""Deterministic paired discard panel and separate virtual timing panel."""
import unittest
from dataclasses import replace

from gate import FORMATS, Pair, Trial, evaluate

BASE = (1, 12, 1, 0, 1, 1)


def samples():
    pairs = [Pair(f"q/{mode}/{rank}/{i}", mode, rank, BASE, BASE)
             for mode in FORMATS for rank in range(1, 5) for i in range(5)]
    trials = [Trial(f"t/{mode}/{i}", mode, end_ms=4200, deadline_ms=6000,
                    source="cloud", complete=True, legal=True, accurate=True,
                    current=True, reference=True, cancelled=False, duplicate=False,
                    leaked=False, timeout=False, missed=False, error=False)
              for mode in FORMATS for i in range(50)]
    return pairs, trials


class GateTests(unittest.TestCase):
    def setUp(self):
        self.p, self.t = samples()

    def result(self):
        return evaluate(self.p, self.t)

    def test_pass_only_in_simulation(self):
        result = self.result()
        self.assertEqual((result["simulation"], result["release"]), ("PASS", "UNKNOWN"))
        self.assertEqual(result, evaluate(reversed(self.p), reversed(self.t)))

    def test_zero_denominators(self):
        result = evaluate([], [])
        self.assertEqual(result["simulation"], "UNKNOWN")
        self.assertEqual(len(result["quality"]), 8)
        for row in result["quality"].values():
            self.assertEqual(set(row["delta"].values()), {None})
        for row in result["timing"].values():
            self.assertIsNone(row["p95"])
            self.assertEqual(set(row["rates"].values()), {None})

    def test_minimum_evidence(self):
        for p, t in [(self.p[1:], self.t), (self.p, self.t[:-1])]:
            self.assertEqual(evaluate(p, t)["simulation"], "UNKNOWN")
        self.p[0] = replace(self.p[0], baseline=None, candidate=None)
        self.assertEqual(self.result()["unknown"], ["east_only/1:pairs"])

    def test_known_loss_overrides_insufficient_pairs(self):
        self.p[0] = replace(self.p[0], candidate=None)
        result = self.result()
        self.assertEqual(result["simulation"], "REJECT")
        self.assertIn("east_only/1:lost_answer", result["reject"])
        self.assertEqual(result["quality"]["east_only/1"]["paired"], 4)

    def test_each_regression_cannot_be_offset_by_other_strata(self):
        for i, name, change in [(0, "shanten", 1), (1, "ukeire", -1),
                                (2, "risk", 1), (3, "rank_gain", -1),
                                (4, "consistent", -1)]:
            with self.subTest(metric=name):
                worse = list(BASE)
                worse[i] += change
                self.p[0] = replace(self.p[0], candidate=tuple(worse))
                self.p[-1] = replace(self.p[-1], baseline=tuple(worse))
                self.assertEqual(self.result()["reject"], ["east_only/1:" + name])

    def test_adoption_diagnostic_only(self):
        self.p[0] = replace(self.p[0], candidate=BASE[:-1] + (0,))
        self.assertEqual(self.result()["simulation"], "PASS")
        self.assertEqual(self.result()["quality"]["east_only/1"]["delta"]["adopt"], -0.2)

    def test_hard_fail_even_one_observation(self):
        for flag in ("legal", "accurate", "current", "reference", "cancelled",
                     "duplicate", "leaked"):
            with self.subTest(flag=flag):
                row = replace(self.t[0], **{flag: not getattr(self.t[0], flag)})
                result = evaluate([], [row])
                self.assertEqual(result["simulation"], "REJECT")
                self.assertEqual(result["reject"], ["safety"])
                self.assertEqual(result["timing"]["east_only"]["timely"], 0)

    def test_short_deadline_exclusive(self):
        self.t[0] = replace(self.t[0], deadline_ms=4201)
        self.assertEqual(self.result()["simulation"], "PASS")
        self.t[0] = replace(self.t[0], deadline_ms=4200)
        self.assertEqual(self.result()["reject"], ["safety"])

    def test_48_of_50_then_47_even_with_perfect_other_format(self):
        self.t[0] = replace(self.t[0], end_ms=5000, source="fallback", timeout=True)
        self.t[1] = replace(self.t[1], end_ms=5001)
        self.t[2] = replace(self.t[2], source="none", missed=True, complete=False)
        result = self.result()
        self.assertEqual(result["simulation"], "PASS")
        row = result["timing"]["east_only"]
        self.assertEqual(row["timely"], 48)
        self.assertEqual(row["rates"]["cloud"], 47/50)
        self.assertEqual(row["rates"]["fallback"], 1/50)
        self.assertEqual(row["rates"]["timeout"], 1/50)
        self.t[3] = replace(self.t[3], complete=False)
        self.assertEqual(self.result()["reject"], ["east_only:timely"])

    def test_exact_95_percent_and_nearest_rank(self):
        self.t.extend(replace(r, decision=r.decision + "/2") for r in self.t[:50])
        for i in range(5):
            self.t[i] = replace(self.t[i], end_ms=5001)
        self.assertEqual(self.result()["simulation"], "PASS")
        self.assertEqual(self.result()["timing"]["east_only"]["p95"], 4200)
        self.t[5] = replace(self.t[5], end_ms=5001)
        self.assertEqual(self.result()["timing"]["east_only"]["p95"], 5001)
        self.assertEqual(self.result()["simulation"], "REJECT")

    def test_fast_stops_do_not_count(self):
        self.t = [replace(r, source="none", complete=False, end_ms=300,
                          reference=False, cancelled=True) for r in self.t]
        self.assertEqual(self.result()["simulation"], "REJECT")
        row = self.result()["timing"]["hanchan"]
        self.assertEqual((row["p50"], row["timely"], row["rates"]["no_reference"]),
                         (300, 0, 1))

    def test_only_fallback_is_insufficient(self):
        self.t = [replace(r, source="fallback", end_ms=4500, timeout=True) for r in self.t]
        self.assertEqual(self.result()["simulation"], "UNKNOWN")
        self.assertEqual(self.result()["timing"]["hanchan"]["rates"]["combined"], 1)

    def test_invalid_input_cannot_pass(self):
        for row in [self.t[0], replace(self.t[0], decision="x", legal=None),
                    replace(self.t[0], decision="x", end_ms=-1),
                    replace(self.t[0], decision="x", mode="unknown"),
                    replace(self.t[0], decision="x", timeout=True)]:
            with self.assertRaises(ValueError):
                evaluate(self.p, self.t + [row])
        for row in [self.p[0], replace(self.p[0], decision="x", candidate=(1,)),
                    replace(self.p[0], decision="x", rank=True)]:
            with self.assertRaises(ValueError):
                evaluate(self.p + [row], self.t)
