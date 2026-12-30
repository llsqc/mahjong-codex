import json
import unittest
from dataclasses import replace
from pathlib import Path

from src.domain import State
from src.rules.match import NextHand, Outcome, Rules, Transition, phase, resolve

BASE = json.loads((Path(__file__).resolve().parents[2] / "contracts/example.json")
                  .read_text(encoding="utf8"))["state"]
ROOM = Rules(target=30000, extra_rounds=4, bust="negative", repeat_win=True,
             repeat_draw="tenpai", repeat_abort=True, win_stop=True,
             draw_stop=False, sudden_death=True, hard_cap=True,
             final_pot="leader", tie_order=(2, 3, 0, 1))
WIN = Outcome("win", winner=0)
READY = Outcome("draw", dealer_tenpai=True)
NOT_READY = Outcome("draw", dealer_tenpai=False)


def table(**changes):
    return State({**BASE, "scores": [30000, 25000, 25000, 20000],
                  "honba": 2, **changes})


class MatchTest(unittest.TestCase):
    def test_same_east_four_switch_repeatedly(self):
        for fmt in ("east_only", "hanchan", "unknown") * 2:
            state = table(match_format=fmt)
            before = state.to_json()
            step = resolve(state, WIN, ROOM)
            self.assertEqual((phase(state), step.action, step.next_hand), {
                "east_only": ("last", "end", None),
                "hanchan": ("regular", "advance", NextHand("S", 1, 0, 0)),
                "unknown": ("unknown", "unknown", None),
            }[fmt])
            self.assertEqual(state.to_json(), before)

    def test_south_four_dealer(self):
        state = table(round_wind="S", scores=[20000, 25000, 25000, 30000])
        win = Outcome("win", 3)
        self.assertEqual(resolve(state, win, ROOM).reason, "dealer_stop")
        for result, room in ((win, replace(ROOM, win_stop=False)),
                             (READY, ROOM), (Outcome("abort"), ROOM)):
            step = resolve(state, result, room)
            self.assertEqual(step.action, "repeat")
            self.assertEqual(step.next_hand, NextHand("S", 4, 3, 3))
        self.assertEqual(resolve(state, READY, replace(ROOM, draw_stop=True)).reason,
                         "dealer_stop")
        self.assertEqual(resolve(state, NOT_READY, ROOM).action, "end")
        self.assertEqual(resolve(table(round_wind="S"), win, ROOM).action, "repeat")

    def test_draw_rotation(self):
        state = table(sticks=2)
        for result, room in ((NOT_READY, ROOM),
                             (Outcome("abort"), replace(ROOM, repeat_abort=False)),
                             (READY, replace(ROOM, repeat_draw="never"))):
            step = resolve(state, result, room)
            self.assertEqual(step.next_hand, NextHand("S", 1, 0, 3))
            self.assertEqual(step.sticks, 2)
        self.assertEqual(resolve(state, Outcome("draw"),
                                 replace(ROOM, repeat_draw="always")).action, "repeat")

    def test_extension_and_limits(self):
        for fmt, wind, extra in (("east_only", "E", "S"), ("hanchan", "S", "W")):
            state = table(match_format=fmt, round_wind=wind, scores=[25000] * 4)
            step = resolve(state, WIN, ROOM)
            self.assertEqual(step.action, "extend")
            self.assertEqual(step.next_hand, NextHand(extra, 1, 0, 0))
            self.assertEqual(resolve(state, WIN, replace(ROOM, extra_rounds=0)).reason,
                             "no_extension")
            cap = table(match_format=fmt, round_wind=extra, scores=[25000] * 4)
            self.assertEqual(phase(cap), "extension")
            self.assertEqual(resolve(cap, READY, ROOM).reason, "extension_limit")
            self.assertEqual(resolve(cap, READY, replace(ROOM, hard_cap=False)).action,
                             "repeat")
            self.assertEqual(resolve(cap, WIN, replace(ROOM, extra_rounds=3)).action,
                             "unknown")
            early = table(match_format=fmt, round_wind=extra, round_number=1)
            self.assertEqual(resolve(early, READY, ROOM).reason, "target")
            self.assertEqual(resolve(early, READY, replace(ROOM, sudden_death=False)).action,
                             "repeat")

    def test_pot_before_target_and_after_final_draw(self):
        state = table(round_wind="S", scores=[29000, 25000, 25000, 20000], sticks=1)
        step = resolve(state, WIN, ROOM)
        self.assertEqual((step.reason, step.scores[0], step.sticks), ("target", 30000, 0))
        self.assertEqual(resolve(state, NOT_READY, ROOM).action, "extend")
        tied = table(round_wind="S", scores=[30000, 20000, 30000, 18000], sticks=2)
        step = resolve(tied, NOT_READY, ROOM)
        self.assertEqual(step.ranking, (2, 0, 1, 3))
        self.assertEqual((step.scores[2], step.sticks), (32000, 0))
        kept = resolve(tied, NOT_READY, replace(ROOM, final_pot="unclaimed"))
        self.assertEqual((kept.scores, kept.sticks), (tied.scores, 2))

    def test_tie_controls_stop(self):
        state = table(round_wind="S", scores=[30000, 20000, 20000, 30000])
        self.assertEqual(resolve(state, Outcome("win", 3), ROOM).action, "end")
        other = replace(ROOM, tie_order=(0, 1, 2, 3))
        self.assertEqual(resolve(state, Outcome("win", 3), other).action, "repeat")

    def test_bust_overrides_repeat(self):
        zero = table(round_number=1, scores=[50000, 0, 25000, 25000])
        negative = table(round_number=1, scores=[50100, -100, 25000, 25000])
        self.assertEqual(resolve(zero, READY, ROOM).action, "repeat")
        self.assertEqual(resolve(zero, READY, replace(ROOM, bust="nonpositive")).reason,
                         "bust")
        self.assertEqual(resolve(negative, READY, ROOM).reason, "bust")
        self.assertEqual(resolve(negative, READY, replace(ROOM, bust="off")).action,
                         "repeat")

    def test_incomplete_or_invalid(self):
        for key in ("round_number", "round_wind", "sticks", "honba", "dealer", "scores"):
            state = table(**{key: [None] * 4 if key == "scores" else None})
            self.assertEqual(resolve(state, WIN, ROOM).action, "unknown")
        for room in (None, Rules(), replace(ROOM, target=None), replace(ROOM, bust="other"),
                     replace(ROOM, tie_order=(0, 1, 1, 3)), replace(ROOM, extra_rounds=9),
                     replace(ROOM, hard_cap=1)):
            self.assertEqual(resolve(table(), WIN, room), Transition("unknown", "rules"))
        for result in (None, Outcome("draw"), Outcome("win", False), Outcome("win", 4),
                       Outcome("abort", 0), Outcome("draw", dealer_tenpai=1), Outcome("?")):
            self.assertEqual(resolve(table(), result, ROOM), Transition("unknown", "outcome"))

    def test_schedule_invariants(self):
        for fmt, count in (("east_only", 8), ("hanchan", 12)):
            for i in range(count):
                state = table(match_format=fmt, round_wind="ESW"[i // 4],
                              round_number=i % 4 + 1, dealer=i % 4,
                              scores=[24000, 25000, 25000, 25000], sticks=1)
                for result in (Outcome("win", i % 4), Outcome("win", (i + 1) % 4),
                               READY, NOT_READY, Outcome("abort")):
                    step = resolve(state, result, ROOM)
                    self.assertEqual(sum(step.scores) + step.sticks * 1000, 100000)
                    if i == count - 1:
                        self.assertEqual(step.action, "end")
                        self.assertIsNone(step.next_hand)
                        continue
                    repeat = result.kind == "abort" or result == READY or result.winner == i % 4
                    n = i if repeat else i + 1
                    self.assertEqual(step.next_hand, NextHand(
                        "ESW"[n // 4], n % 4 + 1, n % 4, 3 if repeat or result == NOT_READY else 0))
