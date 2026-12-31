import copy
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

from src.replay.simulation.scenarios import scenario

HERE = Path(__file__).resolve().parent
SPEC = importlib.util.spec_from_file_location("demo115", HERE / "schema.py")
schema = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(schema)


def converted(fmt="east_only"):
    events = list(scenario(fmt))
    events[0]["id"] = 0
    last = next(e for e in reversed(events) if e["type"] == "start_kyoku")
    final = [s + d for s, d in zip(last["scores"], events[-3]["deltas"])]
    return dict(schema_version=1, synthetic=True, match_id="sample", format=fmt,
                title="合成示例", theme="ordinary", annotations=[], events=events, final_scores=final)


def draw(a, tile="?"):
    return dict(type="tsumo", actor=a, pai=tile)


def discard(a, tile, drawn=True):
    return dict(type="dahai", actor=a, pai=tile, tsumogiri=drawn)


def small(fmt="east_only", tile="5mr"):
    r = converted(fmt)
    events = r["events"] = [dict(type="start_game", id=0)]
    scores = [25000] * 4
    for i in range(4 if fmt == "east_only" else 8):
        dealer = i % 4
        events.append(dict(type="start_kyoku", oya=dealer, kyoku=dealer+1, bakaze="ES"[i//4],
                           kyotaku=0, honba=0, scores=scores.copy(), dora_marker="F",
                           tehais=["1m 1m 2m 3m 3p 4p 6s 7s 8s P P N E".split(),
                                   *[["?"] * 13 for _ in range(3)]]))
        for a in range(dealer or 4, 4):
            events.extend([draw(a), discard(a, "SWC"[a-1])])
        winner = 2 if dealer == 1 else 1
        d = [-1000, 0, 0, 0]
        d[winner] = 1000
        events.extend([draw(0, tile), discard(0, tile),
                       dict(type="hora", actor=winner, target=0, pai=tile, deltas=d),
                       dict(type="end_kyoku")])
        scores = [s+x for s, x in zip(scores, d)]
    events.append(dict(type="end_game"))
    r["final_scores"] = scores
    return r


class Contract(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        Path("scratch").mkdir(exist_ok=True)

    def test_044_both_formats_read_only(self):
        for fmt, hands in (("east_only", 5), ("hanchan", 9)):
            r = converted(fmt)
            before = copy.deepcopy(r)
            self.assertIsNone(schema.validate(r))
            self.assertEqual(r, before)
            row = schema.inspect_record(r)
            self.assertEqual((row["hands"], row["decisions"]), (hands, hands*3))

    def test_small_and_annotations(self):
        r = small()
        r["annotations"] = [dict(seq=3, kind="decision", text="模拟选择", akagi=None,
                                 actual="打赤五万", codex="切北")]
        schema.validate(r)
        for key, value in (("seq", True), ("seq", 0), ("seq", 1000), ("text", ""),
                           ("akagi", []), ("actual", "C:\\private"), ("kind", "ai"), ("uid", 1)):
            bad = copy.deepcopy(r)
            bad["annotations"][0][key] = value
            self.assertRaises(ValueError, schema.validate, bad)

    def test_container(self):
        for key, value in (("schema_version", True), ("synthetic", 1), ("match_id", "A"),
                           ("match_id", "a"*65), ("title", "hi"), ("title", "昵称：某某"),
                           ("theme", "unknown"), ("format", "hanchan"), ("events", []),
                           ("annotations", {}), ("final_scores", [25000]*4), ("wall", [])):
            with self.subTest(key=key):
                self.assertRaises(ValueError, schema.validate, dict(small(), **{key: value}))
        for v in (None, [], {}, 5):
            self.assertRaises(ValueError, schema.validate, v)

    def test_events(self):
        for i, key, value in (
                (0, "id", False), (0, "id", 1), (1, "kyoku", 3), (1, "honba", 1),
                (1, "scores", [26000, 24000, 25000, 25000]), (1, "kyotaku", 1),
                (1, "dora_marker", "5mr"), (2, "pai", "?"), (2, "actor", 4),
                (2, "pai", "0m"), (2, "pai", []), (2, "type", []), (2, "seq", 3),
                (3, "tsumogiri", 1), (3, "tsumogiri", False), (3, "pai", "5m"),
                (4, "pai", "5p"), (4, "target", 1), (4, "actor", False),
                (4, "deltas", [-1000, 2000, 0, 0]), (4, "deltas", [-900, 1000, -100, 0]),
                (6, "scores", [25000]*4), (7, "pai", "1p"), (7, "actor", 2),
                (-1, "names", [])):
            with self.subTest(i=i, key=key, value=value):
                r = small()
                r["events"][i][key] = value
                self.assertRaises(ValueError, schema.validate, r)

    def test_hands_and_boundaries(self):
        for seat, tile in ((0, "?"), (0, "1z"), (1, "1m"), (2, None)):
            r = small()
            r["events"][1]["tehais"][seat][0] = tile
            self.assertRaises(ValueError, schema.validate, r)
        for i in range(7):
            r = small()
            del r["events"][i]
            self.assertRaises(ValueError, schema.validate, r)
        r = small()
        r["events"][1]["tehais"][0][:5] = ["1p"]*5
        self.assertRaises(ValueError, schema.validate, r)

    def test_reach_pot_once(self):
        r = small()
        ev = r["events"]
        ev[1]["tehais"][0] = "1m 2m 3m 4m 5m 6m 3p 4p 5p 6s 7s 8s P".split()
        ev.insert(3, dict(type="reach", actor=0))
        schema.validate(r)  # ron on declaration discard, no stick paid
        ev.insert(5, dict(type="reach_accepted", actor=0))
        ev[6:6] = [draw(1), discard(1, "S"), draw(2), discard(2, "W"),
                   draw(3), discard(3, "N"), draw(0, "C"), discard(0, "C")]
        ev[14]["pai"] = "C"
        ev[14]["deltas"][1] += 1000
        for e in ev[7:] + [dict(scores=r["final_scores"])]:
            if "scores" in e:
                e["scores"][0] -= 1000
                e["scores"][1] += 1000
        schema.validate(r)
        ev[5].update(deltas=[-1000, 0, 0, 0], scores=[24000, 25000, 25000, 25000])
        ev[14]["scores"] = ev[16]["scores"].copy()
        ev[14]["deltas"][1] -= 1000
        before = copy.deepcopy(r)
        schema.validate(r)
        self.assertEqual(r, before)
        ev[14]["deltas"][1] += 2000
        self.assertRaises(ValueError, schema.validate, r)

    def test_call_and_kan(self):
        for kind, used, tile in (("chi", ["2m", "3m"], "4m"), ("pon", ["P", "P"], "P")):
            r = small()
            ev = r["events"]
            ev[3] = discard(0, "E", False)
            ev[4]["pai"] = "E"
            ev[3:3] = [discard(0, "5mr"), draw(1), discard(1, "C"), draw(2), discard(2, "W"),
                       draw(3), discard(3, tile), dict(type=kind, actor=0, target=3,
                                                       pai=tile, consumed=used)]
            self.assertEqual(schema.inspect_record(r)["decisions"], 5)
            ev[10]["consumed"] = ["9p", "9p"]
            self.assertRaises(ValueError, schema.validate, r)
        r = small()
        ev = r["events"]
        ev[1]["tehais"][0][:3] = ["1m"]*3
        ev[2:2] = [draw(0, "1m"), dict(type="ankan", actor=0, consumed=["1m"]*4),
                   dict(type="dora", dora_marker="5sr")]
        schema.validate(r)
        ev.insert(5, ev[4])
        self.assertRaises(ValueError, schema.validate, r)

    def test_twenty_distinct_index(self):
        with tempfile.TemporaryDirectory(dir="scratch") as folder:
            root = Path(folder)
            for i, tile in enumerate("1m 2m 3m 4m 5m 6m 7m 8m 9m 5mr".split()):
                for offset, fmt in ((1, "east_only"), (11, "hanchan")):
                    mid = f"case-{i+offset:02d}"
                    data = dict(small(fmt, tile), match_id=mid)
                    (root / (mid+".json")).write_text(json.dumps(data), encoding="utf8")
            cmd = [sys.executable, "-B", str(HERE / "schema.py"), folder]
            rows = json.loads(subprocess.check_output(cmd))
            self.assertEqual(len(rows), 20)
            self.assertEqual(sum(row["hands"] for row in rows), 120)
            self.assertEqual(rows[0], dict(match_id="case-01", hands=4, format="east_only",
                                           events=34, decisions=4))
            (root / "z.json").write_text(json.dumps(dict(small(), match_id="z")))
            self.assertRaisesRegex(ValueError, "duplicate events", schema.index_directory, root)
            (root / "z.json").write_text(json.dumps(dict(small(), match_id="case-01")))
            self.assertRaisesRegex(ValueError, "duplicate match_id", schema.index_directory, root)
            failed = subprocess.run(cmd, capture_output=True)
            self.assertNotEqual(failed.returncode, 0)
            self.assertFalse(failed.stdout)

    def test_extra_settlement_and_round(self):
        r = small()
        ev = r["events"]
        ev.insert(5, dict(type="hora", actor=2, target=0, deltas=[-2000, 0, 2000, 0]))
        for e in ev[6:] + [dict(scores=r["final_scores"])]:
            if "scores" in e:
                e["scores"][0] -= 2000
                e["scores"][2] += 2000
        schema.validate(r)
        ev[5].update(actor=1, deltas=[-2000, 2000, 0, 0])
        self.assertRaisesRegex(ValueError, "winner", schema.validate, r)
        r = converted()
        last = next(e for e in reversed(r["events"]) if e["type"] == "start_kyoku")
        last["honba"] = 0
        self.assertRaisesRegex(ValueError, "round", schema.validate, r)

    def test_exhaustive_draw(self):
        r = small()
        ev = r["events"]
        start = max(i for i, e in enumerate(ev) if e["type"] == "start_kyoku")
        turns = []
        pool = [t for t in "ESWNPFC" for _ in range(4)]
        pool.extend(str(i)+s for s in "mps" for i in range(1, 10) for _ in range(3))
        for t in [*ev[start]["tehais"][0], ev[start]["dora_marker"]]:
            pool.remove(t)
        for i, t in enumerate(pool[:70]):
            a = (3+i) % 4
            turns.extend([draw(a, "?" if a else t), discard(a, t)])
        ev[start+1:-2] = turns + [dict(type="ryukyoku", deltas=[0]*4)]
        r["final_scores"] = ev[start]["scores"].copy()
        schema.validate(r)
        ev.insert(-3, draw(1))
        self.assertRaisesRegex(ValueError, "draw order", schema.validate, r)

    def test_early_draw_and_own_win(self):
        r = small()
        ev = r["events"]
        ev[4] = dict(type="ryukyoku", deltas=[0]*4)
        self.assertRaisesRegex(ValueError, "early draw", schema.validate, r)
        r = small()
        ev = r["events"]
        ev[-5:-2] = [draw(0, "P"), dict(type="hora", actor=0, target=0, pai="P",
                                        deltas=[1100, -300, -300, -500])]
        last = next(e for e in reversed(ev) if e["type"] == "start_kyoku")
        r["final_scores"] = [s+d for s, d in zip(last["scores"], ev[-3]["deltas"])]
        self.assertRaisesRegex(ValueError, "own tsumo", schema.validate, r)
        last["tehais"][0] = "1m 2m 3m 4m 5m 6m 3p 4p 5p 6s 7s 8s P".split()
        schema.validate(r)

    def test_transport(self):
        with tempfile.TemporaryDirectory(dir="scratch") as folder:
            path = Path(folder) / "wrong.json"
            self.assertRaises(ValueError, schema.index_directory, folder)
            raw = json.dumps(small()).encode()
            for bad in (b"\xef\xbb\xbf"+raw, b"\xff", raw.replace(b'"id":', b'"id":0,"id":'),
                        b'{"synthetic":true,'+raw[1:]):
                path.write_bytes(bad)
                self.assertRaises(ValueError, schema.load_record, path)
            path.write_bytes(raw)
            self.assertRaisesRegex(ValueError, "filename", schema.index_directory, folder)
