import unittest
from dataclasses import replace

from src.domain import State, Request
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions

RULES = ActionRules("test", "strict", "waits")
READY = "1m 2m 3m 1p 2p 3p 1s 2s 3s 7z 7z 4m 5m"
CALL = "3m 4m 5m 0m 5m 6m 7m 1s 1s 2s 2s 4z 5z"
CLEAR = PassedWin.CLEAR


def board(hand=READY, draw=None, **fields):
    return State(dict(dict(match_format="east_only", round_wind="E", round_number=1,
                           honba=0, sticks=0, self=0, dealer=0, scores=[25000]*4,
                           hand=hand.split(), draw=draw, discards=[[], [], [], []],
                           melds=[[], [], [], []], dora_indicators=[], remaining=20,
                           rule_profile="test", riichi=[False]*4, history_complete=True),
                      **fields))


def react(hand, tile, buttons, *, target=3, own=(), eligible=None, passed=CLEAR, **kw):
    rivers = [list(own), [], [], []]
    rivers[target].append(tile)
    return enumerate_actions(board(hand, discards=rivers, **kw),
                             Window("discard", frozenset(buttons.split()), target, tile),
                             RULES, passed=passed, eligible=eligible)


def draw(state, buttons="", **kw):
    return enumerate_actions(state, Window("draw", frozenset(buttons.split())), RULES, **kw)


def yes(state, window, action):
    return True


