import unittest
from dataclasses import replace
from unittest.mock import patch

from src.domain import Action, State
from src.mahjong.lookahead import search
from src.mahjong.ukeire import for_discards

HAND = "1p 2p 3p 7p 8p 9p 1s 2s 3s 5z 5z 3m 4m 6m"
REDS = (1, 1, 1)


def snapshot(hand=HAND, **changes):
    data = dict(match_format="hanchan", round_wind="E", round_number=1,
                honba=0, sticks=0, self=0, dealer=0, scores=[25000] * 4,
                hand=hand.split(), draw=hand.split()[-1], discards=[[], [], [], []],
                melds=[[], [], [], []], dora_indicators=[])
    return State({**data, **changes})


def cut(tile="6m", drawn=True, kind="discard"):
    return Action(dict(id=kind + tile, kind=kind, tile=tile, tsumogiri=drawn))


ACTIONS = [cut(), cut("3m", False)]


def run_full(state, actions=ACTIONS, **kwargs):
    result = search(state, actions, max_probes=100000, reds=REDS, **kwargs)
    assert result.complete
    return result.projections


class SearchTests(unittest.TestCase):
    def test_shape_change(self):
        state = snapshot()
        wide, narrow = run_full(state)
        self.assertEqual((wide.current.shanten, narrow.current.shanten), (0, 0))
        self.assertEqual(wide.current.waits, ("2m", "5m"))
        self.assertEqual(narrow.current.waits, ("5m",))
        self.assertEqual((wide.current.unseen, narrow.current.unseen), (8, 4))
        reference = for_discards(state, ACTIONS)
        for p in (wide, narrow):
            self.assertEqual(reference[p.action_id].improvements,
                             tuple((t.base, t.unseen) for t in p.current.improvements))
        branches = {b.draw: b for b in narrow.branches}
        self.assertEqual(branches["0m"].after_draw, -1)
        self.assertFalse(branches["5m"].choices)
        # Redraw the discarded 3m, cut 6m, recover the two-sided wait.
        self.assertEqual(branches["3m"].choices[0], wide.current)
        shuffled = State({**state.to_dict(), "hand": list(reversed(state.hand))})
        self.assertEqual(run_full(shuffled), (wide, narrow))

    def test_one_away_to_tenpai(self):
        state = snapshot(HAND.replace("3s", "7z"))
        p, = run_full(state, [cut()])
        self.assertEqual(p.current.shanten, 1)
        self.assertIn("3s", [t.base for t in p.current.improvements])
        branch = next(b for b in p.branches if b.draw == "3s")
        self.assertEqual(branch.after_draw, 0)
        best = branch.choices[0]
        self.assertEqual((best.discard, best.shanten, best.waits), ("7z", 0, ("2m", "5m")))
        self.assertTrue(any(c.shanten > 0 for c in branch.choices))

    def test_exhaustive_pair_oracle(self):
        # Four fixed triplets leave exactly one pair to make. Enumerate
        # physical copies without shanten, ukeire or a search helper.
        groups = [dict(kind="pon", tile=t, target=1, consumed=[t, t])
                  for t in ("1z", "2z", "3z", "4z")]
        state = snapshot("0m 5m", melds=[groups, [], [], []],
                         discards=[[], [dict(tile="1z", called_by=0)], [], []])
        copies = [f"{i}{s}" for s in "mps" for i in range(1, 10) for _ in range(4)]
        copies += [f"{i}z" for i in range(1, 8) for _ in range(1 if i <= 4 else 4)]
        for suit in "mps":
            copies[copies.index("5" + suit)] = "0" + suit
        copies.remove("0m")
        copies.remove("5m")

        def base(t):
            return t.replace("0", "5")

        for p in run_full(state, [cut("5m"), cut("0m", False)]):
            self.assertEqual(p.current.unseen, 2)
            kept = "5m" if p.current.discard == "0m" else "0m"
            self.assertCountEqual([b.draw for b in p.branches], set(copies))
            for b in p.branches:
                left = copies.copy()
                left.remove(b.draw)
                if base(b.draw) == "5m":
                    self.assertEqual((b.after_draw, b.choices), (-1, ()))
                    continue
                self.assertEqual(b.after_draw, 0)
                self.assertCountEqual([c.discard for c in b.choices], [kept, b.draw])
                for c in b.choices:
                    single = kept if c.discard == b.draw else b.draw
                    # Holding all four copies including a fixed triplet leaves
                    # no possible pair. Drawing another fourth copy cannot help.
                    fixed = {"1z", "2z", "3z", "4z"}
                    blocked = single in fixed
                    if blocked:
                        wins = [t for t in left if t not in fixed]
                    else:
                        wins = [t for t in left if base(t) == base(single)]
                    self.assertEqual((c.shanten, c.unseen), (int(blocked), len(wins)))
                    self.assertCountEqual([t for item in c.improvements
                                           for t, n in item.codes for _ in range(n)], wins)
                self.assertEqual(b.choices[0].shanten, 0)
                self.assertEqual(b.choices[0].unseen,
                                 max(c.unseen for c in b.choices if c.shanten == 0))

    def test_exhaustion_and_lock(self):
        state = snapshot(discards=[["2m"] * 4, ["5m"] * 3, [], []])
        p, = run_full(state, [cut(kind="riichi")])
        self.assertEqual(p.current.unseen, 1)
        self.assertEqual(p.current.improvements[0].codes, (("0m", 1),))
        for b in p.branches:
            self.assertNotIn(b.draw, ("2m", "5m"))
            if b.after_draw >= 0:
                self.assertEqual([c.discard for c in b.choices], [b.draw])
        empty, = run_full(snapshot(discards=[["2m"] * 4, ["5m"] * 3, ["0m"], []]),
                          [cut()])
        self.assertEqual((empty.current.shanten, empty.current.waits), (0, ()))

    def test_red_choices_unknown_and_known(self):
        state = snapshot(HAND.replace("3m 4m", "0m 5m"))
        p, = run_full(state, [cut()])
        self.assertTrue(any({"0m", "5m"} <= {c.discard for c in b.choices}
                            for b in p.branches))
        with self.assertRaisesRegex(ValueError, "red_quota_conflict"):
            search(state, [cut()], reds=(0, 0, 0), max_probes=1)
        p, = search(snapshot(), [cut()], max_probes=30000).projections
        self.assertEqual(p.current.unseen, 8)
        self.assertEqual(p.current.improvements[-1].codes, (("5m", None), ("0m", None)))
        self.assertTrue({"0m", "5m"} <= {b.draw for b in p.branches})

    def test_limits(self):
        state = snapshot()
        with patch("src.mahjong.lookahead.calculate", side_effect=AssertionError):
            r = search(state, ACTIONS)
            self.assertEqual((r.status, r.probes, r.complete), ("budget", 0, False))
        for key, value in (("max_probes", -1), ("max_probes", True),
                           ("deadline", float("nan"))):
            with self.assertRaises(ValueError):
                search(state, ACTIONS, **{key: value})
        for controls, expected in [
            (dict(deadline=50, clock=iter(range(100)).__next__), "timeout"),
            (dict(cancelled=iter([False] * 50 + [True]).__next__), "cancelled"),
        ]:
            r = search(state, ACTIONS, max_probes=1000, **controls)
            self.assertEqual((r.status, r.complete, r.projections), (expected, False, ()))
            self.assertGreater(r.probes, 35)
        one = search(state, ACTIONS[:1], max_probes=30000)
        self.assertTrue(one.complete)
        r = search(state, ACTIONS, max_probes=one.probes)
        self.assertEqual(r, replace(one, status="budget"))
        self.assertFalse(r.complete)
        self.assertEqual(r, search(state, ACTIONS, max_probes=one.probes))

    def test_short_wall_and_validation(self):
        for left, horizon in ((0, 0), (3, 0), (4, 1), (7, 1), (8, 2)):
            r = search(snapshot(remaining=left), [cut()], max_probes=30000)
            self.assertEqual(r.horizon, horizon)
            branches = r.projections[0].branches
            self.assertEqual(bool(branches), horizon > 0)
            self.assertEqual(any(b.choices for b in branches), horizon == 2)
        for state, actions in [(snapshot(), [cut(), cut()]), (snapshot(), [cut("1m")]),
                               (State({**snapshot().to_dict(), "hand": [None] + HAND.split()[1:]}),
                                [cut()])]:
            with self.assertRaises(ValueError):
                search(state, actions, max_probes=30000)
