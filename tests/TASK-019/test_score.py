import random
import re
import unittest

from src.domain import Action, State
from src.mahjong.scoring import Events, has_yaku, score
from src.mahjong.shanten import calculate
from src.rules.match import Outcome, Rules, resolve


def tiles(text):
    return [r + suit for ranks, suit in re.findall(r"(\d+)([mpsz])", text) for r in ranks]


def case(text, win, *, tsumo=False, dealer=0, calls=(), indicators="7z", **extra):
    hand = tiles(text)
    if not tsumo:
        hand.remove(win)
    groups = []
    for kind, codes in calls:
        consumed = tiles(codes)
        group = dict(kind=kind, consumed=consumed)
        if kind != "ankan":
            group.update(target=0, tile=consumed.pop())
        groups.append(group)
    data = dict(match_format="hanchan", round_wind="E", round_number=1,
                self=1, dealer=dealer, scores=[25000]*4, riichi=[False]*4,
                honba=0, sticks=0, hand=hand, draw=win if tsumo else None,
                discards=[[], [], [], []], melds=[[], groups, [], []],
                dora_indicators=tiles(indicators))
    data.update(extra)
    return State(data), Action(dict(id="w", kind="tsumo" if tsumo else "ron",
                                    target=1 if tsumo else 3, tile=win))


PINFU = "123456m23455p678s"
READY = [False, True, False, False]


