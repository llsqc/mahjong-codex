import json
from pathlib import Path
import sys
import tempfile
import unittest

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import gate
from checks import compare, inspect, layout, notes, read

ROOT = HERE.parents[1]


def demo(i):
    fmt, theme = layout(i)
    scores = [25000]*4
    events = [dict(type="start_game", id=0)]
    add = events.append
    for j in range(4 if fmt == "east_only" else 8):
        dealer = j % 4
        own = "1m 3m 6m 9m 2p 4p 7p 1s 5s 8s E P C".split()
        add(dict(type="start_kyoku", bakaze="ES"[j//4], kyoku=dealer+1, oya=dealer,
                 honba=0, kyotaku=0, scores=scores.copy(), dora_marker="9p",
                 tehais=[own]+[["?"]*13]*3))
        winner = 2 if dealer == 1 else 1
        pot = 0
        actor = dealer
        for turn in range(4):
            if actor == 2 and j == 0 and theme == "meld":
                add(dict(type="pon", actor=2, target=1, pai="N", consumed=["N", "N"]))
                add(dict(type="dahai", actor=2, pai="W", tsumogiri=False))
            else:
                tile = ("123456789"[(i-1)%9] + "mps"[(i-1)//9]) if not actor else "?"
                add(dict(type="tsumo", actor=actor, pai=tile))
                ready = j == 0 and theme == "defense" and actor in (1, 2)
                if ready:
                    add(dict(type="reach", actor=actor))
                add(dict(type="dahai", actor=actor, pai=[tile, "N", "W", "F"][actor], tsumogiri=True))
                if ready:
                    add(dict(type="reach_accepted", actor=actor))
                    scores[actor] -= 1000
                    pot += 1000
            actor = (actor+1) % 4
        while actor != winner:
            tile = "4m" if actor == 0 else "?"
            add(dict(type="tsumo", actor=actor, pai=tile))
            add(dict(type="dahai", actor=actor, pai=tile if not actor else "8p", tsumogiri=True))
            actor = (actor+1) % 4
        add(dict(type="tsumo", actor=winner, pai="?"))
        delta = [-2000 if a == dealer else -1000 for a in range(4)]
        delta[winner] = 4000+pot
        add(dict(type="hora", actor=winner, target=winner, pai="3p", deltas=delta))
        scores = [a+b for a, b in zip(scores, delta)]
        add(dict(type="end_kyoku"))
    add(dict(type="end_game"))
    return dict(match_id=f"demo-{i:02}", synthetic=True, schema_version=1, format=fmt,
                theme=theme, title="合成", events=events, annotations=[], final_scores=scores)


def populate(root):
    for i in range(115, 121):
        for category in ("reports", "tests"):
            folder = root/category/f"TASK-{i}"
            folder.mkdir(parents=True)
            (folder/"README.md").write_text("fixture")
        (root/"tasks").mkdir(exist_ok=True)
        (root/"tasks"/f"TASK-{i}.md").write_text("状态 DONE\n", encoding="utf8")
    tests = root/"tests"
    (tests/"TASK-115/schema.py").write_text("def validate(r): return None")
    (tests/"TASK-116/generate.py").write_text(
        """import json
from pathlib import Path
def generate(seed, fmt):
    name = "demo-01.json" if fmt == "east_only" else "demo-06.json"
    file = Path(__file__).parents[1]/"TASK-117"/"matches"/name
    return dict(json.loads(file.read_text()), theme="random")""")
    (tests/"TASK-119/record_io.py").write_text(
        "from json import dumps, loads\ndef fingerprint(r): return str(r['events'])")
    (tests/"TASK-120/notes.py").write_text("""
def annotate(r):
    return [dict(seq=3, kind=k, text='演示', akagi='切东', codex='切白')
            for k in ('highlight', 'decision', 'fault')]
""", encoding="utf8")
    parts = [dict(partial=True, format=fmt, events=[dict(type="tsumo", actor=0, pai=f"{i}m")])
             for fmt in gate.FORMATS for i in range(1, 9)]
    (tests/"TASK-118/index.json").write_text(json.dumps(parts))
    library = tests/"TASK-117/matches"
    library.mkdir()
    for i in range(1, 21):
        r = demo(i)
        (library/(r["match_id"]+".json")).write_text(json.dumps(r))
    return library


class Gate121(unittest.TestCase):
    def test_partial_seat_context_is_not_a_complete_game(self):
        events = [dict(type="start_game", id=0), dict(type="start_kyoku"),
                  dict(type="tsumo", actor=0, pai="2m")]
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            samples = [events, events, events[:2], events + [events[0]],
                       events + [dict(type="end_game")], events + [dict(type="end_kyoku")]]
            (root / "clips.json").write_text(json.dumps([
                dict(partial=True, format="east_only", events=s) for s in samples]))
            self.assertEqual(gate.fragments(root), dict(east_only=1, hanchan=0))

    def setUp(self):
        (ROOT/"scratch").mkdir(exist_ok=True)
        tmp = tempfile.TemporaryDirectory(dir=ROOT/"scratch")
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)

    def test_actual_090_twenty_and_two_rejections(self):
        populate(self.root)
        result = gate.gate(self.root)
        self.assertTrue(result["passed"], result)
        self.assertEqual(result["full"], 20)
        self.assertEqual(result["replayed"], 20)
        self.assertEqual(result["negative"], ["ContractException"]*2)
        print("synthetic snapshots, decisions:", *(sum(row[k] for row in result["matches"].values())
                                                   for k in ("snapshots", "decisions")))
        self.assertEqual(result["partial"], dict(east_only=8, hanchan=8))
        for row in result["matches"].values():
            self.assertEqual(row["events"], row["snapshots"])
            self.assertTrue(row["annotated_roundtrip"])
            self.assertGreaterEqual(row["decisions"], row["hands"])

    def test_missing(self):
        result = gate.gate(self.root)
        self.assertFalse(result["passed"])
        self.assertEqual(result["full"], 0)
        self.assertIn("117:inventory", result["errors"])

    def test_duplicate_and_pending(self):
        from unittest.mock import patch
        library = populate(self.root)
        r = demo(1)
        r.update(match_id="demo-02", title="改名")
        r["events"][1]["tehais"][0].reverse()
        (library/"demo-02.json").write_text(json.dumps(r))
        (self.root/"tasks/TASK-116.md").write_text("状态 REVIEW", encoding="utf8")
        (self.root/"tests/TASK-118/index.json").write_text("[]")

        def fake(batch):
            return [dict(count=len(r["events"]), decisions=sum(inspect(r), []))
                    for r in batch[:-2]] + [dict(error="ContractException", count=1)]*2
        with patch.object(gate, "replay", fake):
            result = gate.gate(self.root)
        self.assertFalse(result["passed"])
        self.assertEqual(result["full"], 18)
        self.assertIn("116:pending", result["errors"])
        self.assertIn("118:partial_count", result["errors"])

    def test_damage(self):
        for mutate in (
            lambda r: r["events"][1].update(honba=1),
            lambda r: r["events"][1]["tehais"][1].pop(),
            lambda r: r["events"][1]["tehais"][0].__setitem__(slice(0, 2), ["5mr"]*2),
            lambda r: r["events"][4].update(pai="E"),
            lambda r: r["events"][1]["scores"].pop(),
            lambda r: r["final_scores"].reverse(),
            lambda r: next(e for e in r["events"] if e["type"] == "hora")["deltas"].__setitem__(0, 0),
            lambda r: r.update(theme="defense"),
            lambda r: r.update(theme="meld"),
            lambda r: r.update(format="hanchan"),
        ):
            r = demo(1)
            mutate(r)
            with self.assertRaises(ValueError):
                inspect(r)

    def test_notes_and_windows(self):
        for i in (17, 19):
            with self.assertRaises(ValueError):
                notes(demo(i), [dict(seq=3, kind="highlight", text="演示")])
        with self.assertRaises(ValueError):
            notes(demo(1), [dict(seq=0, kind="highlight", text="演示")])
        r = demo(1)
        with self.assertRaises(ValueError):
            compare(inspect(r), r["events"], dict(count=len(r["events"]), decisions=[3]))

    def test_carry_and_repeat(self):
        r = demo(11)
        events = r["events"]
        end = next(i for i, e in enumerate(events) if e["type"] == "end_kyoku")
        # Draw with both deposits retained. Dealer repeats, then a win pays the pool.
        import copy
        extra = copy.deepcopy(events[1:end+1])
        extra[-2] = dict(type="ryukyoku", deltas=[0]*4)
        events[1].update(honba=1, kyotaku=2, scores=[25000, 24000, 24000, 25000])
        events[end-1]["deltas"] = [-2100, 8300, -1100, -1100]
        for e in events[end+1:]+[dict(scores=r["final_scores"])]:
            if "scores" in e:
                for seat, change in enumerate([-100, 1300, -1100, -100]):
                    e["scores"][seat] += change
        events[1:1] = extra
        self.assertEqual(len(inspect(r)), 5)
        payment = events[len(extra)+end-1]["deltas"]
        payment[1] -= 2000
        with self.assertRaisesRegex(ValueError, "pool"):
            inspect(r)
        payment[1] += 2000
        events[len(extra)+1]["kyotaku"] = 0
        with self.assertRaises(ValueError):
            inspect(r)

    def test_transport(self):
        file = self.root/"bad.json"
        for data in (b'{"k":1,"k":2}', b'\xef\xbb\xbf{}', b'{"n":NaN}', b'\xff'):
            file.write_bytes(data)
            with self.assertRaises(ValueError):
                read(file)
