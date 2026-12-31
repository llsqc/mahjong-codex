from collections import Counter
from copy import deepcopy
import unittest

from draw124 import MATCHES, HERE, PLANS, base, codec, generate, load, schema


def ready(hand):
    return schema.calculate(map(schema.code, hand), []).minimum == 0


def body(record):
    return [{k: (sorted(v[0]) if k == "tehais" else v)
             for k, v in e.items() if k not in ("scores", "deltas")} for e in record["events"]]


class DrawCases(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.records = [schema.load_record(MATCHES / f"complex-124-{i:02}.json") for i in PLANS]

    def audit(self, record, evidence):
        events = iter(record["events"])
        self.assertEqual(next(events), dict(type="start_game", id=0))
        scores = [25000]*4
        index = pot = 0
        tenpai = []
        for honba, (opening, live, dead) in enumerate(evidence):
            dealer = index % 4
            hands = deepcopy(opening)
            self.assertEqual(Counter(sum(hands, []) + live + dead), Counter(base.TILES))
            self.assertEqual((list(map(len, hands)), len(live), len(dead)), ([13]*4, 70, 14))
            self.assertEqual(next(events), dict(
                type="start_kyoku", bakaze="ES"[index//4], kyoku=dealer+1, oya=dealer,
                scores=scores, honba=honba, kyotaku=pot, dora_marker=dead[8],
                tehais=[hands[0]] + [["?"]*13]*3))
            rivers = [[] for _ in hands]
            locked = set()
            for turn, tile in enumerate(live):
                seat = (turn + dealer) % 4
                hand = hands[seat]
                self.assertEqual(next(events), dict(type="tsumo", actor=seat, pai="?" if seat else tile))
                drop = next(events)
                reach = drop["type"] == "reach"
                if reach:
                    self.assertEqual(drop["actor"], seat)
                    self.assertNotIn(seat, locked)
                    self.assertLessEqual(turn, 65)
                    self.assertGreaterEqual(scores[seat], 1000)
                    drop = next(events)
                self.assertEqual((drop["type"], drop["actor"]), ("dahai", seat))
                if drop["tsumogiri"]:
                    self.assertEqual(drop["pai"], tile)
                else:
                    self.assertNotIn(seat, locked)
                    hand.remove(drop["pai"])
                    hand.append(tile)
                rivers[seat].append(drop["pai"])
                if reach:
                    self.assertTrue(ready(hand))
                    self.assertEqual(next(events), dict(type="reach_accepted", actor=seat))
                    scores[seat] -= 1000
                    pot += 1
                    locked.add(seat)
            self.assertFalse(len({r[0] for r in rivers}) == 1 and rivers[0][0] in base.HONORS[:4])
            for river in rivers:
                self.assertTrue(any(t[0] in "2345678" for t in river))
            flags = [ready(h) for h in hands]
            tenpai.append("".join(str(i) for i, flag in enumerate(flags) if flag))
            n = sum(flags)
            for seat, h in enumerate(hands):
                if flags[seat]:
                    self.assertEqual(sorted(Counter(h).values()), [1]+[2]*6)
                    wait = next(t for t in h if h.count(t) == 1)
                    self.assertEqual(dead.count(wait), 3)
            gain, loss = [(0, 0), (3000, -1000), (1500, -1500), (1000, -3000), (0, 0)][n]
            delta = [gain if flag else loss for flag in flags]
            self.assertEqual(next(events), dict(type="ryukyoku", deltas=delta))
            self.assertEqual(next(events), dict(type="end_kyoku"))
            scores = [s+d for s, d in zip(scores, delta)]
            self.assertEqual(sum(scores)+1000*pot, 100000)
            index += not flags[dealer]

        last = next(events)
        self.assertEqual(index, 3 if record["format"] == "east_only" else 7)
        self.assertEqual((last["bakaze"], last["kyoku"], last["oya"], last["honba"],
                          last["kyotaku"], last["scores"]), ("ES"[index//4], 4, 3, len(evidence), pot, scores))
        *play, win, end, game = events
        self.assertEqual((end, game), (dict(type="end_kyoku"), dict(type="end_game")))
        winner = win["actor"]
        self.assertNotEqual(winner, 3)
        self.assertEqual((play[-1]["type"], play[-1]["actor"], win["type"], win["target"]),
                         ("tsumo", winner, "hora", winner))
        delta = [-1600 - 100*len(evidence)]*3 + [-3200 - 100*len(evidence)]
        delta[winner] = 1000*pot - sum(d for i, d in enumerate(delta) if i != winner)
        self.assertEqual(win["deltas"], delta)
        self.assertEqual(record["final_scores"], [s+d for s, d in zip(scores, delta)])
        self.assertGreaterEqual(max(record["final_scores"]), 30000)

        return tenpai

    def test_zero_penalty_rotation(self):
        for number, expected, dealer in [(2, "", 1), (4, "0123", 0)]:
            record, evidence = generate(number)
            self.assertEqual(self.audit(record, evidence)[0], expected)
            starts = [e for e in record["events"] if e["type"] == "start_kyoku"]
            self.assertEqual(starts[1]["oya"], dealer)
            starts[1].update(oya=1-dealer, kyoku=2-dealer)
            with self.assertRaises(AssertionError):
                self.audit(record, evidence)

    def test_files_and_ledger(self):
        self.assertEqual(len(list(MATCHES.glob("*.json"))), 4)
        self.assertEqual(Counter(r["format"] for r in self.records), {"east_only": 2, "hanchan": 2})
        for i, record in enumerate(self.records, 1):
            with self.subTest(case=i):
                expected, evidence = generate(i)
                self.assertEqual(record, expected)
                self.assertEqual(record["theme"], "random")
                raw = (MATCHES / (record["match_id"]+".json")).read_bytes()
                self.assertEqual(codec.dumps(expected), raw)
                self.assertEqual(codec.loads(raw), record)
                self.assertEqual(self.audit(record, evidence), ["".join(sorted(s)) for s in PLANS[i][2]])

    def test_unique(self):
        original = [codec.loads(p.read_bytes()) for p in (HERE.parent/"TASK-117"/"matches").glob("*.json")]
        self.assertEqual(len(original), 20)
        self.assertEqual(len(codec.deduplicate(original+self.records)), 24)
        seen = [body(r) for r in original]
        for record in self.records:
            self.assertNotIn(body(record), seen)
            seen.append(body(record))
        duplicate = dict(self.records[0], match_id="copy", title="重复")
        self.assertEqual(codec.deduplicate(self.records+[duplicate]), self.records)

    def test_corruption(self):
        for kind, change in [
            ("start_kyoku", lambda e: e["tehais"][1].__setitem__(0, "P")),
            ("tsumo", lambda e: e.update(actor=2)),
            ("reach_accepted", lambda e: e.update(actor=1)),
            ("ryukyoku", lambda e: e.update(deltas=[0]*4)),
        ]:
            record = deepcopy(self.records[0])
            change(next(e for e in record["events"] if e["type"] == kind))
            with self.assertRaises(ValueError):
                schema.validate(record)
        for key, value in [("kyotaku", 0), ("honba", 0), ("oya", 1)]:
            record = deepcopy(self.records[0])
            starts = [e for e in record["events"] if e["type"] == "start_kyoku"]
            starts[1][key] = value
            with self.assertRaises(ValueError):
                schema.validate(record)
        record, evidence = generate(1)
        next(e for e in record["events"] if e["type"] == "ryukyoku")["deltas"] = [-1000,3000,-1000,-1000]
        with self.assertRaises(AssertionError):
            self.audit(record, evidence)
        record, _ = generate(1)
        next(e for e in record["events"] if e["type"] == "hora")["deltas"][1] -= 5000
        with self.assertRaises(ValueError):
            codec.dumps(record)

    def test_replay090(self):
        bridge = load(121, "bridge")
        self.assertEqual(bridge.PIN, "8c8abb0b5f6a7478911ecddc3d8e94384db5e1ed")
        broken = deepcopy(self.records[0])
        broken["events"][2]["actor"] = 2
        *results, negative = bridge.replay(self.records+[broken])
        self.assertIn("error", negative)
        for record, row in zip(self.records, results, strict=True):
            with self.subTest(match=record["match_id"]):
                self.assertNotIn("error", row)
                self.assertEqual(row["count"], len(record["events"]))
                decisions = set(row["decisions"])
                for seq, e in enumerate(record["events"], 1):
                    if e["type"] == "start_kyoku":
                        start = seq
                    if seq in decisions:
                        self.assertEqual((e["type"], e["actor"]), ("tsumo", 0))
                    if e["type"] == "end_kyoku":
                        self.assertTrue(any(start < d < seq for d in decisions))
