"""Synthetic web regressions only. Each subtest identifies a replayable variant."""
import unittest
from dataclasses import replace
from functools import partial

from src.decision.facts import collect
from src.decision.unified import _check
from src.decision.verify import verify
from src.domain import Answer, Request
from src.mahjong.actions import PassedWin
from src.mahjong.scoring import Events, score
from src.web.scenarios import Stream, cases, discard, draw, opening

FORMATS = ("east_only", "hanchan")


def play(fmt, case, evidence):
    stream = Stream(fmt)
    for i, event in enumerate(case.events[:-1]):
        stream.event(event, i)
    stream.event(case.events[-1], 100, evidence=evidence)
    return stream


def request(stream, ref):
    snapshot = stream.turn["snapshot"]
    _check(snapshot)
    actions = stream.result.require_complete()
    facts = collect(snapshot.state, actions, snapshot.prefix.events, snapshot.scoring)
    req = Request(dict(schema_version=1, decision_id=snapshot.prefix.decision_id,
                       mode="deep", state=snapshot.state.to_dict(),
                       actions=[a.to_dict() for a in actions], facts=facts,
                       akagi=ref.to_dict()))
    req.validate_complete(actions)
    return req


class Special(unittest.TestCase):
    def test_verified(self):
        for fmt in FORMATS:
            for kind, case in cases(fmt):
                with self.subTest(fmt=fmt, kind=kind):
                    s = play(fmt, case, case.evidence)
                    ref = s.reply(case.events[-1], case.action, 101)
                    self.assertEqual(ref.decision_id, s.raw["prefix"].decision_id)
                    req = request(s, ref)
                    self.assertEqual(req.state.match_format, fmt)
                    move = next(a for a in req.actions if a.id == ref.action_id)
                    self.assertEqual(move.kind, kind)
                    if kind == "chi":
                        self.assertEqual(set(move.consumed), {"0m", "6m"})
                        self.assertEqual(sum(a.kind == "chi" for a in req.actions), 2)
                    else:
                        self.assertEqual(move.tile, "0m")
                    if kind == "ron":
                        self.assertEqual(score(req.state, move, case.scoring).yaku, (("抢杠", 1),))
                    key = ("score." if kind == "ron" else "special.") + move.id
                    mock = Answer(dict(decision_id=req.decision_id, action_id=move.id,
                                       fact_ids=[key], reason="模拟未核实理由"))
                    self.assertEqual(verify(req, mock).reason, req.facts[key].text)
                    self.assertIsNone(s.reply(case.events[-1], case.action, 102))

    def test_missing(self):
        for fmt in FORMATS:
            for kind, case in cases(fmt):
                variants = [
                    ("web", None),
                    ("buttons", replace(case, window=replace(case.window, buttons=None)).evidence),
                    ("buttons", replace(case, window=replace(
                        case.window, buttons=case.window.buttons - {kind})).evidence),
                ]
                if kind == "ron":
                    variants.extend([
                        ("passed_unknown", partial(case.evidence, passed=PassedWin.UNKNOWN)),
                        ("win_unknown", replace(case, scoring=Events()).evidence),
                    ])
                for i, (reason, evidence) in enumerate(variants):
                    with self.subTest(fmt=fmt, kind=kind, variant=i, reason=reason):
                        s = play(fmt, case, evidence)
                        self.assertIsNone(s.raw["snapshot"])
                        self.assertIsNone(s.raw["legal"])
                        if evidence:
                            self.assertIn(reason, s.result.reasons)
                            with self.assertRaises(ValueError):
                                s.result.require_complete()
                        self.assertIsNone(s.turn)
                        self.assertIsNone(s.reply(case.events[-1], case.action, 101))

    def test_invalid_reply(self):
        for fmt in FORMATS:
            for kind, case in cases(fmt):
                bad = dict(case.action, pai="5m")
                if kind == "chi":
                    bad = dict(case.action, consumed=["5mr", "7m"])
                for variant, action, now in (("wrong_tile", bad, 1), ("expired", case.action, 6)):
                    with self.subTest(fmt=fmt, kind=kind, variant=variant):
                        s = play(fmt, case, case.evidence)
                        self.assertIsNone(s.reply(case.events[-1], action, 101, now))

    def test_observed_pon_and_reach(self):
        for fmt in FORMATS:
            with self.subTest(fmt=fmt):
                s = Stream(fmt)
                for i, e in enumerate((*opening(fmt, "1m 2m 4m 5mr 8m 3p 4p 6p 9p 6s 7s P P", 3),
                                       draw(3), dict(type="reach", actor=3), discard(3, "P"),
                                       dict(type="reach_accepted", actor=3))):
                    s.event(e, i)
                pon = dict(type="pon", actor=0, target=3, pai="P", consumed=["P", "P"])
                s.event(pon, 10)
                snap = s.turn["snapshot"]
                self.assertEqual(snap.window.phase, "after_call")
                self.assertEqual(snap.state.discards[3][0]["called_by"], 0)
                self.assertEqual((snap.state.sticks, snap.state.scores[3]), (1, 24000))
                self.assertTrue(snap.state.riichi[3])
                ref = s.reply(pon, discard(0, "5mr", False), 11)
                self.assertEqual(ref.decision_id, snap.prefix.decision_id)
                self.assertEqual(next(a.tile for a in s.result.actions if a.id == ref.action_id), "0m")