class Actions(unittest.TestCase):
    def test_calls(self):
        result = react(CALL, "5m", "chi pon daiminkan pass")
        actions = result.require_complete()
        self.assertEqual([(a.kind, a.consumed) for a in actions[:-1]], [
            ("pon", ("0m", "5m")), ("chi", ("3m", "4m")),
            ("chi", ("4m", "6m")), ("pon", ("5m", "5m")),
            ("chi", ("6m", "7m")), ("daiminkan", ("0m", "5m", "5m"))])
        self.assertEqual(actions[-1].kind, "pass")
        self.assertTrue(all(a.target == 3 and a.tile == "5m" for a in actions[:-1]))
        self.assertEqual(result, react(" ".join(reversed(CALL.split())), "5m",
                                       "chi pon daiminkan pass"))
        self.assertTrue(react(CALL, "5m", "pon daiminkan pass", target=1).complete)

    def test_red_chi(self):
        actions = react(CALL, "4m", "chi pass").require_complete()
        self.assertEqual({a.consumed for a in actions[:-1]},
                         {("0m", "3m"), ("3m", "5m"), ("0m", "6m"), ("5m", "6m")})

    def test_buttons(self):
        r = react(CALL, "5m", "pon pass")
        self.assertEqual(r.reasons, ("buttons",))
        self.assertEqual([a.kind for a in r.actions], ["pon", "pon", "pass"])
        with self.assertRaises(ValueError):
            r.require_complete()
        self.assertFalse(react(CALL, "5m", "chi pass", remaining=0).actions)
        self.assertFalse(react(CALL, "5m", "chi pass", riichi=[True]*4).actions)

    def test_riichi_and_request(self):
        state = board(READY+" 5m", "5m", scores=[1000]*4, remaining=4)
        actions = draw(state, "riichi").require_complete()
        for kind in ("discard", "riichi"):
            self.assertEqual([a.tsumogiri for a in actions if a.kind == kind and a.tile == "5m"],
                             [True, False])
        request = Request(dict(schema_version=1, decision_id="m/h/1", mode="deep",
                               state=state.to_dict(), actions=[a.to_dict() for a in actions],
                               facts={}, akagi=dict(decision_id="m/h/1", action_id="a0",
                                                   ranked=["a0"])))
        request.validate_complete(actions)
        with self.assertRaises(ValueError):
            request.validate_complete(actions[:-1])

    def test_limits(self):
        for kw in (dict(scores=[999]*4), dict(remaining=3)):
            actions = draw(board(READY+" 0m", "0m", **kw)).require_complete()
            self.assertEqual({(a.tile, a.tsumogiri) for a in actions if a.tile in ("0m", "5m")},
                             {("0m", True), ("5m", False)})
        locked = draw(board(READY+" 0m", "0m", riichi=[True]*4)).require_complete()
        self.assertEqual([a.signature() for a in locked], [("discard", None, "0m", True, ())])

    def test_after_call(self):
        group = dict(kind="chi", target=3, tile="2m", consumed=["3m", "4m"])
        s = board("2m 0m 5m 1m 2p 3p 4p 5p 6p 7p 8p", melds=[[group], [], [], []],
                  discards=[[], [], [], [dict(tile="2m", called_by=0)]])
        window = Window("after_call", frozenset())
        for rule, banned in [("strict", {"2m","5m","0m"}), ("same", {"2m"}), ("off", set())]:
            actions = enumerate_actions(s, window, replace(RULES, kuikae=rule)).require_complete()
            self.assertEqual({a.tile for a in actions}, set(s.hand)-banned)

    def test_kakan(self):
        group = dict(kind="pon", target=2, tile="5m", consumed=["5m","5m"])
        s = board("0m 1p 2p 3p 4p 5p 6p 7p 8p 9p 1z", "0m", melds=[[group], [], [], []],
                  discards=[[], [], [dict(tile="5m", called_by=0)], []])
        actions = draw(s, "kakan").require_complete()
        self.assertEqual(actions[-1].signature(), ("kakan", None, "0m", None, ("5m",)*3))

    def test_ankan(self):
        hand = "5p 5p 5p 1m 2m 3m 1s 2s 3s 7z 7z 4m 5m 0p"
        for flag in (False, True):
            s = board(hand, "0p", riichi=[flag]*4)
            actions = draw(s, "ankan riichi" if not flag else "ankan").require_complete()
            self.assertEqual(actions[-1].consumed, ("0p","5p","5p","5p"))
        self.assertEqual(len(draw(board(hand,"0p",riichi=[True]*4,remaining=0)).require_complete()),1)
        changed = board("1m 1m 1m 2m 3m 4p 5p 6p 1s 2s 3s 7z 7z 1m","1m",riichi=[True]*4)
        actions = draw(changed, "tsumo", eligible=yes).require_complete()
        self.assertEqual([a.kind for a in actions], ["discard", "tsumo"])

    def test_ron(self):
        result = react(READY, "6m", "ron pass", target=1, eligible=yes)
        self.assertEqual(result.waits, {"3m","6m"})
        self.assertEqual(result.require_complete()[0].signature(), ("ron",1,"6m",None,()))
        self.assertFalse(react(READY, "6m", "ron pass", target=1,
                               eligible=lambda *_: False).actions)
        self.assertIn("win_unknown", react(READY, "6m", "ron pass", target=1).reasons)

    def test_furiten(self):
        result = react(READY, "6m", "chi pass", own=["3m"], eligible=yes)
        self.assertTrue(result.river_furiten)
        self.assertEqual([a.kind for a in result.require_complete()], ["chi","pass"])
        red_wait = READY.replace("4m 5m","3m 4m")
        result = react(red_wait, "2m", "", target=1, own=["0m"], eligible=yes)
        self.assertTrue(result.river_furiten)
        self.assertFalse(result.actions)

    def test_passed(self):
        temp = CLEAR.decline(missed=True, riichi=False)
        self.assertEqual(temp, PassedWin.TEMPORARY)
        self.assertEqual(temp.decline(missed=False, riichi=False), temp)
        self.assertFalse(react(READY,"6m","",target=1,passed=temp,eligible=yes).actions)
        self.assertEqual(temp.own_draw(riichi=False), CLEAR)
        locked = CLEAR.decline(missed=True, riichi=True)
        self.assertEqual(locked.own_draw(riichi=True), PassedWin.RIICHI)
        self.assertEqual(PassedWin.UNKNOWN.own_draw(riichi=True), PassedWin.UNKNOWN)
        s = board(READY+" 6m","6m",riichi=[True]*4)
        self.assertEqual(draw(s,"tsumo",passed=locked,eligible=yes).require_complete()[-1].kind,
                         "tsumo")
        self.assertIn("win_unknown", draw(s).reasons)

    def test_unknown(self):
        for kw in (dict(history_complete=False),dict(passed=PassedWin.UNKNOWN),
                   dict(remaining=None),dict(rule_profile="other"),dict(riichi=None)):
            self.assertFalse(react(READY,"6m","chi pass",eligible=yes,**kw).complete)
        s = board(READY+" 5m","5m")
        self.assertFalse(enumerate_actions(s,Window("draw",None),RULES).complete)
        self.assertFalse(enumerate_actions(s,Window("discard",frozenset(),1,"3p"),RULES).actions)

    def test_chankan(self):
        group = dict(kind="kakan", target=2, tile="6m", consumed=["6m"]*3)
        s = board(melds=[[],[group],[],[]],discards=[[],[],[dict(tile="6m",called_by=1)],[]])
        w = Window("kakan",frozenset(["ron","pass"]),1,"6m")
        r = enumerate_actions(s,w,RULES,passed=CLEAR,eligible=yes)
        self.assertEqual([a.kind for a in r.require_complete()], ["ron","pass"])

    def test_called_away_red_furiten(self):
        hand = READY.replace("4m 5m", "3m 4m")
        pon = dict(kind="pon", tile="0m", target=0, consumed=["5m","5m"])
        r = react(hand, "2m", "chi pass", own=[dict(tile="0m", called_by=1)],
                  melds=[[], [pon], [], []], eligible=yes)
        self.assertTrue(r.river_furiten)
        self.assertTrue(r.complete)

    def test_missing_eligibility_despite_absent_button(self):
        result = react(READY, "6m", "chi pass")
        self.assertEqual(result.reasons, ("win_unknown",))
        self.assertTrue(react(READY, "6m", "chi pass", eligible=lambda *_: False).complete)
        result = react(READY, "6m", "ron pass", target=1)
        self.assertEqual([a.kind for a in result.actions], ["pass"])
        self.assertFalse(result.complete)

    def test_ankan_kokushi(self):
        group = dict(kind="ankan", consumed=["9m"]*4)
        w = Window("ankan", frozenset(["ron", "pass"]), 1, "9m")
        s = board("1m 1m 1p 9p 1s 9s 1z 2z 3z 4z 5z 6z 7z", melds=[[], [group], [], []])
        self.assertTrue(enumerate_actions(s, w, RULES, passed=CLEAR, eligible=yes).complete)
        s = board(READY.replace("4m 5m","7m 8m"), melds=[[], [group], [], []])
        self.assertFalse(enumerate_actions(s, w, RULES, passed=CLEAR, eligible=yes).complete)

    def test_incomplete_hand_and_stale_discard(self):
        data = board().to_dict()
        data["hand"][0] = None
        data["discards"][1].append("6m")
        w = Window("discard", frozenset(["ron","pass"]), 1, "6m")
        self.assertFalse(enumerate_actions(State(data), w, RULES, passed=CLEAR, eligible=yes).actions)
        data["hand"][0] = "1m"
        data["discards"][1].append("3p")
        self.assertFalse(enumerate_actions(State(data), w, RULES, passed=CLEAR, eligible=yes).actions)

    def test_four_kans(self):
        groups = [dict(kind="ankan", consumed=[tile]*4) for tile in ("1z","2z","3z","6z")]
        result = react(CALL, "5m", "pon chi pass", melds=[[],groups,[],[]])
        self.assertTrue(result.complete)
        self.assertNotIn("daiminkan", {a.kind for a in result.actions})
