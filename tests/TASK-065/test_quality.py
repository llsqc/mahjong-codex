import unittest
from dataclasses import replace
from itertools import count
from unittest.mock import Mock, patch

from benchmarks.akagi_quality.__main__ import measure, run, summary
from benchmarks.akagi_quality.cases import (
    FORMATS, authored, draws, enumerate_sample, missing, samples, scenario, snapshot,
)
from src.akagi import AdapterError
from src.domain import Reference
from src.mahjong.scoring import score


def reference(key, action):
    return Reference(dict(decision_id=key, action_id=action, ranked=[action]))


class Quality(unittest.TestCase):
    def test_audit(self):
        rows = list(missing())
        self.assertEqual(len(rows), 22)
        self.assertEqual({r["status"] for r in rows}, {"missing_prefix"})
        bad = [{"id": rows[0]["id"], "input": {}},
               {"id": "extra", "input": {"match_format": "east_only"}}]
        self.assertEqual(summary(list(missing(bad)))["unmatched"], 23)

    @patch("src.akagi.decide", side_effect=AssertionError)
    def test_inventory(self, real):
        def fake(p, key, legal):
            self.assertEqual(p.decision_id, key)
            self.assertTrue(all(e.payload["tile"] is None for e in p.events
                                if e.kind == "draw" and e.actor != 0))
            return reference(key, legal.require_complete()[0].id)
        report = run(fake, count().__next__)
        overall = report["overall"]
        self.assertEqual(len({r["id"] for r in report["rows"]}), 78)
        self.assertEqual([report["sources"][k]["mapped"] for k in ("053", "044", "063", "065")],
                         [0, 42, 2, 12])
        self.assertEqual(overall["labeled"], 12)
        self.assertEqual(overall["cold_ms"]["p95"], 1000)
        real.assert_not_called()

    def test_future(self):
        rows = list(scenario("east_only"))
        first = next(draws("east_only", rows))
        rows[first.prefix.source_seq + 1]["pai"] = "1p"
        self.assertEqual(next(draws("east_only", rows)), first)

    def test_ron_projection(self):
        for fmt in FORMATS:
            for sample in list(authored(fmt))[3:]:
                state = snapshot(sample.prefix)
                actions = enumerate_sample(sample).require_complete()
                ron = next(a for a in actions if a.kind == "ron")
                delta = score(state, ron).deltas
                self.assertEqual(delta[0], 1300)
                self.assertEqual(delta[ron.target], -1300)
                self.assertEqual(state.scores[0]+1300 > state.scores[1]+delta[1],
                                 sample.preferred == ("ron",))

    def test_invalid_and_stale(self):
        sample = next(authored("east_only"))
        for reply in (None, reference("stale/1/1", "a0"),
                      reference(sample.prefix.decision_id, "outside")):
            row = measure(sample, Mock(return_value=reply), count().__next__)
            self.assertEqual(row["status"], "invalid")
            self.assertNotIn("hit", row)

    def test_incomplete(self):
        fake = Mock()
        sample = replace(next(authored("hanchan")), buttons="")
        row = measure(sample, fake, count().__next__)
        self.assertEqual(row["status"], "incomplete")
        self.assertIsNone(summary([row])["cold_ms"])
        fake.assert_not_called()

    def test_failures_keep_denominators(self):
        sample = next(authored("hanchan"))
        rows = []
        for i in range(1, 21):
            fake = Mock(side_effect=AdapterError("timeout" if i == 20 else "unsupported"))
            rows.append(measure(sample, fake, iter([0, i / 1000]).__next__))
        totals = summary(rows)
        self.assertEqual(totals["cold_ms"]["p95"], 19)
        self.assertEqual([totals[k] for k in ("evaluated", "labeled", "mapped", "hits",
                                             "unsupported", "timeout")], [20, 20, 0, 0, 19, 1])

    def test_strategy(self):
        sample = next(authored("hanchan"))
        for kind in ("discard", "tsumo"):
            def fake(p, key, legal):
                return reference(key, next(a.id for a in legal.actions if a.kind == kind))
            row = measure(sample, fake, count().__next__)
            self.assertEqual(row["hit"], kind == "tsumo")