DRAW = draw(0, "5m")
DROP = discard(0, "5m")


def first_lap(fmt, answered=True):
    s = Stream(fmt)
    for i, event in enumerate(opening(fmt, "1m 2m 4m 5mr 8m 3p 4p 6p 9p 6s 7s P P", 0)):
        s.event(event, i)
    s.event(DRAW, 100)
    ref = s.reply(DRAW, DROP, 101) if answered else None
    s.matcher.cancel()
    s.event(DROP, 102)
    for seat, tile in enumerate(("3s", "4s", "C"), 1):
        s.event(draw(seat), 102 + seat * 2)
        s.event(discard(seat, tile), 103 + seat * 2)
    return s, ref


class Repeat(unittest.TestCase):
    def test_same_shape(self):
        for fmt in FORMATS:
            with self.subTest(fmt=fmt):
                s, old = first_lap(fmt)
                self.assertIsNone(s.reply(DRAW, DROP, 101))
                self.assertIsNone(s.event(DRAW, 300))
                self.assertIsNone(s.reply(DRAW, DROP, 299))
                current = s.reply(DRAW, DROP, 300)
                self.assertEqual(old.action_id, current.action_id)
                self.assertNotEqual(old.decision_id, current.decision_id)
                req = request(s, current)
                key = "ukeire." + current.action_id
                answer = dict(action_id=current.action_id, fact_ids=[key], reason=req.facts[key].text)
                self.assertIsNone(verify(req, Answer(dict(answer, decision_id=old.decision_id))))
                self.assertIsNotNone(verify(req, Answer(dict(answer, decision_id=current.decision_id))))
                self.assertIsNone(s.reply(DRAW, DROP, 301))

    def test_early(self):
        for fmt in FORMATS:
            with self.subTest(fmt=fmt):
                s, old = first_lap(fmt)
                self.assertIsNone(s.reply(DRAW, DROP, 302))
                current = s.event(DRAW, 300, now=1.25)
                self.assertEqual(current.decision_id, s.raw["prefix"].decision_id)
                self.assertNotEqual(current.decision_id, old.decision_id)
                self.assertIsNone(s.reply(DRAW, DROP, 303, now=1.25))

    def test_unproven(self):
        for fmt in FORMATS:
            for answered, stamp in ((False, 300), (True, 101), (True, 100)):
                with self.subTest(fmt=fmt, answered=answered, stamp=stamp):
                    s, _ = first_lap(fmt, answered)
                    self.assertIsNone(s.event(DRAW, stamp))
                    self.assertIsNotNone(s.turn)
                    self.assertIsNone(s.reply(DRAW, DROP, 301))


    def test_unanswered_middle_draw(self):
        for fmt in FORMATS:
            with self.subTest(fmt=fmt):
                s, first = first_lap(fmt)
                self.assertIsNotNone(first)
                s.event(DRAW, 300)
                self.assertIsNotNone(s.turn)
                s.matcher.cancel()
                s.event(DROP, 301)
                for seat, tile in enumerate(("E", "S", "W"), 1):
                    s.event(draw(seat), 302 + seat * 2)
                    s.event(discard(seat, tile), 303 + seat * 2)
                self.assertIsNone(s.event(DRAW, 500))
                self.assertIsNotNone(s.turn)
                self.assertIsNone(s.reply(DRAW, DROP, 501))


class FollowThrough(unittest.TestCase):
    def test_rob(self):
        for fmt in FORMATS:
            with self.subTest(fmt=fmt):
                case = dict(cases(fmt))["ron"]
                s = play(fmt, case, None)
                s.event(case.action, 101)
                self.assertEqual(s.raw["prefix"].events[-1].kind, "ron")
                s.event(dict(type="end_kyoku"), 102)
                self.assertTrue(s.raw["prefix"].ended)
                self.assertIsNone(s.reply(case.events[-1], case.action, 103))

    def test_locked(self):
        for fmt in FORMATS:
            with self.subTest(fmt=fmt):
                s = play(fmt, dict(cases(fmt))["riichi"], None)
                s.event(dict(type="reach", actor=0), 101)
                s.event(discard(0, "5mr"), 102)
                last = s.raw["prefix"].events[-1]
                self.assertEqual((last.kind, last.payload["tile"]), ("riichi", "0m"))
                s.event(dict(type="reach_accepted", actor=0), 103)
                for seat in (1, 2, 3):
                    s.event(draw(seat), 104 + seat * 2)
                    s.event(discard(seat, "9s"), 105 + seat * 2)
                    self.assertIsNone(s.turn)
                s.event(draw(0, "C"), 112)
                self.assertIsNone(s.turn)
                with self.assertRaisesRegex(ValueError, "web_state_invalid"):
                    s.event(discard(0, "P", False), 113)
