"""Independent checks of the public stream against physical tiles in the deal."""
from collections import Counter
from copy import deepcopy
import unittest

from kan123 import HERE, NAMES, base, codec, dependency, generate, schema, slots

bridge = dependency(121, "bridge")
checks = dependency(121, "checks")


class KanCases(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.paths = sorted((HERE / "matches").glob("*.json"))
        cls.records = [schema.load_record(p) for p in cls.paths]

    def audit(self, events, wall):
        opening = events[0]
        dealer = opening["oya"]
        self.assertCountEqual(wall, base.TILES)
        hands = [[] for _ in range(4)]
        for i, seat in enumerate(slots(dealer)):
            hands[seat].append(wall[i])
        self.assertEqual(opening["tehais"], [hands[0].copy()] + [["?"]*13]*3)
        self.assertEqual(opening["dora_marker"], wall[130])
        live, dead = wall[52:122], wall[122:]
        river, meld = [], []
        kan = None
        replacement = False
        draws = 0
        for i, e in enumerate(events[1:], 1):
            k, a, t = e["type"], e.get("actor"), e.get("pai")
            if k == "tsumo":
                if replacement:
                    self.assertEqual(a, 0)
                    tile = dead.pop()
                    dead.insert(0, live.pop())
                    replacement = False
                else:
                    tile = live.pop(0)
                draws += 1
                self.assertEqual(t, "?" if a else tile)
                hands[a].append(tile)
            elif k == "dahai":
                if e["tsumogiri"]:
                    self.assertEqual(hands[a].pop(), t)
                else:
                    self.assertIn(t, hands[a] if events[i-1]["type"] == "pon" else hands[a][:-1])
                    hands[a].remove(t)
                river.append(t)
                if not meld and len(river) == 4:
                    self.assertFalse(len(set(river)) == 1 and t in "ESWN")
            elif k in NAMES or k == "pon":
                self.assertEqual(a, 0)
                if k in ("pon", "daiminkan"):
                    self.assertEqual(events[i-1]["actor"], e["target"])
                    self.assertEqual(river.pop(), t)
                    meld.append(t)
                if k == "kakan":
                    self.assertCountEqual(meld, e["consumed"])
                for used in ([t] if k == "kakan" else e["consumed"]):
                    hands[0].remove(used)
                    meld.append(used)
                if k != "pon":
                    self.assertIsNone(kan)
                    kan = k
                    self.assertEqual(meld, [meld[0]]*4)
                    self.assertEqual(len(hands[0]), 10)
                    self.assertEqual([x["type"] for x in events[i+1:i+4]], ["dora", "tsumo", "dahai"])
            elif k == "dora":
                self.assertEqual(events[i-1]["type"], kan)
                self.assertEqual(e["dora_marker"], wall[128])
                self.assertEqual(dict(P="F", F="C", C="P")[wall[128]], meld[0])
                replacement = True
            elif k == "hora":
                self.assertEqual(t, hands[a][-1])
                self.assertEqual(a, e["target"])
                self.assertNotEqual(a, dealer)
                if kan:
                    self.assertEqual(a, 0)
                    self.assertEqual(len(hands[a]), 11)
                    unit = 3000 if kan == "ankan" else 2000
                else:
                    self.assertEqual(sorted(Counter(hands[a]).values()), [2]*7)
                    self.assertTrue(all(x[0] in "234678" for x in hands[a]))
                    self.assertIn(wall[130], base.HONORS)
                    unit = 1600
                self.assertEqual(e["deltas"], [4*unit if j == a else -2*unit if j == dealer
                                               else -unit for j in range(4)])
            else:
                self.assertEqual(k, "end_kyoku")
            self.assertEqual(len(dead), 14)
            self.assertEqual(len(live), 70-draws)
            self.assertCountEqual(live + dead + river + meld + sum(hands, []), base.TILES)
        self.assertFalse(replacement)

    def test_deals_and_transport(self):
        self.assertEqual(len(self.records), 4)
        known = {codec.fingerprint(checks.read(p))
                 for p in (HERE.parent / "TASK-117/matches").glob("*.json")}
        self.assertEqual(len(known), 20)
        for number, (path, record) in enumerate(zip(self.paths, self.records), 1):
            with self.subTest(number=number):
                expected, walls = generate(number)
                self.assertEqual(path.stem, f"complex-123-{number:02}")
                self.assertEqual(path.stem, record["match_id"])
                self.assertEqual(record["format"], "east_only" if number <= 2 else "hanchan")
                self.assertEqual(record["theme"], "random")
                self.assertEqual(path.read_bytes(), codec.dumps(expected))
                self.assertEqual(codec.loads(path.read_bytes()), record)
                self.assertNotIn(codec.fingerprint(record), known)
                known.add(codec.fingerprint(record))
                checks.notes(record, record["annotations"])
                events = record["events"]
                self.assertCountEqual([events[n["seq"]-1]["type"] for n in record["annotations"]], NAMES.keys())
                self.assertCountEqual([e["type"] for e in events if e["type"] in NAMES], NAMES.keys())
                self.assertEqual(len(walls), 4 if number <= 2 else 8)
                for start, end in zip(walls, [*list(walls)[1:], len(events)]):
                    self.audit(events[start-1:end-1], walls[start])

    def test_frozen_replay(self):
        self.assertEqual(bridge.PIN, "8c8abb0b5f6a7478911ecddc3d8e94384db5e1ed")
        for record, result in zip(self.records, bridge.replay(self.records), strict=True):
            with self.subTest(match=record["match_id"]):
                events = record["events"]
                self.assertNotIn("error", result)
                self.assertEqual(result["count"], len(events))
                checks.compare(checks.inspect(record), events, result)
                for seq, e in enumerate(events, 1):
                    if e["type"] in NAMES:
                        self.assertIn(seq+2, result["decisions"])

    def test_rejected_streams(self):
        for kind, field, bad in [
            ("start_kyoku", "oya", 2), ("ankan", "consumed", ["C"]*3),
            ("daiminkan", "target", 0), ("kakan", "consumed", ["F"]*3),
            ("dora", "dora_marker", "C"), ("hora", "deltas", [0]*4),
        ]:
            with self.subTest(kind=kind):
                r = deepcopy(self.records[0])
                next(e for e in r["events"] if e["type"] == kind)[field] = bad
                with self.assertRaises(ValueError):
                    schema.validate(r)
        for fault in ("hidden", "missing", "duplicate", "actor", "balance"):
            with self.subTest(fault=fault):
                r = deepcopy(self.records[0])
                events = r["events"]
                i = next(i for i, e in enumerate(events) if e["type"] == "dora")
                if fault == "hidden":
                    next(e for e in events if e.get("pai") == "?")["pai"] = "1s"
                elif fault == "missing":
                    events.pop(i+1)
                elif fault == "duplicate":
                    events.insert(i, events[i].copy())
                elif fault == "actor":
                    events[i+1]["actor"] = 1
                else:
                    r["final_scores"][0] += 100
                with self.assertRaises(ValueError):
                    schema.validate(r)

    def test_private_wall_faults(self):
        r, walls = generate(1)
        start, end = list(walls)[1:3]
        hand = r["events"][start-1:end-1]
        for index in (128, 135):
            wall = walls[start].copy()
            wall[index], wall[129] = wall[129], wall[index]
            with self.assertRaises(AssertionError):
                self.audit(hand, wall)
