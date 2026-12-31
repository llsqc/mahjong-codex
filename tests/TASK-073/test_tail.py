import json
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

from src.web.tail import Tail
from src.web import tail


def line(**fields):
    return (json.dumps(dict(ts_ms=100, **fields), ensure_ascii=False) + "\n").encode()


def event(kind, **fields):
    return line(kind="mjai_event", event=dict(type=kind, **fields))


START = event("start_game", id=2, names=["甲", "乙", "丙", "丁"], uuid="secret")
DRAW = dict(type="tsumo", actor=2, pai="5mr")
DISCARD = dict(type="dahai", actor=2, pai="5mr", tsumogiri=True)
BOT = line(kind="bot_reaction", actor_id=2, trigger=DRAW, action=DISCARD, meta="secret")


class TailTests(unittest.TestCase):
    def setUp(self):
        Path("scratch").mkdir(exist_ok=True)
        temp = tempfile.TemporaryDirectory(dir="scratch")
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.path = self.root / "logs" / "session" / "inspector.jsonl"
        self.path.parent.mkdir(parents=True)
        self.path.touch()

    def append(self, data):
        with self.path.open("ab") as file:
            file.write(data)

    def test_history_boundary(self):
        self.append(START + BOT + BOT[:-2])
        source = Tail(self.path)
        self.append(BOT[-2:] + BOT)
        rows = source.poll(now=12.5)
        self.assertEqual([r["live"] for r in rows], [False, False, False, True])
        self.assertEqual(rows[0], dict(kind="mjai_event", epoch=1, seq=1, seen=12.5,
                                      live=False, data=dict(kind="mjai_event", ts_ms=100,
                                                            event=dict(type="start_game", id=2))))
        self.assertEqual(rows[-1]["data"], dict(kind="bot_reaction", actor_id=2,
                                                trigger=DRAW, action=DISCARD, ts_ms=100))
        self.assertEqual([r["seq"] for r in rows], [1, 2, 3, 4])
        self.assertEqual(source.poll(now=13), [])
        self.assertEqual(self.path.read_bytes(), START + BOT * 3)

    def test_bytes_crlf_and_ignored(self):
        source = Tail(self.path)
        self.append(line(kind="other", token="secret"))
        for byte in START[:-1] + b"\r":
            self.append(bytes([byte]))
            self.assertEqual(source.poll(now=1), [])
        self.append(b"\n" + line(kind="other") + event("end_game"))
        rows = source.poll(now=2)
        self.assertEqual([(r["seq"], r["live"]) for r in rows], [(1, True), (2, True)])

    def test_hidden(self):
        source = Tail(self.path)
        opening = event("start_kyoku", bakaze="E", kyoku=1, honba=0, kyotaku=0,
                        scores=[25000]*4, oya=0, dora_marker="C",
                        tehais=[["9p"]*13, ["9p"]*13, ["3s"]*13, ["9p"]*13])
        trigger = dict(type="tsumo", actor=1, pai="9p", meta="secret")
        self.append(opening + START + opening + event("tsumo", actor=1, pai="9p")
                    + line(kind="bot_reaction", actor_id=2, trigger=trigger, reaction_ms=2.5,
                           action=dict(type="none", account="secret"), token="secret")
                    + event("end_game") + opening)
        rows = source.poll(now=0)
        self.assertNotIn("secret", repr(rows))
        self.assertNotIn("9p", repr(rows))
        self.assertEqual(rows[2]["data"]["event"]["tehais"][2], ["3s"]*13)
        for i in (0, 6):
            self.assertEqual(rows[i]["data"]["event"]["tehais"], [["?"]*13]*4)
        self.assertEqual(rows[4]["data"]["trigger"]["pai"], "?")
        self.assertEqual(rows[4]["data"]["reaction_ms"], 2.5)

    def test_corrupt(self):
        source = Tail(self.path)
        bad = [b'{"kind":"other","meta":{"a":0,"\\u0061":1}}', b'\xff', b'{',
               b'null', b'{"kind":"other","x":NaN}', b'['*1500+b']'*1500,
               event("start_game", id=True).strip(), event("unknown").strip(),
               event("dahai", actor=0, pai="secret", tsumogiri=True).strip(),
               event("start_game", id=1, names=["a"]*3).strip(), b'']
        for i, data in enumerate(bad, 2):
            self.append(data + b"\n" + START)
            reset, start = source.poll(now=i)
            self.assertEqual(reset, dict(kind="reset", data=dict(reason="invalid"),
                                         seen=i, live=False, epoch=i, seq=1))
            self.assertEqual((start["epoch"], start["seq"]), (i, 2))

    def test_overlong_without_newline(self):
        source = Tail(self.path)
        self.append(b"x"*65536)
        self.assertEqual(source.poll(now=1), [])
        self.append(b"x"*200000)
        reset, = source.poll(now=2)
        self.assertEqual(reset["data"], {"reason": "oversize"})
        self.append(START + START)
        row, = source.poll(now=3)
        self.assertEqual((row["epoch"], row["seq"]), (2, 2))

    def test_replace_then_truncate_and_regrow(self):
        self.append(START + BOT[:-1])
        source = Tail(self.path)
        source.poll(now=0)
        other = self.root / "replacement"
        other.write_bytes(START + BOT)
        os.replace(other, self.path)
        reset, start, bot = source.poll(now=1)
        self.assertEqual(reset["data"], {"reason": "replaced"})
        self.assertFalse(start["live"] or bot["live"])
        self.path.write_bytes(BOT + START + BOT)
        reset, *rows = source.poll(now=2)
        self.assertEqual(reset["data"], {"reason": "truncated"})
        self.assertFalse(any(r["live"] for r in rows))
        self.path.write_bytes(b"")
        reset, = source.poll(now=3)
        self.assertEqual((reset["epoch"], reset["seq"]), (4, 1))
        self.append(START)
        self.assertTrue(source.poll(now=4)[0]["live"])

    def test_missing_and_close(self):
        self.path.unlink()
        source = Tail(self.path)
        self.assertEqual(source.poll(now=0)[0]["data"], {"reason": "unreadable"})
        self.assertEqual(source.poll(now=1), [])
        self.append(START + BOT)
        self.assertFalse(any(r["live"] for r in source.poll(now=2)))
        source.close()
        source.close()
        self.append(START)
        self.assertEqual(source.poll(now=3), [])

    def test_failure_after_read(self):
        source = Tail(self.path)
        self.append(START + BOT)
        with patch.object(tail, "_check", side_effect=[self.path.stat(), OSError("secret")]):
            reset, = source.poll(now=1)
        self.assertEqual(reset["data"], {"reason": "unreadable"})
        start, bot = source.poll(now=2)
        self.assertEqual((start["seq"], bot["seq"]), (2, 3))
        self.assertFalse(bot["live"])

    def test_paths(self):
        for path in (self.path.with_name("other.jsonl"), self.root / "inspector.jsonl",
                     self.root / "SeNsItIvE" / "logs" / "session" / self.path.name,
                     self.root / "User Data" / "logs" / "session" / self.path.name,
                     self.root / ".." / "logs" / "session" / self.path.name,
                     self.path.parent / "nested" / self.path.name):
            with self.subTest(path=path), self.assertRaisesRegex(ValueError, "^path$"):
                Tail(path)
        os.link(self.path, self.root / "link")
        with self.assertRaises(ValueError):
            Tail(self.path)

    def test_link_after_open(self):
        source = Tail(self.path)
        target = self.root / "elsewhere"
        self.path.rename(target)
        try:
            self.path.symlink_to(target.absolute())
        except OSError:
            os.link(target, self.path)
        self.assertEqual(source.poll(now=1)[0]["kind"], "reset")

    def test_public_events(self):
        source = Tail(self.path)
        events = [dict(type="chi", actor=1, target=0, pai="3m", consumed=["4m","5mr"]),
                  dict(type="ankan", actor=1, consumed=["C"]*4),
                  dict(type="kakan", actor=1, pai="C", consumed=["C"]*3),
                  dict(type="dora", dora_marker="F"), dict(type="reach", actor=1),
                  dict(type="reach_accepted", actor=1), dict(type="hora", actor=1, target=2),
                  dict(type="end_kyoku"), dict(type="ryukyoku", deltas=[0]*4)]
        self.append(b"".join(line(kind="mjai_event", event=dict(e, meta="secret")) for e in events))
        self.assertEqual([r["data"]["event"] for r in source.poll(now=1)], events)

    def test_foreign_action_and_seat_reset(self):
        source = Tail(self.path)
        foreign = line(kind="bot_reaction", actor_id=1, trigger=DRAW,
                       action=dict(DISCARD, actor=1))
        mismatch = line(kind="bot_reaction", actor_id=2, trigger=DRAW,
                        action=dict(DISCARD, actor=1))
        self.append(BOT + START + foreign + mismatch + b"bad\n" + BOT
                    + event("tsumo", actor=2, pai="5mr"))
        start, reset, draw = source.poll(now=0)
        self.assertEqual(start["seq"], 1)
        self.assertEqual(reset["kind"], "reset")
        self.assertEqual(draw["data"]["event"]["pai"], "?")

    def test_recovery_before_first_poll(self):
        self.path.unlink()
        source = Tail(self.path)
        self.append(START + BOT)
        reset, start, bot = source.poll(now=1)
        self.assertEqual(reset["data"], {"reason": "unreadable"})
        self.assertFalse(start["live"] or bot["live"])

    def test_long_batch_crossing_read_boundary(self):
        source = Tail(self.path)
        self.append(START + BOT * 1000)
        rows = source.poll(now=5)
        self.assertEqual([r["seq"] for r in rows], list(range(1, 1002)))
        self.assertTrue(all(r["live"] and r["epoch"] == 1 for r in rows))
        self.assertEqual(source.poll(now=6), [])

    def test_reparse_parent_before_open(self):
        from types import SimpleNamespace
        import stat

        original = Path.lstat

        def attributes(path):
            if path == self.path.absolute().parent:
                return SimpleNamespace(st_mode=stat.S_IFDIR,
                                       st_file_attributes=stat.FILE_ATTRIBUTE_REPARSE_POINT)
            return original(path)

        with patch.object(Path, "lstat", attributes), patch.object(Path, "open") as opened:
            with self.assertRaises(ValueError):
                Tail(self.path)
            opened.assert_not_called()