class Golden(unittest.TestCase):
    def test_payments(self):
        for dealer, tsumo, han, fu, delta in [
            (0, False, 1, 30, (0, 1000, 0, -1000)),
            (1, False, 1, 30, (0, 1500, 0, -1500)),
            (0, True, 2, 20, (-700, 1500, -400, -400)),
            (1, True, 2, 20, (-700, 2100, -700, -700)),
        ]:
            s = score(*case(PINFU, "1m", dealer=dealer, tsumo=tsumo))
            self.assertEqual((s.han, s.fu, s.deltas), (han, fu, delta))

    def test_match_pays_once(self):
        for tsumo, delta in [(True, (-900, 2100, -600, -600)), (False, (0, 1600, 0, -1600))]:
            state, action = case(PINFU, "1m", tsumo=tsumo, honba=2, sticks=3,
                                 scores=[24000, 24000, 25000, 24000])
            s = score(state, action)
            self.assertEqual((s.deltas, s.pot), (delta, 3000))
            data = state.to_dict()
            data["scores"] = [x+y for x, y in zip(state.scores, s.deltas)]
            rules = Rules(30000, 4, "negative", True, "tenpai", True, True, True,
                          True, True, "leader", (0, 1, 2, 3))
            result = resolve(State(data), Outcome("win", 1), rules)
            self.assertEqual((result.scores[1], result.sticks, sum(result.scores)),
                             (27000 + delta[1], 0, 100000))

    def test_no_yaku(self):
        for args in [case("123406m23455p678s", "2m", indicators="4m"),
                     case("406m23455p678s", "6s", calls=[("chi", "123m")], indicators="4m"),
                     case("123406m23455p679s", "9s")]:
            self.assertIs(has_yaku(*args), False)
            self.assertIsNone(score(*args))

    def test_red_and_ura(self):
        args = case("123406m23455p678s", "1m", riichi=READY, indicators="4m4m")
        self.assertTrue(has_yaku(*args))
        with self.assertRaisesRegex(ValueError, "ura_count"):
            score(*args)
        s = score(*args, ura_indicators=["4p", "9s"])
        self.assertEqual((s.red, s.dora, s.ura, s.han, s.basic), (1, 2, 2, 7, 3000))

    def test_open(self):
        s = score(*case("234m234p67855s", "8s", calls=[("chi", "234s")]))
        self.assertEqual((dict(s.yaku), s.fu, s.deltas[1]), ({"断幺九": 1, "三色同顺": 1}, 30, 2000))
        for kind in ("kakan", "daiminkan"):
            s = score(*case("123m789p11155z", "5z", calls=[(kind, "5550s")], dealer=1))
            self.assertEqual((s.han, s.fu, s.red), (5, 40, 1))

    def test_kan(self):
        args = case("345m789p55522z", "2z", calls=[("ankan", "1111s")], tsumo=True,
                    indicators="9s2p")
        s = score(*args, Events(kan_win=True))
        self.assertEqual((s.han, s.fu, s.dora), (7, 70, 4))

    def test_decompositions(self):
        # Seven pairs competes with two pairs of identical sequences.
        state, action = case("112233m445566p88s", "1m")
        best = score(state, action)
        self.assertEqual((best.han, best.fu, best.deltas[1]), (4, 30, 7700))
        rng = random.Random(19)
        data = state.to_dict()
        for _ in range(25):
            rng.shuffle(data["hand"])
            self.assertEqual(score(State(data), action), best)
        # Winning 3m can complete 12 or 45. Only the latter gives pinfu.
        s = score(*case("123345m45677p789s", "3m"))
        self.assertEqual(dict(s.yaku), {"平和": 1})
        s = score(*case("111222333m789p55s", "9p"))
        self.assertEqual(dict(s.yaku), {"三暗刻": 2})

    def test_pairs_and_waits(self):
        s = score(*case("113399m2277p44s66z", "6z"))
        self.assertEqual((s.han, s.fu, s.deltas[1]), (2, 25, 1600))
        for win in ("3m", "2m", "5p"):
            s = score(*case(PINFU, win), Events(last=True))
            self.assertEqual((s.han, s.fu), (1, 40))
        s = score(*case("123456m234p678s11z", "1m", dealer=1), Events(last=True))
        self.assertEqual((s.han, s.fu), (1, 40))

    def test_concealed(self):
        text = "111m333p444777s22z"
        s = score(*case(text, "1m"))
        self.assertEqual((s.han, s.fu, s.yakuman), (4, 50, 0))
        self.assertEqual(score(*case(text, "1m", tsumo=True)).yakuman, 1)
        self.assertEqual(score(*case(text, "2z")).yakuman, 2)

    def test_limits(self):
        for text, win, multiple in [
            ("19m19p19s12345677z", "7z", 2),
            ("19m19p19s12345677z", "9s", 1),
            ("11123456789995m", "5m", 2),
            ("11123456789995m", "1m", 1),
            ("11122233344455z", "1z", 3),
            ("11122555666777z", "7z", 2),
            ("234234666888s66z", "4s", 1),
            ("111999m111p99911s", "9s", 1),
        ]:
            with self.subTest(text=text, win=win):
                s = score(*case(text, win, indicators="5p"))
                self.assertEqual((s.yakuman, s.deltas[1]), (multiple, 32000 * multiple))

    def test_events(self):
        args = case(PINFU, "1m", riichi=READY)
        s = score(*args, Events(double_riichi=True, ippatsu=True), ura_indicators=["7z"])
        self.assertEqual(s.han, 4)
        self.assertEqual(score(*case(PINFU, "2m"), Events(kan_win=True)).han, 1)
        self.assertEqual(score(*case(PINFU, "2m", tsumo=True), Events(first_draw=True)).yakuman, 1)

    def test_missing_invalid(self):
        for kwargs in [dict(riichi=None), dict(dealer=None), dict(round_wind=None),
                       dict(hand=[None]*13)]:
            args = case(PINFU, "1m", **kwargs)
            self.assertIsNone(has_yaku(*args))
            with self.assertRaises(ValueError):
                score(*args)
        args = case(PINFU, "1m", indicators="", sticks=None)
        self.assertTrue(has_yaku(*args))
        with self.assertRaises(ValueError):
            score(*args)
        self.assertIsNone(has_yaku(*case(PINFU, "1m"), Events(ippatsu=True)))
        state, _ = case("5555m123456p789s1z", "1z")
        action = Action(dict(kind="ron", id="r", target=3, tile="0m"))
        self.assertIsNone(has_yaku(state, action))

    def test_limit_ladder(self):
        # Closed riichi + pinfu, 4p adds two han, 9m and 5s add one each.
        for n, expected in [(1, 1920), (2, 3000), (3, 4000), (4, 4000), (5, 6000)]:
            s = score(*case(PINFU, "1m", riichi=READY, indicators="4p"*min(n, 3)+"9m"*max(0, n-3)),
                      ura_indicators=["7z"]*min(n, 3)+["5s"]*max(0, n-3))
            self.assertEqual(s.basic, expected)
        s = score(*case("11122233344455m", "1m", indicators="9m9m"))
        self.assertEqual((s.yakuman, s.basic), (0, 8000))

    def test_more_patterns(self):
        for hand, win, calls, names in [
            ("123456789m123p99s", "3m", [], {"一气通贯"}),
            ("123789m111s99s", "1s", [("chi", "789p")], {"纯全带幺九"}),
            ("123789m777z11s", "1s", [("chi", "789p")], {"中", "混全带幺九"}),
            ("111999m55566677z", "1m", [], {"小三元", "混老头", "混一色", "白", "发"}),
            ("333m333p333s55z", "3m", [("pon", "222z")], {"三色同刻", "对对和"}),
            ("11122233344z789m", "9m", [], {"小四喜"}),
            ("234m55z", "5z", [("ankan", "1111m"), ("daiminkan", "3333p"),
                              ("kakan", "9999s")], {"三杠子"}),
            ("55z", "5z", [("ankan", "1111m"), ("daiminkan", "3333p"),
                          ("kakan", "9999s"), ("ankan", "8888s")], {"四杠子"}),
        ]:
            with self.subTest(hand=hand):
                s = score(*case(hand, win, calls=calls, indicators="6p"))
                self.assertTrue(names <= dict(s.yaku).keys(), s)


    def test_unknown_events(self):
        args = case(PINFU, "1m", riichi=READY)
        with self.assertRaisesRegex(ValueError, "unknown_ura"):
            score(*args, ura_indicators=[None])
        self.assertIsNone(has_yaku(*args, Events(last=None)))
        args = case(PINFU, "1m", tsumo=True, discards=[[], ["1s"], [], []])
        self.assertIsNone(has_yaku(*args, Events(first_draw=True)))

    def test_shape_agrees_with_shanten(self):
        # Closed tsumo guarantees a yaku, isolating the shape predicate.
        rng = random.Random(1901)
        for text in (PINFU, "111222333m789p55s", "19m19p19s12345677z", "113399m2277p44s66z"):
            hand = tiles(text)
            for _ in range(24):
                rng.shuffle(hand)
                candidate = hand[:-1] + [rng.choice(hand)]
                state, action = case(text, candidate[-1], tsumo=True, hand=candidate, indicators="")
                self.assertEqual(has_yaku(state, action), calculate(candidate).minimum == -1)
