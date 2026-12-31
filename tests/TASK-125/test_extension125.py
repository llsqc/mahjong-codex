"""Scope: zero-honba nondealer tsumo only, no calls or riichi."""
from copy import deepcopy
import unittest

from extension125 import OUT, build, codec, dependency, regular

schema = dependency(115, "schema")
checks = dependency(121, "checks")
bridge = dependency(121, "bridge")


def terminal(before, after, last):
    if (max(after) >= 30000) != last:
        raise ValueError("termination")
    if last and after.index(max(after)) == before.index(max(before)):
        raise ValueError("no reversal")


class Extension125(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.records = [schema.load_record(p) for p in sorted(OUT.glob("*.json"))]

    def test_inventory_and_codec(self):
        rows = schema.index_directory(OUT)
        self.assertEqual([r["hands"] for r in rows], [5, 6, 9, 10])
        baseline = [schema.load_record(p) for p in regular.OUT.glob("demo-*.json")]
        self.assertEqual(len(baseline), 20)
        self.assertEqual(len(codec.deduplicate(baseline + self.records)), 24)
        for i, record in enumerate(self.records, 1):
            path = OUT / f"complex-125-{i:02}.json"
            data = path.read_bytes()
            self.assertEqual(codec.loads(data), record)
            self.assertEqual(codec.dumps(build(i)[0]), data)
            self.assertEqual(record["format"], "east_only" if i <= 2 else "hanchan")
            self.assertEqual(record["theme"], "random")

    def test_settlement_and_extension(self):
        for i, record in enumerate(self.records, 1):
            events = record["events"]
            starts = [e for e in events if e["type"] == "start_kyoku"]
            length = 4 if i <= 2 else 8
            ledger = build(i)[1]
            self.assertEqual(len(starts), len(ledger))
            checks.notes(record, record["annotations"])
            self.assertEqual([a["seq"] for a in record["annotations"]],
                             [item[0] for item in ledger[length-1:]])
            scores = [25000]*4
            for index, (seq, han, fu, delta) in enumerate(ledger):
                start = starts[index]
                dealer = index % 4
                self.assertEqual([start[k] for k in ("bakaze", "kyoku", "oya", "honba",
                                                     "kyotaku", "scores")],
                                 ["ESW"[index//4], dealer+1, dealer, 0, 0, scores])
                win = events[seq-1]
                actor = win["actor"]
                self.assertEqual((win["type"], win["target"]), ("hora", actor))
                self.assertNotEqual(dealer, actor)
                self.assertTrue(1 <= han <= 4)
                base = min(2000, fu * 2**(han+2))
                payment = [-100*((base*(2 if seat == dealer else 1)+99)//100)
                           for seat in range(4)]
                payment[actor] -= sum(payment)
                self.assertEqual(payment, delta)
                self.assertEqual(win["deltas"], payment)
                after = [s+d for s, d in zip(scores, payment)]
                if index >= length-1:
                    terminal(scores, after, index == len(starts)-1)
                scores = after
            self.assertEqual(scores, record["final_scores"])
            self.assertEqual(scores.index(max(scores)), [3, 0, 1, 0][i-1])

    def test_bad_streams(self):
        for field in ("hand", "draw", "order", "wind", "balance"):
            with self.subTest(field=field), self.assertRaises(ValueError):
                record = deepcopy(self.records[0])
                events = record["events"]
                pos = max(j for j, e in enumerate(events) if e["type"] == "start_kyoku")
                if field == "hand":
                    events[pos]["tehais"][1][0] = "E"
                elif field == "draw":
                    events[pos+3]["pai"] = "E"
                elif field == "order":
                    events[pos+1], events[pos+2] = events[pos+2], events[pos+1]
                elif field == "wind":
                    events[pos]["bakaze"] = "W"
                else:
                    events[-3]["deltas"][1] += 100
                schema.validate(record)

    def test_threshold_and_duplicates(self):
        before = [27000, 25000, 23000, 25000]
        terminal(before, [24000, 30000, 22000, 24000], True)
        for after, last in (([24000, 29900, 22100, 24000], True),
                            ([24000, 30000, 22000, 24000], False),
                            ([31000, 23000, 22000, 24000], True)):
            with self.assertRaises(ValueError):
                terminal(before, after, last)
        first = self.records[0]
        self.assertEqual(codec.deduplicate([first, dict(first, match_id="duplicate")]), [first])

    def test_frozen_replay(self):
        for record, row in zip(self.records, bridge.replay(self.records), strict=True):
            with self.subTest(match=record["match_id"]):
                self.assertNotIn("error", row)
                self.assertEqual(row["count"], len(record["events"]))
                checks.compare(checks.inspect(record), record["events"], row)


if __name__ == "__main__":
    unittest.main()
