"""Reconstruct play from actual sampled walls, independently of the generator's hands."""
from collections import Counter
from copy import deepcopy
import importlib.util
import json
from pathlib import Path
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("matchgen116", Path(__file__).with_name("generate.py"))
gen = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gen)


def sample(seed, fmt):
    walls = []
    original = gen._wall

    def capture(*args):
        result = original(*args)
        if gen._safe_opening(result[1][0], result[0][52 + (-args[1]) % 4]):
            walls.append(result[0].copy())
        return result

    with patch.object(gen, "_wall", capture):
        record = gen.generate(seed, fmt)
    return record, walls


class MatchTest(unittest.TestCase):
    def audit(self, record, walls):
        self.assertEqual(set(record), set(
            "schema_version synthetic match_id format title theme events final_scores annotations".split()))
        self.assertIs(record["synthetic"], True)
        self.assertEqual(record["schema_version"], 1)
        self.assertRegex(record["match_id"], r"^[a-z0-9-]{1,64}$")
        self.assertEqual(record["theme"], "random")
        self.assertEqual(record["annotations"], [])
        events = iter(record["events"])
        self.assertEqual(next(events), {"type": "start_game", "id": 0})
        scores = [25000]*4
        index = honba = 0
        for wall in walls:
            self.assertEqual(len(wall), 136)
            self.assertEqual(Counter(t[:2] for t in wall), Counter({
                t: 4 for t in list("ESWNPFC") + [f"{i}{s}" for i in range(1, 10) for s in "mps"]}))
            self.assertCountEqual([t for t in wall if len(t) > 2], ["5mr", "5pr", "5sr"])
            dealer = index % 4
            hands = []
            for seat in range(4):
                offset = (seat-dealer) % 4
                hand = []
                for start in range(offset*4, 48, 16):
                    hand.extend(wall[start:start+4])
                hands.append(hand + [wall[48+offset]])
            self.assertEqual(next(events), dict(
                type="start_kyoku", bakaze="ES"[index//4], kyoku=dealer+1, oya=dealer,
                honba=honba, kyotaku=0, scores=scores, dora_marker=wall[130],
                tehais=[hands[0]] + [["?"]*13]*3))
            self.assertIn(wall[130], "ESWNPFC")
            own = 0
            first = []
            for i, tile in enumerate(wall[52:122]):
                a = (dealer+i) % 4
                own += a == 0
                self.assertEqual(next(events), dict(type="tsumo", actor=a, pai=tile if not a else "?"))
                move = next(events)
                hand = hands[a]
                if move["type"] == "hora":
                    counts = Counter(hand + [tile])
                    self.assertEqual(list(counts.values()), [2]*7)
                    for t in counts:
                        self.assertRegex(t, r"^[234678][mps]$")
                        self.assertFalse(all(f"{int(t[0])+d}{t[1]}" in counts for d in (1, 2)))
                    delta = [-1600-honba*100]*4
                    if a == dealer:
                        delta = [-3200-honba*100]*4
                    else:
                        delta[dealer] -= 1600
                    delta[a] = 0
                    delta[a] = -sum(delta)
                    self.assertEqual(move, dict(type="hora", actor=a, target=a, pai=tile, deltas=delta))
                    scores = [s+d for s, d in zip(scores, delta)]
                    self.assertEqual(sum(scores), 100000)
                    self.assertGreater(min(scores), 0)
                    honba = honba+1 if a == dealer else 0
                    index += a != dealer
                    break
                self.assertEqual(move, dict(type="dahai", actor=a, pai=move["pai"],
                                            tsumogiri=move["tsumogiri"]))
                if i < 4:
                    first.append(move["pai"])
                if move["tsumogiri"]:
                    self.assertEqual(move["pai"], tile)
                else:
                    self.assertIn(move["pai"], hand)
                    hand.remove(move["pai"])
                    hand.append(tile)
            else:
                self.fail("live wall exhausted")
            self.assertFalse(len(set(first)) == 1 and first[0] in "ESWN")
            self.assertGreater(own, 0)
            self.assertEqual(next(events), {"type": "end_kyoku"})
        self.assertEqual(index, 4 if record["format"] == "east_only" else 8)
        self.assertEqual(list(events), [{"type": "end_game"}])
        self.assertEqual(scores, record["final_scores"])
        self.assertGreaterEqual(max(scores), 30000)

    def test_twenty_matches(self):
        ids, openings = set(), set()
        for fmt in ("east_only", "hanchan"):
            for seed in range(10):
                with self.subTest(seed=seed, fmt=fmt):
                    rec, walls = sample(seed, fmt)
                    self.audit(rec, walls)
                    self.assertEqual(json.loads(json.dumps(rec)), gen.generate(seed, fmt))
                    ids.add(rec["match_id"])
                    openings.add(tuple(rec["events"][1]["tehais"][0]))
        self.assertEqual(len(ids), 20)
        self.assertEqual(len(openings), 20)

    def test_wall_mutations(self):
        rec, walls = sample(2, "east_only")
        for old, new in (("5mr", "5m"), ("5p", "5pr"), ("E", "S")):
            bad = deepcopy(walls)
            bad[0][bad[0].index(old)] = new
            with self.subTest(old=old), self.assertRaises(AssertionError):
                self.audit(rec, bad)

    def test_event_mutations(self):
        rec, walls = sample(1, "hanchan")
        for mutation in ("order", "hidden", "claimed", "payment", "scores", "rotation", "final"):
            bad = deepcopy(rec)
            events = bad["events"]
            if mutation == "order":
                events[2], events[3] = events[3], events[2]
            elif mutation == "hidden":
                next(e for e in events if e.get("pai") == "?")["pai"] = "1m"
            elif mutation == "claimed":
                events[3].update(tsumogiri=False, pai=next(
                    t for t in gen.TILES if t not in events[1]["tehais"][0]))
            elif mutation == "payment":
                delta = next(e for e in events if e["type"] == "hora")["deltas"]
                delta[0] += 100
                delta[1] -= 100
            elif mutation == "scores":
                [e for e in events if e["type"] == "start_kyoku"][1]["scores"][0] += 100
            elif mutation == "rotation":
                events[1]["oya"] = 1
            else:
                bad["final_scores"][1] -= 100
            with self.subTest(mutation=mutation), self.assertRaises(AssertionError):
                self.audit(bad, walls)

    def test_inputs_and_batch(self):
        for seed in (-1, True, 2**64, 1.2, "42"):
            with self.assertRaises(ValueError):
                gen.generate(seed, "hanchan")
        with self.assertRaises(ValueError):
            gen.generate(0, "east")
        self.audit(*sample(2**64-1, "east_only"))
        self.assertEqual(gen.statistics(20), dict(east_only=10, hanchan=10, hands=128, events=10600))
