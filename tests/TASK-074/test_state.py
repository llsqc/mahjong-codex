"""Synthetic public events only. No files, services or providers."""
import unittest

from src.decision.unified import Snapshot, _check
from src.mahjong.actions import Result, enumerate_actions
from src.mahjong.actions.eligibility import scoring_eligibility
from src.replay import Prefix
from src.web.state import Tracker


HAND = "1m 2m 4m 5mr 8m 3p 4p 6p 9p 6s 7s P P"


class Stream:
    def __init__(self, fmt="east_only", seat=0):
        self.tracker = Tracker("web1", fmt)
        self.seat = seat
        self.seq = 0
        self.send("start_game", id=seat, names=["PRIVATE"]*4)

    def send(self, kind, **fields):
        self.seq += 1
        return self.tracker.feed(row(self.seq, kind, **fields))

    def open(self, hand=HAND, **fields):
        hands = [["PRIVATE"]*13 for _ in range(4)]
        hands[self.seat] = hand.split()
        event = dict(bakaze="E", kyoku=1, honba=0, kyotaku=0, oya=0,
                     scores=[25000]*4, dora_marker="2p", tehais=hands)
        event.update(fields)
        return self.send("start_kyoku", **event)

    def draw(self, actor, tile="?"):
        return self.send("tsumo", actor=actor, pai=tile)

    def drop(self, actor, tile, drawn=True):
        return self.send("dahai", actor=actor, pai=tile, tsumogiri=drawn)


def row(outer, kind, **fields):
    data = dict(kind="mjai_event", ts_ms=5, event=dict(type=kind, **fields))
    return dict(kind=data["kind"], data=data, seq=outer, epoch=1, live=False, seen=10)


