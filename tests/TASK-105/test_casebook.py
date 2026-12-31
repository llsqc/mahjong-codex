import unittest
from dataclasses import replace

from casebook import ROOM, cases, checked, evaluate
from src.decision.endgame import compare
from src.domain import State, Tile
from src.mahjong.actions import PassedWin
from src.mahjong.scoring import Events
from src.mahjong.shanten import calculate


class CasebookTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = tuple(cases())
        cls.by_name = {c.name: c for c in cls.rows}

    def test_inventory(self):
        self.assertEqual(len(self.rows), 23)
        self.assertEqual(len(self.by_name), 23)
        for c in self.rows:
            with self.subTest(c.name):
                self.assertTrue(c.reason.strip() and c.source.startswith("TASK-"))
                self.assertEqual(sum(c.state.scores) + c.state.sticks*1000, 100000)
                self.assertEqual(c.state, State.from_json(c.state.to_json()))

    def test_legal_signatures(self):
        for c in self.rows:
            with self.subTest(c.name):
                result = evaluate(c)
                self.assertEqual(result.reasons, c.errors)
                expected = [("discard", None, t, t == "9m", ()) for t in c.discards]
                for kind in c.legal:
                    expected.append({
                        "ron": ("ron", c.window.target, c.window.tile, None, ()),
                        "pass": ("pass", None, None, None, ()),
                        "riichi": ("riichi", None, "9m", True, ()),
                    }[kind])
                self.assertCountEqual([a.signature() for a in result.actions], expected)
                if c.errors:
                    with self.assertRaisesRegex(ValueError, "no_decision"):
                        result.require_complete()
                else:
                    self.assertTrue(result.require_complete())

    def test_shape_and_waits(self):
        for c in self.rows:
            with self.subTest(c.name):
                hand = list(c.state.hand)
                if c.state.draw:
                    hand.remove("9m")
                self.assertEqual(getattr(calculate(hand), c.shape), 0)
                if c.window.tile:
                    result = evaluate(c)
                    base = Tile(c.window.tile).base
                    waits = {"regular": {"5s", "8s"} if c.goal else {"5m"},
                             "kokushi": {"1m"}, "chiitoitsu": {"5s"}}
                    self.assertEqual(result.waits, waits[c.shape])
                    self.assertEqual(result.river_furiten, c.name == "pairs-river")
                    self.assertEqual(getattr(calculate(hand+[base]), c.shape) == -1,
                                     c.name != "pairs-miss")

    def test_rank_and_calendar(self):
        for c in self.rows:
            if c.goal:
                with self.subTest(c.name):
                    actions = evaluate(c).require_complete()
                    p = compare(c.state, actions, ROOM, c.goal, scoring=Events()).ron
                    t = p.transition
                    self.assertEqual((p.before, p.after, t.action), c.projection)
                    scores = list(c.state.scores)
                    scores[0] += 1300
                    scores[c.window.target] -= 1300
                    self.assertEqual(t.scores, tuple(scores))
                    if t.action == "end":
                        self.assertIsNone(t.next_hand)
                    else:
                        self.assertEqual((t.next_hand.round_wind, t.next_hand.round_number),
                                         ("W" if c.name == "south-extra" else "S", 1))

    def test_same_tile_next_turn(self):
        first, second = (self.by_name[k].state for k in ("two-ready", "same-next"))
        self.assertEqual(first.hand, second.hand)
        self.assertEqual((first.draw, second.draw), ("9m", "9m"))
        self.assertEqual(first.remaining - second.remaining, 4)
        for before, after in zip(first.discards, second.discards):
            self.assertEqual(before, after[:-1])
        self.assertEqual(second.discards[0][-1], dict(tile="9m", tsumogiri=True))
        self.assertEqual(sum(second.riichi), 2)

    def test_repeat_and_permutation(self):
        self.assertEqual(tuple(cases()), self.rows)
        for c in self.rows:
            with self.subTest(c.name):
                data = c.state.to_dict()
                data["hand"].reverse()
                self.assertEqual(evaluate(c), evaluate(replace(c, state=checked(data))))

    def test_invalid_counts_and_identity(self):
        for code, change in (
            ("hand_size", lambda d: d["hand"].extend(["1z"])),
            ("tile_count", lambda d: d["discards"][1].extend(["5m"]*3)),
            ("five_quota", lambda d: d["dora_indicators"].append("0m")),
            ("five_quota", lambda d: d["discards"][2].extend(["5p"]*2)),
            ("draw", lambda d: d.update(draw="0p")),
        ):
            with self.subTest(code):
                data = self.by_name["two-ready"].state.to_dict()
                change(data)
                with self.assertRaisesRegex(ValueError, code):
                    checked(data)

    def test_called_tile_and_kan_conflicts(self):
        c = self.by_name["rob-added"]
        data = c.state.to_dict()
        data["discards"][3][0] = "5m"
        with self.assertRaisesRegex(ValueError, "missing_pon"):
            checked(data)
        wrong = replace(c, window=replace(c.window, tile="5m"))
        self.assertEqual(evaluate(wrong).reasons, ("hand_or_window",))

    def test_conflicting_or_missing_evidence(self):
        c = self.by_name["pairs-red"]
        for bad, reason in (
            (replace(c, passed=PassedWin.RIICHI), "passed_conflict"),
            (replace(c, passed=PassedWin.UNKNOWN), "passed_unknown"),
            (replace(c, window=replace(c.window, buttons=frozenset())), "buttons"),
        ):
            with self.subTest(reason):
                with self.assertRaisesRegex(ValueError, reason):
                    evaluate(bad).require_complete()
