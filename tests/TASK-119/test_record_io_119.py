import copy
import json
from pathlib import Path
import tempfile
import stat
from types import SimpleNamespace
import unittest

import record_io as io
from src.replay.simulation.scenarios import scenario


def sample(n=1):
    fmt = "east_only" if n % 2 else "hanchan"
    events = list(scenario(fmt))
    events[0]["id"] = 0
    # Vary a visible indicator, leaving the supplied 044 settlement unchanged.
    events[1]["dora_marker"] = sorted(io.TILES)[(n - 1) // 2]
    final = [25000] * 4
    for event in events:
        if "deltas" in event:
            final = [s + d for s, d in zip(final, event["deltas"])]
    return dict(schema_version=1, synthetic=True, match_id=f"sample-{n:02}",
                format=fmt, title="合成回放", theme="ordinary", events=events,
                final_scores=final, annotations=[dict(seq=3, kind="highlight", text="首次摸牌")])


class RecordIO(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parent)
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.record = sample()

    def reject(self, record):
        with self.assertRaises(ValueError):
            io.export_record(self.root, record)
        with self.assertRaises(ValueError):
            io.loads(json.dumps(record).encode())
        self.assertEqual([], list(self.root.iterdir()))

    def test_twenty_complete_roundtrips(self):
        batch = []
        for n in range(1, 21):
            r = sample(n)
            path = io.export_record(self.root, r)
            self.assertEqual(path.name, r["match_id"] + ".json")
            self.assertTrue(path.read_bytes().startswith(b"{"))
            self.assertIn("合成回放".encode(), path.read_bytes())
            result = io.import_record(self.root, r["match_id"])
            self.assertEqual(result, r)
            self.assertEqual(io.dumps(result), path.read_bytes())
            self.assertEqual(sum(e["type"] == "start_kyoku" for e in result["events"]),
                             5 if n % 2 else 9)
            batch.append(result)
        self.assertEqual(io.deduplicate(batch + batch), batch)

    def test_fingerprint_metadata_and_order(self):
        r = self.record
        clone = dict(reversed(list(r.items())))
        clone.update(match_id="renamed", title="新标题", theme="special", annotations=[])
        key = io.fingerprint(r)
        self.assertRegex(key, "^[a-f0-9]{64}$")
        self.assertEqual(io.fingerprint(clone), key)
        self.assertEqual(io.deduplicate([r, clone]), [r])
        changed = copy.deepcopy(clone)
        changed["events"][1]["tehais"][0].reverse()
        self.assertNotEqual(io.fingerprint(changed), key)
        with self.assertRaises(ValueError):
            io.deduplicate([r, clone, changed])

    def test_keys_at_each_level(self):
        for loc in ((), ("events", 0), ("events", 1), ("events", 2), ("annotations", 0)):
            for key in ("uid", "nickname", "wall", "account", "extra", "path"):
                r = sample()
                target = r if not loc else r[loc[0]][loc[1]]
                target[key] = "虚构"
                self.reject(r)
        for field in self.record:
            r = sample()
            del r[field]
            self.reject(r)

    def test_private_strings(self):
        for text in ("昵称甲", "账号１２３", "联系我", "模拟a@b", "合成Ｃ：＼目录", "选择../牌",
                     "合成https://invalid", "模拟12345678", "合成\u200b记录", "姓名某某",
                     "测试\ud800", " ", "A", "字" * 257):
            self.reject(dict(self.record, title=text))
            for field in ("text", "actual", "akagi", "codex"):
                r = sample()
                r["annotations"][0][field] = text
                self.reject(r)

    def test_annotation_actions_and_bounds(self):
        r = self.record
        note = r["annotations"][0]
        note.update(kind="decision", akagi="打五万", codex=None, actual="切5mr")
        self.assertEqual(io.loads(io.dumps(r)), r)
        for key, val in (("seq", True), ("seq", 0), ("seq", len(r["events"]) + 1),
                         ("kind", "other"), ("text", None), ("actual", {})):
            self.reject(dict(r, annotations=[dict(note, **{key: val})]))

    def test_seat_projection(self):
        for seat in (1, 2, 3):
            for field in ("tehais", "pai"):
                r = sample()
                if field == "tehais":
                    r["events"][1][field][seat][2] = "E"
                else:
                    next(e for e in r["events"] if e["type"] == "tsumo"
                         and e["actor"] == seat)["pai"] = "1p"
                self.reject(r)
        for i, key, val in [(0, "id", False), (1, "oya", 4), (1, "dora_marker", "0p"),
                            (2, "pai", "?"), (2, "actor", False), (3, "tsumogiri", 1),
                            (3, "pai", "1z"), (1, "scores", [25000.0] * 4)]:
            r = sample()
            r["events"][i][key] = val
            self.reject(r)

    def test_event_vocabulary(self):
        for kind, tiles in (("chi", ["3m", "4m"]), ("pon", ["5m"] * 2),
                            ("daiminkan", ["5m"] * 3), ("kakan", ["5m"] * 3),
                            ("ankan", ["5m"] * 3 + ["5mr"])):
            e = dict(type=kind, actor=1, consumed=tiles)
            if kind != "ankan":
                e.update(pai="5mr")
            if kind not in ("ankan", "kakan"):
                e.update(target=0)
            self.assertEqual(io._event(e), kind)
            with self.assertRaises(ValueError):
                io._event(dict(e, consumed=["?"] * len(tiles)))
        for e in (dict(type="dora", dora_marker="5pr"), dict(type="reach", actor=0),
                  dict(type="ryukyoku", deltas=[0] * 4)):
            self.assertEqual(io._event(e), e["type"])

    def test_settlement_and_sticks(self):
        r = self.record
        events = r["events"]
        events.insert(3, dict(type="reach", actor=0))
        events.insert(5, dict(type="reach_accepted", actor=0))
        first = next(e for e in events if e["type"] == "hora")
        first["deltas"][0] += 1000
        self.assertEqual(io.loads(io.dumps(r)), r)
        first["deltas"][0] -= 1000
        self.reject(r)

    def test_invalid_boundaries(self):
        r = self.record
        for key, value in (("synthetic", 1), ("schema_version", True), ("theme", "unknown"),
                           ("format", "partial"), ("final_scores", [25000] * 4),
                           ("events", r["events"][:-1]), ("events", r["events"][1:]),
                           ("events", r["events"][:5] + r["events"][-2:])):
            self.reject(dict(r, **{key: value}))

    def test_wire_errors(self):
        raw = io.dumps(self.record)
        for data in (b"\xef\xbb\xbf" + raw, raw.decode().encode("utf-16"), raw + b"\xff",
                     raw + raw, raw.replace(b'"id":0', b'"id":0,"\\u0069d":0'),
                     raw.replace(b'"synthetic":true', b'"synthetic":true,"synthetic":true'),
                     raw.replace(b'"id":0', b'"id":NaN'), b"[" * 2000 + b"]" * 2000,
                     b" " * io.MAX_BYTES + raw):
            with self.assertRaises(ValueError):
                io.loads(data)
        path = self.root / "sample-01.json"
        path.write_bytes(raw.ljust(io.MAX_BYTES + 1))
        with self.assertRaises(ValueError):
            io.import_record(self.root, "sample-01")
        path.unlink()
        self.reject(dict(self.record, annotations=[dict(seq=3, kind="fault", text="牌"*256)] * 3000))

    def test_filename_isolation(self):
        for name in ("", "X", "a"*65, "../a", "..\\a", "a.json", "con", "nul", "aux",
                     "c:foo", "//host/share", "/abs", "a:b", "uid-123", "account-abc", "12345678901", "a\x00", "a\n", "中文"):
            with self.assertRaises(ValueError):
                io.import_record(self.root, name)
            self.reject(dict(self.record, match_id=name))
        for base in (Path("."), self.root / ".."):
            with self.assertRaises(ValueError):
                io.export_record(base, self.record)

    def test_reparse_and_unc_rejected_before_open(self):
        with self.assertRaises(ValueError):
            io._plain(SimpleNamespace(st_file_attributes=stat.FILE_ATTRIBUTE_REPARSE_POINT,
                                      st_mode=stat.S_IFDIR))
        with self.assertRaises(ValueError):
            io.import_record(Path(r"\\example.invalid\share\folder"), "demo")

    def test_links_conflicts_and_mismatch(self):
        path = io.export_record(self.root, self.record)
        with self.assertRaises(FileExistsError):
            io.export_record(self.root, self.record)
        alias = self.root / "alias.json"
        alias.hardlink_to(path)
        with self.assertRaises(ValueError):
            io.import_record(self.root, "sample-01")
        alias.unlink()
        alias.write_bytes(path.read_bytes())
        with self.assertRaises(ValueError):
            io.import_record(self.root, "alias")
        (self.root / "folder.json").mkdir()
        with self.assertRaises(ValueError):
            io.import_record(self.root, "folder")
