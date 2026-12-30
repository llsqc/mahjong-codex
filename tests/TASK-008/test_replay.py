import unittest
from copy import deepcopy
from dataclasses import FrozenInstanceError

from src.domain import Event, State, event_prefix
from src.replay import Replay, Marker


def opening():
    return dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0,
                kyotaku=0, scores=[25000] * 4, dora_marker="C",
                tehais=[["1m", "2m", "3m", "4m", "5mr", "7m", "3p", "4p",
                         "5p", "6s", "7s", "P", wind] for wind in "ESWN"])


def turn(seat):
    return [dict(type="tsumo", actor=seat, pai="5pr", answer="private"),
            dict(type="dahai", actor=seat, pai="5pr", tsumogiri=True)]


class Projection(unittest.TestCase):
    def setUp(self):
        self.replay = Replay("sample", 0)

    def test_all_seats_private_data(self):
        rows = [dict(type="start_game", names=["private"] * 4), opening()]
        for actor in range(4):
            rows.extend(turn(actor))
        for seat in range(4):
            replay = Replay("sample", seat)
            original = list(replay.play(rows))
            changed = deepcopy(rows)
            for actor in range(4):
                if actor != seat:
                    changed[1]["tehais"][actor] = object()
                    changed[2 + 2 * actor]["pai"] = object()
            self.assertEqual(original, list(replay.play(changed)))
            last = original[-1]
            self.assertIsInstance(last.opening, State)
            self.assertEqual(last.opening.hand[-1], f"{seat + 1}z")
            self.assertEqual(last.opening.hand[4], "0m")
            self.assertEqual(last.opening.dora_indicators, ("7z",))
            self.assertNotIn("private", repr(original))
            self.assertEqual(event_prefix(last.events, seat), last.events)
            for actor in range(4):
                draw, discard = last.events[actor * 2:actor * 2 + 2]
                self.assertEqual(draw.payload["tile"], "0p" if actor == seat else None)
                self.assertEqual(discard.payload["tile"], "0p")

    def test_no_lookahead(self):
        rows = [opening(), *turn(0), *turn(1), dict(type="ryukyoku"), dict(type="end_kyoku")]
        baseline = list(self.replay.play(rows))
        for n in range(len(rows) + 1):
            def guarded():
                yield from rows[:n]
                self.fail("read past cutoff")
            self.assertEqual(list(self.replay.play(guarded(), limit=n)), baseline[:n])
            self.assertEqual(list(self.replay.play(rows[:n] + [None], limit=n)), baseline[:n])
        self.assertEqual(list(self.replay.play(rows)), baseline)

    def test_reach_is_not_a_predicted_discard(self):
        draw, discard = turn(0)
        rows = [opening(), draw, dict(type="reach", actor=0)]
        pending = list(self.replay.play(rows))[-1]
        self.assertEqual(pending.pending_reach, 0)
        self.assertEqual(pending.markers, (Marker(1, "reach", 0),))
        self.assertEqual(len(pending.events), 1)
        with self.assertRaisesRegex(ValueError, "reach_discard"):
            self.replay.append(dict(discard, actor=1))
        bound = self.replay.append(discard)
        self.assertEqual(bound.events[-1].kind, "riichi")
        self.assertIsNone(bound.pending_reach)
        accepted = self.replay.append(dict(type="reach_accepted", actor=0))
        self.assertEqual(accepted.markers[-1], Marker(2, "reach_accepted", 0))
        self.assertEqual(accepted.events, bound.events)
        self.assertNotEqual(bound.decision_id, accepted.decision_id)

    def test_melds_and_dora(self):
        for kind, consumed in [("chi", ["4p", "6p"]), ("pon", ["5p"] * 2),
                               ("daiminkan", ["5p"] * 3)]:
            call = dict(type=kind, actor=1, pai="5pr", consumed=consumed, target=0)
            result = list(self.replay.play([opening(), *turn(0), call]))[-1]
            self.assertEqual(result.events[-1].kind, kind)
            self.assertEqual(result.events[-1].payload["tile"], "0p")
        rows = [opening(), dict(type="ankan", actor=2, consumed=["F"] * 4),
                dict(type="dora", dora_marker="5sr"),
                dict(type="kakan", actor=1, pai="5p", consumed=["5pr", "5p", "5p"])]
        last = list(self.replay.play(rows))[-1]
        self.assertEqual(last.markers, (Marker(1, "dora", tile="0s"),))
        self.assertEqual(last.events[0].payload["consumed"], ("6z",) * 4)
        self.assertEqual(last.events[1].payload["consumed"], ("0p", "5p", "5p"))

    def test_boundaries_and_reset(self):
        rows = [opening(), *turn(0), dict(type="hora", actor=1, target=0, ura="private"),
                dict(type="end_kyoku"), opening(), turn(0)[0],
                dict(type="hora", actor=0, target=0), dict(type="end_kyoku"),
                dict(type="end_game")]
        first = list(self.replay.play(rows))
        self.assertEqual(first[4].events[-1].kind, "ron")
        self.assertTrue(first[4].ended)
        self.assertNotEqual(first[4].hand_id, first[5].hand_id)
        self.assertEqual(first[5].events, ())
        self.assertEqual(first[5].markers, ())
        self.assertEqual(first[7].events[-1].kind, "tsumo")
        self.assertEqual(first[7].events[0].seq, 0)
        self.assertEqual(len(set(p.decision_id for p in first)), len(first))
        self.assertNotIn("private", repr(first))
        with self.assertRaises(ValueError):
            self.replay.append(opening())
        self.assertEqual(first, list(self.replay.play(rows)))

    def test_snapshot_and_unknowns(self):
        row = dict(opening(), bakaze=None, oya=None)
        row["tehais"][0][0] = "?"
        start, drawn = self.replay.play([row, dict(type="tsumo", actor=0, pai="?")])
        row["scores"][0] = 0
        self.assertEqual(start.opening.scores[0], 25000)
        self.assertIsNone(start.opening.hand[0])
        self.assertIsNone(drawn.events[0].payload["tile"])
        self.assertEqual(start.opening.match_format, "unknown")
        self.assertEqual(start.events, ())
        with self.assertRaises(FrozenInstanceError):
            drawn.ended = True
        self.assertEqual(Event.from_json(drawn.events[0].to_json()), drawn.events[0])

    def test_invalid_input_is_atomic(self):
        for seat in (True, -1, 4):
            with self.assertRaises(ValueError):
                Replay("test", seat)
        with self.assertRaises(ValueError):
            self.replay.append(turn(0)[0])
        self.replay.append(dict(opening(), seq=7))
        for bad in [opening(), dict(type="future", actor=1), dict(type="tsumo", actor=True),
                    dict(type="tsumo", actor=0, pai="bogus"), dict(type="dahai", actor=2),
                    dict(turn(0)[0], seq=7), dict(turn(0)[0], seq=9)]:
            with self.assertRaises(ValueError):
                self.replay.append(bad)
        self.assertEqual(self.replay.append(dict(turn(0)[0], seq=8)).source_seq, 8)

    def test_decision_id_contract(self):
        self.assertEqual(self.replay.append(opening()).decision_id, "sample/1/0")
        with self.assertRaises(ValueError):
            Replay("invalid/match", 0)
