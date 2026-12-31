import unittest
from dataclasses import replace

from src.domain import Action, State
from src.mahjong.rank import scenarios, settle
from src.mahjong.scoring import score
from src.rules.match import Rules

RULES = Rules(30000, 4, "negative", True, "tenpai", True, True, True,
              True, True, "leader", (0, 1, 2, 3))


def board(tsumo=False, **changes):
    hand = [r + s for digits, s in (("23456", "m"), ("23455", "p"), ("678", "s"))
            for r in digits]
    data = dict(match_format="east_only", round_wind="E", round_number=4,
                self=1, dealer=0, scores=[29000, 27000, 23000, 21000],
                riichi=[False]*4, honba=0, sticks=0, hand=hand + ["1m"]*tsumo,
                draw="1m" if tsumo else None, discards=[[] for _ in range(4)],
                melds=[[] for _ in range(4)], dora_indicators=["7z"])
    return State(dict(data, **changes))


def rows(state, rules=RULES, basics=(240, 320, 500, 1000, 2000)):
    return {(r.winner, r.discarder): r for r in scenarios(state, rules, basics=basics)}


class RankTests(unittest.TestCase):
    def test_tie_direct_and_indirect(self):
        state = board()
        table = rows(state, basics=None)
        direct = table[1, 0]
        self.assertEqual(direct.results[0].transition.scores, (28000, 28000, 23000, 21000))
        self.assertEqual(direct.minimum(1).deltas, (-1300, 1300, 0, 0))
        self.assertEqual(table[1, 2].minimum(1).deltas, (0, 2300, -2300, 0))
        preferred = replace(RULES, tie_order=(1, 0, 2, 3))
        self.assertEqual(rows(state, preferred)[1, 0].minimum(1).basic, 240)
        tied = board(scores=[28000, 28000, 23000, 21000])
        self.assertEqual(rows(tied, preferred)[1, 0].results[0].before, 1)
        self.assertEqual(rows(tied)[1, 0].results[0].before, 2)

    def test_east_four_formats(self):
        east = rows(board())[1, 0]
        half = rows(board(match_format="hanchan"))[1, 0]
        self.assertEqual(east.minimum(1).transition.action, "extend")
        self.assertEqual(east.minimum(1, final=True).basic, 1000)
        self.assertEqual(half.minimum(1).transition.action, "advance")
        self.assertIsNone(half.minimum(1, final=True))
        for row in (east, half):
            nxt = row.minimum(1).transition.next_hand
            self.assertEqual((nxt.round_wind, nxt.round_number, nxt.dealer), ("S", 1, 1))

    def test_south_four_dealer(self):
        state = board(match_format="hanchan", round_wind="S", dealer=1)
        row = rows(state)[1, 0]
        low = row.results[0]
        self.assertEqual(low.deltas, (-1500, 1500, 0, 0))
        self.assertEqual(low.transition.action, "repeat")
        self.assertEqual(low.transition.next_hand.honba, 1)
        stop = row.minimum(1, final=True)
        self.assertEqual((stop.transition.scores[1], stop.transition.reason), (30000, "dealer_stop"))
        self.assertIsNone(rows(state, replace(RULES, win_stop=False))[1, 0].minimum(1, final=True))

    def test_extension(self):
        row = rows(board(round_wind="S", round_number=1, dealer=1))[1, 0]
        self.assertEqual(row.results[0].transition.action, "repeat")
        self.assertEqual(row.minimum(1, final=True).transition.reason, "target")
        last = rows(board(round_wind="S", dealer=1))[1, 0]
        self.assertEqual(last.results[0].transition.reason, "extension_limit")

    def test_deal_in_hold(self):
        state = board(scores=[27000, 29000, 23000, 21000], dealer=2)
        table = rows(state, basics=None)
        self.assertIsNone(table[0, 1].max_hold)
        self.assertEqual(table[0, 1].first_drop.after, 2)
        preferred = replace(RULES, tie_order=(1, 0, 2, 3))
        danger = rows(state, preferred, None)[0, 1]
        self.assertEqual(danger.max_hold.deltas[1], -1000)
        self.assertEqual(danger.first_drop.deltas[1], -1300)
        self.assertEqual(table[0, 3].first_drop.deltas[1], 0)
        self.assertIsNone(table[1, None].first_drop)

    def test_tsumo(self):
        table = rows(board(), basics=None)
        self.assertEqual(table[1, None].minimum(1).deltas, (-700, 1500, -400, -400))
        self.assertEqual(table[0, None].results[0].deltas, (1500, -500, -500, -500))
        self.assertEqual(table[2, None].results[0].deltas, (-500, -300, 1100, -300))

    def test_scoring_bridge(self):
        for tsumo, delta in [(True, (-900, 2100, -600, -600)), (False, (-1600, 1600, 0, 0))]:
            state = board(tsumo, honba=2, sticks=3, scores=[29000, 25000, 22000, 21000])
            original = state.to_dict()
            act = Action(dict(id="a", kind="tsumo" if tsumo else "ron", target=int(tsumo), tile="1m"))
            value = score(state, act)
            p = settle(state, RULES, act, value)
            self.assertEqual(p.deltas, delta)
            self.assertEqual(p.transition.scores[1], 28000 + delta[1])
            self.assertEqual((p.transition.sticks, sum(p.transition.scores), p.gain), (0, 100000, 1))
            self.assertEqual(p, rows(state, basics=[value.basic])[1, None if tsumo else 0].results[0])
            self.assertEqual(state.to_dict(), original)
            for bad in (None, replace(value, pot=0), replace(value, deltas=(0,)*4)):
                with self.assertRaises(ValueError):
                    settle(state, RULES, act, bad)

    def test_all_seats(self):
        for dealer in range(4):
            state = board(dealer=dealer, self=dealer, sticks=1, honba=1,
                          scores=[28000, 27000, 23000, 21000])
            table = rows(state, basics=[2000, 240, 240])
            self.assertEqual(len(table), 16)
            for (winner, loser), row in table.items():
                self.assertEqual([p.basic for p in row.results], [240, 2000])
                for p in row.results:
                    self.assertEqual(sum(p.deltas), 0)
                    self.assertEqual(sum(p.transition.scores), 100000)
                    self.assertEqual(p.transition.scores[winner],
                                     state.scores[winner] + p.deltas[winner] + 1000)
                    self.assertEqual({i for i, d in enumerate(p.deltas) if d < 0},
                                     {loser} if loser is not None else set(range(4)) - {winner})

    def test_unknown_and_invalid(self):
        for changes in (dict(sticks=None), dict(dealer=None), dict(honba=None),
                        dict(scores=[None]*4), dict(match_format="unknown"),
                        dict(round_wind="W"), dict(round_number=None)):
            with self.assertRaises(ValueError):
                rows(board(**changes))
        for rules in (None, Rules(), replace(RULES, tie_order=(0, 0, 1, 2))):
            with self.assertRaises(ValueError):
                rows(board(), rules)
        for ladder in ([], [True], [0], [-1]):
            with self.assertRaises(ValueError):
                rows(board(), basics=ladder)
        with self.assertRaises(ValueError):
            rows(board())[1, 0].minimum(0)

    def test_pot_reaches_target(self):
        state = board(scores=[28000, 27000, 22000, 21000], sticks=2)
        p = rows(state)[1, 0].minimum(1, final=True)
        self.assertEqual(p.transition.scores, (27000, 30000, 22000, 21000))
        self.assertEqual(p.transition.reason, "target")
        self.assertEqual(p.deltas[1], 1000)

    def test_early_bust_and_three_places(self):
        state = board(round_number=1, scores=[34000, 20000, 25000, 21000])
        row = rows(state, basics=[2000, 8000, 16000])[1, 3]
        self.assertEqual(row.minimum(1).gain, 3)
        self.assertEqual(row.minimum(1, final=True).transition.reason, "bust")
        self.assertEqual(row.results[2].transition.scores, (34000, 84000, 25000, -43000))