class Sync(unittest.TestCase):
    def quiet(self, result):
        self.assertEqual(set(result), {"prefix", "snapshot", "legal"})
        self.assertIsNone(result["snapshot"])
        self.assertIsNone(result["legal"])
        return result["prefix"]

    def decision(self, result):
        p, s, legal = (result[k] for k in ("prefix", "snapshot", "legal"))
        self.assertIsInstance(p, Prefix)
        self.assertIsInstance(s, Snapshot)
        self.assertIsInstance(legal, Result)
        self.assertEqual(p, s.prefix)
        _check(s)
        self.assertEqual(legal, enumerate_actions(s.state, s.window, s.rules,
                         passed=s.passed, eligible=scoring_eligibility(s.scoring)))
        self.assertEqual({a.kind for a in legal.require_complete()}, {"discard"})
        return s.state

    def test_both_formats(self):
        for fmt, wind in (("east_only", "E"), ("hanchan", "S")):
            t = Stream(fmt)
            start = self.quiet(t.open(bakaze=wind))
            self.assertNotIn("PRIVATE", start.opening.to_json())
            first = self.decision(t.draw(0, "5m"))
            self.assertEqual(first.match_format, fmt)
            self.assertEqual(first.round_wind, wind)
            self.assertEqual(first.remaining, 69)
            self.quiet(t.drop(0, "5mr", False))
            for actor, tile in enumerate(["3s", "4s", "C"], 1):
                t.seq += 1  # intervening bot response
                p = self.quiet(t.draw(actor, "PRIVATE"))
                self.assertIsNone(p.events[-1].payload["tile"])
                self.quiet(t.drop(actor, tile))
            result = t.draw(0, "5pr")
            state = self.decision(result)
            self.assertEqual(result["prefix"].source_seq, start.source_seq + 9)
            self.assertEqual(state.remaining, 65)
            self.assertEqual(state.draw, "0p")
            self.assertIn("5m", state.hand)
            self.assertNotIn("0m", state.hand)
            self.assertEqual(state.discards[0][0]["tile"], "0m")
            self.assertIn("0m", first.hand)
            self.assertFalse(first.discards[0])
            self.assertTrue(any(a.tile == "0p" and a.tsumogiri for a in result["legal"].actions))
            self.quiet(t.drop(0, "5pr"))
            self.quiet(t.send("hora", actor=1, target=0, pai="5pr"))
            self.quiet(t.send("hora", actor=2, target=0))
            self.assertTrue(self.quiet(t.send("end_kyoku")).ended)
            self.assertNotEqual(start.hand_id, self.quiet(t.open(honba=1)).hand_id)
            self.assertEqual(self.decision(t.draw(0, "C")).remaining, 69)
            self.quiet(t.send("ryukyoku"))
            self.quiet(t.send("end_kyoku"))
            self.assertIsNone(self.quiet(t.send("end_game")))

    def test_full_wall(self):
        wall = [f"{n}{s}" for s in "mps" for n in range(1, 10) for _ in range(4)]
        for suit in "mps":
            wall[wall.index("5" + suit)] += "r"
        wall.extend(list("ESWNPFC") * 4)
        for tile in HAND.split() + ["2p"]:
            wall.remove(tile)
        for fmt in ("east_only", "hanchan"):
            t = Stream(fmt, seat=1)
            t.open()
            for i, tile in enumerate(wall[:70]):
                actor = i % 4
                r = t.draw(actor, tile if actor == 1 else "?")
                if actor == 1:
                    self.assertEqual(self.decision(r).remaining, 69 - i)
                    self.assertEqual(r["snapshot"].scoring.last, i == 69)
                else:
                    self.quiet(r)
                self.quiet(t.drop(actor, tile))
            self.quiet(t.send("ryukyoku"))
            self.assertTrue(self.quiet(t.send("end_kyoku")).ended)

    def test_chi_and_accepted_reach(self):
        t = Stream(seat=1)
        t.open()
        t.draw(0)
        self.quiet(t.send("reach", actor=0))
        self.quiet(t.drop(0, "3m"))
        self.quiet(t.send("reach_accepted", actor=0))
        r = t.send("chi", actor=1, target=0, pai="3m", consumed=["1m", "2m"])
        s = self.decision(r)
        self.assertEqual(r["snapshot"].window.phase, "after_call")
        self.assertTrue(s.riichi[0])
        self.assertEqual((s.sticks, s.scores[0]), (1, 24000))
        self.assertEqual(s.discards[0][0]["called_by"], 1)
        self.assertEqual(len(s.hand), 11)
        self.assertIsNone(s.draw)
        self.quiet(t.drop(1, "8m", False))

    def test_pon_upgrade(self):
        t = Stream(seat=1)
        t.open()
        t.draw(0)
        t.drop(0, "P")
        self.decision(t.send("pon", actor=1, target=0, pai="P", consumed=["P"]*2))
        t.drop(1, "4m", False)
        for a in (2, 3, 0):
            t.draw(a)
            t.drop(a, "S")
        self.quiet(t.draw(1, "P"))
        self.quiet(t.send("kakan", actor=1, pai="P", consumed=["P"]*3))
        self.quiet(t.send("dora", dora_marker="5sr"))
        s = self.decision(t.draw(1, "N"))
        self.assertEqual(s.dora_indicators, ("2p", "0s"))
        self.assertEqual(s.remaining, 64)
        self.assertEqual(len(s.melds[1]), 1)
        self.assertEqual(s.melds[1][0]["target"], 0)
        self.assertEqual(s.melds[1][0]["kind"], "kakan")

    def test_kans(self):
        for closed in (True, False):
            t = Stream(seat=0 if closed else 1)
            t.open(HAND.replace("8m", "P"))
            if closed:
                self.quiet(t.draw(0, "P"))
                t.send("ankan", actor=0, consumed=["P"]*4)
            else:
                t.draw(0)
                t.drop(0, "P")
                t.send("daiminkan", actor=1, target=0, pai="P", consumed=["P"]*3)
            t.send("dora", dora_marker="E")
            r = t.draw(t.seat, "N")
            self.assertEqual(len(self.decision(r).hand), 11)
            self.assertTrue(r["snapshot"].scoring.kan_win)

    def test_special_windows_and_lock(self):
        t = Stream()
        t.open("1m 2m 3m 1p 2p 3p 4s 5s 6s 7s 8s P P")
        self.quiet(t.draw(0, "C"))
        self.quiet(t.send("reach", actor=0))
        self.assertEqual(t.drop(0, "C")["prefix"].events[-1].kind, "riichi")
        t.send("reach_accepted", actor=0)
        for a in (1, 2, 3):
            t.draw(a)
            self.quiet(t.drop(a, "9s"))
        self.quiet(t.draw(0, "F"))
        with self.assertRaises(ValueError):
            t.drop(0, "P", False)

    def test_no_special_buttons_inferred(self):
        t = Stream()
        t.open("1m 9m 1p 9p 1s 9s E S W 3m 4p 7s 8p")
        self.quiet(t.draw(0, "6m"))
        t = Stream()
        t.open("1m 2m 3m 1p 2p 3p 4s 5s 6s 7s 8s P P", scores=[500, 49500, 25000, 25000])
        self.quiet(t.draw(0, "C"))
        t = Stream()
        t.open("1m 2m 3m 1p 2p 3p 4s 5s 6s 7s 8s P P")
        self.quiet(t.draw(0, "9s"))
        self.quiet(t.send("hora", actor=0, target=0, pai="9s"))

    def test_late_dora_no_retroactive_decision(self):
        t = Stream()
        t.open(HAND.replace("8m", "P"))
        t.draw(0, "P")
        t.send("ankan", actor=0, consumed=["P"]*4)
        self.quiet(t.draw(0, "C"))
        self.quiet(t.send("dora", dora_marker="S"))
        t.drop(0, "C")
        for a in (1, 2, 3):
            t.draw(a)
            t.drop(a, "E")
        s = self.decision(t.draw(0, "N"))
        self.assertEqual(s.dora_indicators, ("2p", "2z"))

    def test_gaps_and_impossible_calls(self):
        for case in ("reach", "wrong_tile", "no_pon", "inner_seq", "no_result"):
            t = Stream(seat=1)
            t.open()
            t.draw(0)
            with self.subTest(case=case), self.assertRaises(ValueError):
                if case == "reach":
                    t.send("reach", actor=0)
                    t.drop(0, "P")
                    t.draw(1, "C")
                elif case == "wrong_tile":
                    t.drop(0, "F")
                    t.send("pon", actor=1, target=0, pai="P", consumed=["P"]*2)
                elif case == "no_pon":
                    t.send("kakan", actor=0, pai="F", consumed=["F"]*3)
                elif case == "inner_seq":
                    t.send("dahai", actor=0, pai="F", tsumogiri=True, seq=5)
                else:
                    t.send("end_kyoku")

    def test_envelope(self):
        with self.assertRaises(ValueError):
            Tracker("x", "unknown")
        for changes in (dict(seq=2), dict(epoch=2), dict(kind="bot_reaction")):
            t = Stream()
            t.open()
            with self.assertRaises(ValueError):
                t.tracker.feed(dict(row(3, "tsumo", actor=0, pai="N"), **changes))

    def test_fail_closed(self):
        for fail in (lambda t: t.open(scores=None), lambda t: t.open(dora_marker="?"),
                     lambda t: t.open(kyotaku=None), lambda t: t.open(tehais=[[]]*3),
                     lambda t: t.open(HAND.replace("5mr", "?")),
                     lambda t: (t.open(), t.draw(0)),
                     lambda t: (t.open(), t.draw(1)),
                     lambda t: (t.open(), t.drop(0, "1m")),
                     lambda t: (t.open(), t.draw(0, "C"), t.draw(1)),
                     lambda t: (t.open(), t.draw(0, "C"), t.drop(0, "5m", False)),
                     lambda t: (t.open(), t.send("dora", dora_marker="P")),
                     lambda t: (t.open(), t.send("reach_accepted", actor=0)),
                     lambda t: (t.open(), t.draw(0, "C"), t.send("dahai", actor=0, pai="C")),
                     lambda t: (t.open(), t.send("tsumo", actor=0, pai="PRIVATE"))):
            t = Stream()
            with self.subTest(case=fail), self.assertRaisesRegex(ValueError, "^web_state_invalid$"):
                fail(t)
            with self.assertRaisesRegex(ValueError, "desynchronized"):
                t.open()
