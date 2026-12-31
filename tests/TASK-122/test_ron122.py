"""Independent private-wall and public replay checks for the four fixed records."""
from collections import Counter
from copy import deepcopy
import unittest

from ron122 import HERE, base, codec, generate, load

schema = load(115, "schema")
bridge = load(121, "bridge")
MATCHES = HERE / "matches"


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def check_win(hand, river, passed, discard, win, start):
    winner, payer, tile = win["actor"], discard["actor"], discard["pai"]
    require(winner != payer and win["target"] == payer and win["pai"] == tile, "source")
    counts = Counter(hand + [tile])
    require(sorted(counts.values()) == [2]*7, "seven pairs")
    # This restricted alphabet excludes sequences, terminals, honors and red fives.
    require(all(t in {f"{n}{s}" for n in (2, 3, 7, 8) for s in "mps"} for t in counts)
            and start["dora_marker"] in base.HONORS, "yaku or bonus")
    require(len({t[1] for t in counts}) > 1, "flush")
    require(tile not in river, "discard furiten")
    require(tile not in passed, "temporary furiten")
    # Closed tanyao + chiitoitsu, no riichi, no last discard, 25 fu 3 han.
    raw = 25 * 2**(3+2) * (6 if start["oya"] == winner else 4)
    payment = (raw+99)//100*100 + start["honba"]*300
    expected = [0]*4
    expected[payer], expected[winner] = -payment, payment
    require(win["deltas"] == expected, "payment")


def audit(record, walls):
    scores = [25000]*4
    index = repeat = 0
    events = record["events"]
    pos = 1
    windows = []
    for wall in walls:
        start = events[pos]
        dealer = index % 4
        require((start["bakaze"], start["kyoku"], start["oya"], start["honba"],
                 start["kyotaku"], start["scores"]) ==
                ("ES"[index//4], dealer+1, dealer, repeat, 0, scores), "round")
        require(Counter(wall) == Counter(base.TILES) and wall[130] == start["dora_marker"], "wall")
        hands = [[] for _ in range(4)]
        for i, t in enumerate(wall[:52]):
            hands[(dealer + (i//4 if i < 48 else i)) % 4].append(t)
        require(start["tehais"] == [hands[0]] + [["?"]*13]*3, "projection")
        pos += 1
        stop = next(i for i in range(pos, len(events)) if events[i]["type"] == "hora")
        win = events[stop]
        winner = win["actor"]
        windows.append(set())
        river, passed = [], []
        require(schema.calculate(map(schema.code, hands[winner]), []).minimum > 0, "early wait")
        ready = False
        for turn, i in enumerate(range(pos, stop, 2)):
            draw, drop = events[i:i+2]
            seat = (dealer+turn) % 4
            tile = wall[52+turn]
            require(turn < 69 and draw == dict(type="tsumo", actor=seat,
                                               pai="?" if seat else tile), "draw")
            if seat == 0:
                windows[-1].add(i+1)
            require(drop["type"] == "dahai" and drop["actor"] == seat, "order")
            if drop["tsumogiri"]:
                require(drop["pai"] == tile, "tsumogiri")
            else:
                hands[seat].remove(drop["pai"])
                hands[seat].append(tile)
            if seat == winner:
                river.append(drop["pai"])
                require(not ready, "extra winner draw")
                # Earlier tsumogiri leave the initial non-tenpai hand unchanged.
                ready = not drop["tsumogiri"]
            elif ready and i+2 < stop:
                passed.append(drop["pai"])
        require(ready, "missing wait")
        check_win(hands[winner], river, passed, events[stop-1], win, start)
        scores = [s+d for s, d in zip(scores, win["deltas"])]
        if winner == dealer:
            repeat += 1
        else:
            repeat = 0
            index += 1
        require(events[stop+1] == {"type": "end_kyoku"}, "end")
        pos = stop+2
    require(pos == len(events)-1 and index == base.LENGTH[record["format"]] and not repeat
            and scores == record["final_scores"] and max(scores) >= 30000, "finish")
    return windows


class Ron122(unittest.TestCase):
    def test_records(self):
        paths = sorted(MATCHES.glob("*.json"))
        self.assertEqual(len(paths), 4)
        records, windows = [], []
        for n, path in enumerate(paths, 1):
            expected, walls = generate(n)
            record = schema.load_record(path)
            self.assertEqual(path.stem, record["match_id"])
            self.assertEqual(record, expected)
            self.assertEqual(record["format"], "east_only" if n <= 2 else "hanchan")
            self.assertEqual(path.read_bytes(), codec.dumps(expected) + b"\n")
            self.assertEqual(codec.loads(codec.dumps(record)), record)
            self.assertEqual({(e["actor"] == 0, e["target"] == 0) for e in record["events"]
                              if e["type"] == "hora"}, {(True, False), (False, True), (False, False)})
            windows.append(audit(record, walls))
            records.append(record)
        originals = [codec.loads(p.read_bytes()) for p in
                     (HERE.parent / "TASK-117/matches").glob("demo-*.json")]
        self.assertEqual(len(originals), 20)
        self.assertEqual(len(codec.deduplicate(originals + records)), 24)
        self.assertEqual(len(schema.index_directory(MATCHES)), 4)
        results = bridge.replay(records)
        for record, hands, result in zip(records, windows, results, strict=True):
            with self.subTest(match=record["match_id"]):
                self.assertNotIn("error", result)
                self.assertEqual(result["count"], len(record["events"]))
                self.assertTrue(all(w.intersection(result["decisions"]) for w in hands))

    def test_bad_win(self):
        hand = "2m 3m 7m 8m 2p 3p".split()*2 + ["8s"]
        args = [hand, [], [], dict(actor=2, pai="8s"),
                dict(actor=0, target=2, pai="8s", deltas=[3200, 0, -3200, 0]),
                dict(oya=1, honba=0, dora_marker="E")]
        check_win(*args)
        for reason, change in [
            ("discard furiten", lambda a: a[1].append("8s")),
            ("temporary furiten", lambda a: a[2].append("8s")),
            ("seven pairs", lambda a: a[0].pop()),
            ("yaku", lambda a: a[0].__setitem__(slice(0, 12), "1m 3m 7m 8m 2p 3p".split()*2)),
            ("source", lambda a: a[4].update(target=3)),
            ("payment", lambda a: a[4].update(deltas=[3200, -3200, 0, 0])),
            ("payment", lambda a: a[5].update(honba=1)),
        ]:
            bad = deepcopy(args)
            change(bad)
            with self.assertRaisesRegex(ValueError, reason):
                check_win(*bad)

    def test_bad_stream(self):
        for change in [lambda e: e[1]["tehais"][1].__setitem__(0, "E"),
                       lambda e: e[2].update(actor=3),
                       lambda e: next(x for x in e if x.get("honba") == 1).update(honba=0)]:
            record, _ = generate(1)
            change(record["events"])
            with self.assertRaises(ValueError):
                schema.validate(record)
        record, _ = generate(2)
        self.assertEqual(len(codec.deduplicate([record, dict(record, match_id="copy")])), 1)
