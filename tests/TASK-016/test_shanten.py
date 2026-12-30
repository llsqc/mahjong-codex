import json
import random
import unittest
from itertools import combinations_with_replacement
from pathlib import Path

from src.domain import State, Tile
from src.mahjong.shanten import Shanten, calculate, from_state


def tiles(notation):
    return [n + group[-1] for group in notation.split() for n in group[:-1]]


def pon(code):
    return dict(kind="pon", consumed=[code] * 2, tile=code, target=1)


class TestShanten(unittest.TestCase):
    def test_regular(self):
        for hand, expected in [
            ("123456m 340p 678s 55z", -1),
            ("123456m 340p 67s 55z", 0),
            ("123456m 340p 67s 55z 9m", 0),
            ("1112223334445m", 0),
            ("11122233344455m", -1),
            ("1111m 222p 333s 444z", 1),  # no fifth 1m
            ("123456789m 12344z", 1),  # honors cannot run
            ("123m 456p 789s 89m 11p 1s", 0),
            ("19m 19p 19s 1234567z", 8),
        ]:
            with self.subTest(hand=hand):
                self.assertEqual(calculate(tiles(hand)).regular, expected)

    def test_seven_distinct_pairs(self):
        for hand, expected in [
            ("1105m 2299p 4488s 77z", -1),
            ("1105m 2299p 4488s 7z", 0),
            ("1105m 2299p 4488s 67z", 0),
            ("1111m 2299p 4488s 77z", 1),
            ("1111m 2222p 3333s 44z", 5),
        ]:
            with self.subTest(hand=hand):
                result = calculate(tiles(hand))
                self.assertEqual(result.chiitoitsu, expected)
                if expected <= 0:
                    self.assertEqual(result.minimum, expected)
        both = calculate(tiles("11223344556677m"))
        self.assertEqual((both.regular, both.chiitoitsu), (-1, -1))

    def test_orphans(self):
        for hand, expected in [
            ("19m 19p 19s 12345677z", -1),
            ("19m 19p 19s 1234567z", 0),
            ("119m 19p 19s 123456z", 0),
            ("19m 19p 19s 1234567z 0m", 0),
            ("1199m 19p 19s 12345z", 1),
        ]:
            with self.subTest(hand=hand):
                result = calculate(tiles(hand))
                self.assertEqual((result.kokushi, result.minimum), (expected, expected))

    def test_snapshot(self):
        fixture = json.loads(Path("contracts/example.json").read_text(encoding="utf8"))
        data = fixture["state"]
        self.assertEqual(from_state(State(data)), Shanten(0, 5, 9))
        data.update(self=2, draw="5z", hand=tiles("123p 456s 777z 55z"))
        for group in [
            dict(kind="chi", target=1, tile="0m", consumed=tiles("46m")),
            pon("5m"),
            dict(kind="ankan", consumed=tiles("0555m")),
            dict(kind="daiminkan", target=1, tile="5m", consumed=tiles("055m")),
            dict(kind="kakan", target=1, tile="0m", consumed=tiles("555m")),
        ]:
            data["melds"][2] = [group]
            with self.subTest(kind=group["kind"]):
                self.assertEqual(from_state(State(data)), Shanten(-1, None, None))
                self.assertEqual(calculate(data["hand"][:-1], [group]), Shanten(0, None, None))
        data["hand"][0] = None
        with self.assertRaises(ValueError):
            from_state(State(data))

    def test_four_groups(self):
        groups = [pon(str(i) + "z") for i in range(1, 5)]
        self.assertEqual(calculate([Tile("0s"), "5s"], groups).minimum, -1)
        self.assertEqual(calculate(["0s"], groups).minimum, 0)
        self.assertEqual(calculate(["1z"], groups).minimum, 1)

    def test_invalid(self):
        for hand, groups in [
            ("123m", []), ("123456789m 123456p", []),
            ("05555m 123p 456s 77z", []),
            ("05m 123p 456s 77z", [pon("5m")]),
            ("05m 123p 456s 77z", [dict(kind="pass")]),
            ("05m 123p 456s 77z", [pon("8z")]),
            ("05m 123p 456s 77z", [dict(kind="ankan", consumed=tiles("111p"))]),
        ]:
            with self.subTest(hand=hand, groups=groups), self.assertRaises(ValueError):
                calculate(tiles(hand), groups)

    def test_order_and_red_identity(self):
        rng = random.Random(16)
        for notation, groups in [
            ("123405m 340p 067s 77z", []),
            ("1105m 2299p 4488s 7z", []),
            ("119m 19p 19s 123456z", []),
            ("123m 05s 678p", [pon("1z"), pon("2z")]),
        ]:
            hand = tiles(notation)
            expected = calculate([Tile(t).base for t in hand], groups)
            for _ in range(50):
                rng.shuffle(hand)
                rng.shuffle(groups)
                original = hand.copy()
                self.assertEqual(calculate(hand, groups), expected)
                self.assertEqual(hand, original)

    def test_generated_wins_and_waits(self):
        rng = random.Random(1601)
        kinds = tiles("123456789m 123456789p 123456789s 1234567z")
        sets = [[t] * 3 for t in kinds]
        sets.extend(kinds[i:i + 3] for i in range(27) if i % 9 < 7)
        checked = 0
        while checked < 200:
            hand = [rng.choice(kinds)] * 2
            for _ in range(4):
                hand.extend(rng.choice(sets))
            if any(hand.count(t) > 4 for t in hand):
                continue
            self.assertEqual(calculate(hand).regular, -1, hand)
            for i in range(14):
                self.assertEqual(calculate(hand[:i] + hand[i+1:]).regular, 0, hand)
            checked += 1

    def test_exhaustive_small_hands(self):
        # Three fixed honor sets. Independently build all 1-set + pair
        # targets over 1-9m. An off-suit component would add no overlap.
        groups = [pon(t) for t in tiles("123z")]
        ranks = range(9)
        sets = [(i,) * 3 for i in ranks] + [(i, i+1, i+2) for i in range(7)]
        targets = []
        for meld in sets:
            for i in ranks:
                target = meld + (i, i)
                if target.count(i) <= 4:
                    targets.append(tuple(target.count(j) for j in ranks))
        for size in (4, 5):
            for hand in combinations_with_replacement(ranks, size):
                counts = tuple(hand.count(j) for j in ranks)
                if max(counts) > 4:
                    continue
                overlap = max(sum(map(min, counts, target)) for target in targets)
                actual = calculate([f"{i+1}m" for i in hand], groups)
                self.assertEqual(actual.regular, 4 - overlap, hand)
