import unittest
from hashlib import sha256

from src.replay.simulation import scenario, simulate


class Matches(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.east, cls.south = [], []
        cls.short = simulate("east_only", "east", observe=cls.east.append)
        cls.long = simulate("hanchan", "south", observe=cls.south.append)

    def test_calendar_and_final_payment(self):
        for report, turns, winds, scores in (
            (self.short, self.east, "E", (17900, 33300, 22900, 25900)),
            (self.long, self.south, "ES", (12900, 43300, 22900, 20900)),
        ):
            calendar = [(w, n, 0) for w in winds for n in range(1, 5)]
            calendar.append((winds[-1], 4, 1))
            hands = report["boundaries"]
            self.assertEqual([(h["wind"], h["number"], h["honba"]) for h in hands], calendar)
            self.assertEqual([h["action"] for h in hands],
                             ["advance"] * (len(calendar) - 2) + ["repeat", "end"])
            self.assertEqual(report["scores"], scores)
            self.assertEqual(len(turns), len(calendar) * 3)
            for i, turn in enumerate(turns):
                self.assertEqual(turn.prefix.hand_id, str(i // 3 + 1))
                self.assertEqual(turn.memory.strategy.phase,
                                 "last" if i >= len(turns) - 6 else "regular")

    def test_cross_match_and_hand_cleanup(self):
        ids = set()
        for turns, match in ((self.east, "east"), (self.south, "south")):
            for i, turn in enumerate(turns):
                key = turn.prefix.decision_id
                self.assertNotIn(key, ids)
                ids.add(key)
                self.assertEqual(turn.prefix.match_id, match)
                self.assertEqual(turn.decision.decision_id, key)
                self.assertEqual(turn.memory.decision_id, key)
                self.assertEqual(turn.request.decision_id, key)
                state = turn.request.state
                if i == 0:
                    self.assertEqual(tuple(state.scores), (25000,) * 4)
                    self.assertFalse(any(state.discards))
                    self.assertEqual(state.remaining, 69)
                if i % 3 == 0:
                    self.assertFalse(state.discards[0])
                    self.assertIn("1z", state.hand)
                    self.assertEqual(turn.decision.source, "cloud")

    def test_actual_discard_replaces_suggestion(self):
        for report, turns in ((self.short, self.east), (self.long, self.south)):
            self.assertEqual(report["overrides"], len(turns) // 3)
            for first, second in zip(turns[::3], turns[1::3]):
                self.assertEqual(first.decision.action.tile, "4m")
                state = second.request.state
                self.assertIn("4m", state.hand)
                self.assertNotIn("1z", state.hand)
                self.assertEqual(state.discards[0][0]["tile"], "1z")

    def test_late_and_cancelled_replies(self):
        for report, turns in ((self.short, self.east), (self.long, self.south)):
            late, cancelled = turns[1:3]
            self.assertEqual((late.late, cancelled.late), (1, 1))
            self.assertEqual(late.decision.source, "fallback")
            self.assertEqual(late.decision.action, late.decision.reference)
            self.assertEqual(late.decision.fallback_reason, "timeout")
            self.assertEqual(cancelled.decision.source, "none")
            self.assertIsNone(cancelled.decision.action)
            self.assertEqual(cancelled.decision.fallback_reason, "cancelled")
            metrics = report["metrics"]
            self.assertEqual(metrics["overall"]["opportunities"], len(turns))
            counts = metrics["overall"]["counts"]
            self.assertEqual(counts["failed"], 1)
            self.assertEqual(counts["expired_result"], 2)
            self.assertEqual(counts["illegal_display"] + counts["expired_display"], 0)
            for turn, row in zip(turns, metrics["decisions"], strict=True):
                self.assertEqual(sha256(turn.prefix.decision_id.encode()).hexdigest(),
                                 row["decision_id"])
                self.assertIn("local", row["ms"])
                self.assertIn("cloud", row["ms"])

    def test_future_and_hidden_mutations(self):
        rows = list(scenario("east_only"))
        rows[1]["tehais"][1] = ["9m"] * 13  # deliberately impossible hidden sentinel
        for row in rows:
            if row["type"] == "tsumo" and row["actor"] != 0:
                row["pai"] = "7s"
        cursor = self.east[1].prefix.source_seq
        rows[cursor]["pai"] = rows[cursor + 1]["pai"] = "7s"
        changed = []
        simulate("east_only", "east", rows, observe=changed.append)
        self.assertEqual(changed[0], self.east[0])
        self.assertNotEqual(changed[1].request, self.east[1].request)
        self.assertEqual(changed[2].request.state.discards[0][-1]["tile"], "7s")
        self.assertEqual(changed[3:], self.east[3:])
        for turn in changed:
            for event in turn.prefix.events:
                if event.kind == "draw" and event.actor != 0:
                    self.assertIsNone(event.payload["tile"])

    def test_streaming_no_lookahead(self):
        observed = []

        def stream():
            for index, row in enumerate(scenario("east_only")):
                if index == 3:
                    self.assertEqual(len(observed), 1)
                yield row
        simulate("east_only", "stream", stream(), observe=observed.append)

    def test_invalid_settlement_and_next_hand(self):
        rows = list(scenario("east_only"))
        win = next(i for i, r in enumerate(rows) if r["type"] == "hora")
        rows[win + 2]["scores"][0] += 100
        with self.assertRaisesRegex(ValueError, "boundary"):
            simulate("east_only", "score", rows)
        rows[win]["deltas"][0] += 100
        with self.assertRaisesRegex(ValueError, "settlement"):
            simulate("east_only", "payment", rows)

    def test_reject_incomplete_and_out_of_order(self):
        rows = list(scenario("east_only"))
        with self.assertRaisesRegex(ValueError, "missing_end"):
            simulate("east_only", "cut", rows[:3])
        with self.assertRaisesRegex(ValueError, "source_order"):
            simulate("east_only", "gap", rows[:2] + [dict(rows[2], seq=4)])
        rows[1]["honba"] = 1
        with self.assertRaisesRegex(ValueError, "boundary"):
            simulate("east_only", "bad", rows)
