import unittest

from src.domain import Action, State
from src.mahjong.ukeire import for_discards, from_state, unseen_counts, visible_counts


OPEN_WAIT = "4m 5m 6m 3p 4p 5p 6s 7s 5z 5z"


WAIT = "1m 2m 3m " + OPEN_WAIT


def snapshot(hand=WAIT, **changes):
    data = dict(match_format="hanchan", round_wind="E", round_number=1, honba=0,
                sticks=0, self=0, dealer=0, scores=[25000] * 4,
                hand=hand.split(), draw=None, discards=[[], [], [], []],
                melds=[[], [], [], []], dora_indicators=[])
    return State({**data, **changes})


def discard(tile, name=None, draw=False, kind="discard"):
    return Action(dict(id=name or tile, kind=kind, tile=tile, tsumogiri=draw))


class TestUkeire(unittest.TestCase):
    def test_all_distinct_discards_and_order(self):
        state = snapshot(WAIT + " 9m", draw="9m")
        actions = [discard(t, draw=t == "9m") for t in sorted(set(state.hand))]
        original = state.to_dict()
        results = for_discards(state, actions)
        self.assertEqual(set(results), set(state.hand))
        self.assertEqual(results["9m"], from_state(snapshot()))
        self.assertEqual(results["9m"].improvements, (("5s", 4), ("8s", 4)))
        self.assertEqual(results["6s"].shanten.minimum, 1)
        self.assertEqual(dict(results["6s"].improvements)["6s"], 3)
        self.assertEqual(state.to_dict(), original)
        shuffled = State({**original, "hand": original["hand"][::-1]})
        self.assertEqual(results, for_discards(shuffled, reversed(actions)))
        for result in results.values():
            self.assertLessEqual(result.total_unseen, 136 - 14)
            for tile, count in result.improvements:
                self.assertTrue(0 < count <= 4)
                self.assertEqual(count, unseen_counts(state)[tile])

    def test_red_actions_and_riichi(self):
        state = snapshot(WAIT + " 0m", draw="0m")
        actions = [discard("0m", draw=True), discard("5m"),
                   discard("5m", "r", kind="riichi")]
        results = for_discards(state, actions)
        self.assertEqual(set(results), {"0m", "5m", "r"})
        self.assertEqual(results["0m"], results["5m"])
        self.assertEqual(results["r"], results["5m"])
        self.assertEqual(unseen_counts(state)["5m"], 2)
        self.assertNotIn("0m", unseen_counts(state))

    def test_same_tile_draw_and_hand(self):
        state = snapshot(WAIT + " 5m", draw="5m")
        results = for_discards(state, [discard("5m"), discard("5m", "d", True)])
        self.assertEqual(results["d"], results["5m"])

    def test_only_supplied_discards(self):
        state = snapshot(WAIT + " 9m", draw="9m", riichi=[True, False, False, False])
        self.assertEqual(list(for_discards(state, [discard("9m", draw=True)])), ["9m"])
        self.assertEqual(for_discards(snapshot(), [Action(dict(id="p", kind="pass"))]), {})

    def test_unseen_is_not_live_wall(self):
        state = snapshot(remaining=0, dora_indicators=["0s", None],
                         discards=[["5s"], [], [{"tile": "8s", "called_by": None}], []])
        self.assertEqual(from_state(state).improvements, (("5s", 2), ("8s", 3)))
        self.assertEqual(from_state(state).total_unseen, 5)

    def test_exhausted_waits(self):
        state = snapshot(discards=[["0s", "8s"], ["5s", "8s"], ["5s", "8s"], ["5s", "8s"]])
        result = from_state(state)
        self.assertEqual(result.shanten.minimum, 0)
        self.assertEqual(result.improvements, ())
        self.assertEqual(result.total_unseen, 0)

    def test_called_chi_and_pon(self):
        chi = dict(kind="chi", target=3, tile="0s", consumed=["3s", "4s"])
        pon = dict(kind="pon", target=2, tile="8s", consumed=["8s"] * 2)
        state = snapshot(OPEN_WAIT, history_complete=True, melds=[[chi], [pon], [], []],
                         discards=[[], [], [dict(tile="8s", called_by=1)],
                                   [dict(tile="0s", called_by=0), "5s"]])
        self.assertEqual(from_state(state).improvements, (("5s", 2), ("8s", 1)))
        self.assertEqual(sum(visible_counts(state).values()), 17)

    def test_nonzero_seat_incomplete_history(self):
        pon = dict(kind="pon", target=0, tile="1z", consumed=["1z", "1z"])
        state = snapshot(OPEN_WAIT, self=2, melds=[[], [], [pon], []],
                         history_complete=False, dora_indicators=["1z"])
        self.assertEqual(unseen_counts(state)["1z"], 0)
        self.assertEqual(from_state(state).improvements, (("5s", 4), ("8s", 4)))

    def test_all_kans(self):
        closed = dict(kind="ankan", consumed=["1z"] * 4)
        added = dict(kind="kakan", target=3, tile="5s", consumed=["0s", "5s", "5s"])
        open_kan = dict(kind="daiminkan", target=0, tile="8s", consumed=["8s"] * 3)
        state = snapshot(OPEN_WAIT + " 9m", draw="9m", history_complete=True,
                         melds=[[closed], [added], [open_kan], []],
                         discards=[[dict(tile="8s", called_by=2)], [], [],
                                   [dict(tile="0s", called_by=1)]])
        self.assertEqual(sum(visible_counts(state).values()), 23)
        for tile in ("1z", "5s", "8s"):
            self.assertEqual(unseen_counts(state)[tile], 0)
        result = for_discards(state, [discard("9m", draw=True)])["9m"]
        self.assertIsNone(result.shanten.chiitoitsu)
        self.assertEqual(result.total_unseen, 0)

    def test_unknown_slots(self):
        data = snapshot(dora_indicators=[None]).to_dict()
        data["hand"][0] = None
        state = State(data)
        self.assertEqual(sum(visible_counts(state).values()), 12)
        self.assertEqual(len(unseen_counts(state)), 34)
        with self.assertRaisesRegex(ValueError, "unknown_hand"):
            from_state(state)
        data["hand"].append("9m")
        with self.assertRaisesRegex(ValueError, "unknown_hand"):
            for_discards(State(data), [discard("9m")])

    def test_special_forms(self):
        orphans = "1m 9m 1p 9p 1s 9s 1z 2z 3z 4z 5z 6z 7z"
        result = from_state(snapshot(orphans))
        self.assertEqual(dict(result.improvements), dict.fromkeys(orphans.split(), 3))
        pairs = "1m 1m 4m 4m 7p 7p 1s 1s 3z 3z 6z 6z 0p"
        self.assertEqual(from_state(snapshot(pairs)).improvements, (("5p", 3),))

    def test_invalid_actions_and_phase(self):
        state = snapshot(WAIT + " 9m", draw="9m")
        for actions in ([discard("9m")], [discard("0m")], [discard("5m")] * 2):
            with self.assertRaises(ValueError):
                for_discards(state, actions)
        with self.assertRaises(ValueError):
            for_discards(snapshot(), [discard("5m")])
        with self.assertRaises(ValueError):
            from_state(state)
