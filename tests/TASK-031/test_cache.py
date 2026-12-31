import unittest
from threading import Event as Gate
from unittest.mock import patch

from src.domain import Event, State, Tile
from src.mahjong import cache
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.defense import defense_facts
from src.mahjong.shanten import calculate
from src.mahjong.ukeire import for_discards


RULES = ActionRules("synthetic", "strict", "waits")
EMPTY = Window("draw", frozenset())
HAND = "1m 2m 3m 4m 5m 6m 3p 4p 5p 6s 7s 5z 5z".split()


def state(**changes):
    data = dict(match_format="hanchan", round_wind="E", round_number=1,
                honba=0, sticks=0, self=0, dealer=1, scores=[25000]*4,
                hand=HAND, draw=None, discards=[[], [], [], []], melds=[[], [], [], []],
                dora_indicators=["2p"], remaining=40, history_complete=True,
                riichi=[False]*4, rule_profile="synthetic")
    return State(dict(data, **changes))


def draw(before, code):
    data = before.to_dict()
    return State(dict(data, hand=data["hand"]+[code], draw=code, remaining=before.remaining-1))


def win(*args):
    return True


class TestCache(unittest.TestCase):
    def setUp(self):
        self.cache = cache.DrawCache()
        self.addCleanup(self.cache.close)

    def compare(self, version, actual, window, events=(), passed=PassedWin.CLEAR):
        expected = enumerate_actions(actual, window, RULES, passed=passed, eligible=win)
        hit = self.cache.lookup(version, actual, window, eligible=win)
        self.assertIsNotNone(hit)
        self.assertEqual(hit.version, version)
        self.assertEqual(hit.state, actual)
        self.assertEqual(hit.result, expected)
        self.assertEqual(hit.shanten, calculate(actual.hand, actual.melds[actual.self]))
        self.assertEqual(hit.ukeire, for_discards(actual, expected.actions))
        self.assertEqual(hit.defense, defense_facts(actual, expected.actions, events))
        return hit

    def test_every_draw(self):
        before = state()
        codes = [str(i)+s for s in "mps" for i in range(10)] + [str(i)+"z" for i in range(1,8)]
        self.assertCountEqual(cache.draws(before), codes)
        self.assertEqual(len(set(Tile(t).base for t in codes)), 34)
        self.assertTrue(self.cache.start(1, before, RULES, passed=PassedWin.TEMPORARY).result(30))
        for code in codes:
            with self.subTest(tile=code):
                actual = draw(before, code)
                probe = enumerate_actions(actual, Window("draw", frozenset({"riichi","tsumo","ankan"})),
                                          RULES, eligible=win)
                buttons = frozenset(a.kind for a in probe.actions if a.kind != "discard")
                hit = self.compare(1, actual, Window("draw", buttons))
                self.assertTrue(hit.result.complete)
                if code == "0m":
                    self.assertIn(("0m", True), [(a.tile, a.tsumogiri) for a in hit.result.actions])
                    self.assertIn(("5m", False), [(a.tile, a.tsumogiri) for a in hit.result.actions])
                    with self.assertRaises(TypeError):
                        hit.ukeire["a0"] = None

    def test_limits(self):
        before = state(discards=[["0m","5m","5m"], ["5p","5p"], [], []])
        codes = cache.draws(before, (1,1,0))
        self.assertTrue({"0m","5m","5p","0s"}.isdisjoint(codes))
        self.assertIn("0p", codes)
        self.assertIn("5s", codes)
        self.assertNotIn("0m", cache.draws(before))
        self.assertEqual(cache.draws(state(remaining=0)), ())
        for bad in [(0,1,1), (1,1), (True,1,1), (5,1,1)]:
            with self.assertRaises(ValueError):
                cache.draws(before, bad)
        for bad in (state(hand=[None]+HAND[1:]), draw(before,"1z")):
            with self.assertRaises(ValueError):
                cache.draws(bad)

    def test_calls_and_added_kan(self):
        before = state(hand="5m 0m 5m 3m 4m 6m 7m 1p 2p 3p 4s 5s 6s".split(),
                       discards=[[],[],[],["5m"]])
        window = Window("discard", frozenset({"chi","pon","daiminkan","ron","pass"}), 3, "5m")
        self.cache.start(2, before, RULES, reaction=window, passed=PassedWin.CLEAR, eligible=win).result(30)
        hit = self.compare(2, before, window)
        self.assertTrue(hit.result.complete)
        self.assertIsNone(self.cache.lookup(2, before, window))
        self.assertEqual({a.kind for a in hit.result.actions}, window.buttons)
        self.assertIsNone(self.cache.lookup(2, before, EMPTY))
        opened = state(hand=HAND[3:], melds=[[dict(kind="pon", target=3, tile="1z",
                       consumed=["1z","1z"])],[],[],[]],
                       discards=[[],[],[],[dict(tile="1z", called_by=0)]])
        self.cache.start(3, opened, RULES).result(30)
        hit = self.compare(3, draw(opened,"1z"), Window("draw", frozenset({"kakan"})))
        self.assertTrue(hit.result.complete)
        self.assertIsNone(self.cache.lookup(2, before, window))

    def test_event_safety_and_lock(self):
        before = state(riichi=[True,True,False,False], discards=[[],["1z"],[],["3z"]])
        def event(seq, actor, kind, **payload):
            return Event(dict(match_id="m", hand_id="h", seq=seq, actor=actor,
                              kind=kind, payload=payload))
        events = (event(1,1,"riichi",tile="1z",tsumogiri=False),
                  event(2,3,"discard",tile="3z",tsumogiri=True))
        self.cache.start(4, before, RULES, events=events, passed=PassedWin.RIICHI).result(30)
        hit = self.compare(4, draw(before,"3z"), EMPTY,
                           events+(event(3,0,"draw",tile="3z"),), PassedWin.RIICHI)
        self.assertEqual(len(hit.result.actions), 1)
        self.assertIn("已通过",hit.defense["defense.1.a0"].text)

    def test_replace_cancel_and_close(self):
        entered, release = Gate(), Gate()
        original = cache.for_discards
        def block(*args):
            entered.set()
            self.assertTrue(release.wait(10))
            return original(*args)
        before = state(riichi=[True,False,False,False])
        with patch.object(cache, "for_discards", block):
            old = self.cache.start(1, before, RULES)
            try:
                self.assertTrue(entered.wait(10))
                queued = self.cache.start(2, before, RULES)
                callbacks = []
                queued.add_done_callback(lambda _: callbacks.append(self.cache.current(2)))
                self.cache.cancel(2)
                self.assertEqual(callbacks, [False])
                self.assertTrue(queued.cancelled())
                newer = self.cache.start(3, before, RULES)
                self.cache.cancel(1)
                with self.assertRaises(ValueError):
                    self.cache.start(2, before, RULES)
            finally:
                release.set()
            self.assertFalse(old.result(10))
            self.assertTrue(newer.result(30))
        actual = draw(before,"1m")
        self.assertIsNone(self.cache.lookup(1, actual, EMPTY))
        self.assertIsNone(self.cache.lookup(3, State(dict(actual.to_dict(), sticks=1)), EMPTY))
        self.compare(3, actual, EMPTY, passed=PassedWin.UNKNOWN)
        self.cache.cancel(3)
        self.assertIsNone(self.cache.lookup(3, actual, EMPTY))
        self.cache.close()
        with self.assertRaises(RuntimeError):
            self.cache.start(4, before, RULES)

    def test_cancel_during_confirmation(self):
        before = state()
        self.cache.start(1, before, RULES).result(30)
        def invalidate(*args):
            self.cache.cancel(1)
            return True
        hit = self.cache.lookup(1, draw(before,"8s"), Window("draw",frozenset({"tsumo","riichi"})),
                                eligible=invalidate)
        self.assertFalse(self.cache.current(1))
        self.assertIsNone(hit)
    def test_opponent_change_and_last_draw(self):
        hand = "1m 1m 1m 4m 5m 6m 3p 4p 5p 6s 7s 5z 5z".split()
        before = state(hand=hand, remaining=2)
        self.cache.start(0, before, RULES).result(30)
        first = self.compare(0, draw(before, "1m"), Window("draw", frozenset({"ankan"})))
        self.assertIn("ankan", {a.kind for a in first.result.require_complete()})
        updated = state(hand=hand[::-1], remaining=1, discards=[[],["8s"],[],[]])
        self.cache.start(1, updated, RULES).result(30)
        self.assertIsNone(self.cache.lookup(0, first.state, EMPTY))
        last = self.compare(1, draw(updated, "1m"), EMPTY)
        self.assertNotIn("ankan", {a.kind for a in last.result.require_complete()})
        def tsumogiri(hit):
            key = next(a.id for a in hit.result.actions if a.tsumogiri)
            return hit.ukeire[key]
        self.assertEqual(tsumogiri(first).shanten, tsumogiri(last).shanten)
        self.assertEqual(tsumogiri(first).total_unseen, tsumogiri(last).total_unseen+1)
        safe = self.compare(1, draw(updated, "8s"), Window("draw", frozenset({"tsumo"})))
        key = next(a.id for a in safe.result.actions if a.kind == "discard" and a.tsumogiri)
        self.assertIn("现物（", safe.defense[f"defense.1.{key}"].text)

    def test_partial_history_and_rejected_update(self):
        before = state(history_complete=False, riichi=[True,False,False,False])
        self.cache.start(1, before, RULES, reds=(0,0,0)).result(30)
        hit = self.compare(1, draw(before, "5m"), EMPTY, passed=PassedWin.UNKNOWN)
        self.assertIn("history", hit.result.reasons)
        self.assertIsNone(self.cache.lookup(1, draw(before, "0m"), EMPTY))
        with self.assertRaises(ValueError):
            self.cache.start(2, hit.state, RULES)
        self.assertFalse(self.cache.current(1))
        self.assertIsNone(self.cache.lookup(1, hit.state, EMPTY))
