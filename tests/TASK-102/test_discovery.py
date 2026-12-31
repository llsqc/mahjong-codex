import json
from pathlib import Path
import stat
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch

from src.web.discovery import Candidate, Discovery
from src.web.guard import Guard
from src.web.tail import Tail


def event(kind, stamp=1, **fields):
    return (json.dumps(dict(kind="mjai_event", ts_ms=stamp,
                            event=dict(type=kind, **fields))) + "\n").encode()


START = event("start_game", id=1)
DRAW = event("tsumo", 2, actor=1, pai="3m")


class DiscoveryTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parent)
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / "\u5408\u6210" / "logs"
        self.root.mkdir(parents=True)
        self.stream = Discovery(str(self.root))
        self.addCleanup(self.stream.close)

    def make(self, name="table", data=START):
        path = self.root / name / "inspector.jsonl"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return path

    def connected(self, data=START):
        path = self.make(data=data)
        choice, = self.stream.scan()
        self.assertTrue(self.stream.connect(choice))
        self.assertEqual(self.stream.status, "connected")
        return path

    def lost(self, epoch=2):
        rows = self.stream.poll(now=3)
        self.assertEqual(rows, [dict(kind="reset", epoch=epoch, seq=1, seen=3,
                                     live=False, data={"reason": "disconnected"})])
        self.assertEqual(self.stream.status, "disconnected")
        self.assertEqual(self.stream.poll(now=4), [])
        self.assertEqual(self.stream.scan(), ())
        return rows[0]

    def test_no_implicit_selection_or_content_probe(self):
        self.assertEqual(self.stream.scan(), ())
        self.assertEqual(self.stream.status, "empty")
        a = self.make("alpha")
        with patch.object(Path, "open", side_effect=AssertionError):
            first, = self.stream.scan()
            self.assertEqual(self.stream.poll(now=0), [])
            self.assertEqual(self.stream.status, "select")
        b = self.make("beta", event("start_game", id=3))
        with patch.object(Path, "open", side_effect=AssertionError):
            left, right = self.stream.scan()
            self.assertEqual(self.stream.local_name(right), "beta")
            self.assertNotIn("beta", repr(right))
            self.assertEqual(self.stream.poll(now=1), [])
            for fake in (first, b, "../alpha", None, 2,
                         Candidate(right.number, right.modified_ns, right.size),
                         Discovery(self.root).scan()[1]):
                self.assertFalse(self.stream.connect(fake))
        self.assertTrue(self.stream.connect(right))
        self.assertFalse(self.stream.connect(left))
        self.assertEqual(self.stream.scan(), ())
        row, = self.stream.poll(now=2)
        self.assertEqual(row["data"]["event"]["id"], 3)
        self.assertFalse(row["live"])
        self.assertEqual(a.read_bytes(), START)
        self.assertEqual(b.read_bytes(), event("start_game", id=3))

    def test_bad_roots_rejected_before_io(self):
        with patch.object(Path, "lstat", side_effect=AssertionError):
            for bad in (None, "logs", self.root / ".." / "logs", self.root.parent,
                        self.root / "sEnSiTiVe" / "logs", self.root / "USER DATA" / "logs",
                        self.root / "profile." / "logs", self.root / "x~1" / "logs",
                        self.root / "foo:bar" / "logs", r"\\host\share\logs"):
                stream = Discovery(bad)
                self.assertEqual(stream.scan(), ())
                self.assertEqual(stream.status, "unavailable")

    def test_unknown_and_sensitive_entries(self):
        for name in ("SENSITIVE", "Browser", "ebwebview", "Network", "Cookies"):
            (self.root / name).mkdir()
        (self.root / "inspector.jsonl").touch()
        self.make("outer/nested")
        (self.root / "outer" / "other.jsonl").touch()
        original = Path.lstat

        def check(path):
            self.assertFalse({"SENSITIVE", "Browser", "ebwebview", "Network",
                              "Cookies", "nested", "other.jsonl"}.intersection(path.parts))
            return original(path)

        with patch.object(Path, "lstat", check):
            self.assertEqual(self.stream.scan(), ())
            self.assertEqual(self.stream.status, "empty")

    def test_hardlinks(self):
        path = self.make()
        alias = self.root / "alias"
        alias.hardlink_to(path)
        self.assertEqual(self.stream.scan(), ())
        alias.unlink()
        self.connected()
        alias.hardlink_to(path)
        self.lost()

    def test_reparse_points_at_each_level(self):
        file = self.make()
        original = Path.lstat

        def check(path):
            if path == blocked:
                return SimpleNamespace(st_mode=stat.S_IFREG if path == file else stat.S_IFDIR,
                                       st_ino=1, st_nlink=1,
                                       st_file_attributes=stat.FILE_ATTRIBUTE_REPARSE_POINT)
            if blocked in path.parents:
                self.fail("descended through reparse point")
            return original(path)

        for blocked in (self.root.parent, self.root, file.parent, file):
            with patch.object(Path, "lstat", check):
                self.assertEqual(self.stream.scan(), ())

    def test_real_directory_link(self):
        target = self.root.parent / "outside"
        target.mkdir()
        (target / "inspector.jsonl").touch()
        link = self.root / "redirect"
        try:
            link.symlink_to(target, target_is_directory=True)
        except OSError:
            self.skipTest("symlink creation unavailable")
        with patch.object(Path, "open", side_effect=AssertionError):
            self.assertEqual(self.stream.scan(), ())

    def test_stale_before_connect(self):
        path = self.make()
        choice, = self.stream.scan()
        path.rename(path.with_suffix(".old"))
        self.make()
        with patch.object(Path, "open", side_effect=AssertionError):
            self.assertFalse(self.stream.connect(choice))
        self.assertEqual(self.stream.status, "stale")
        self.assertFalse(self.stream.connect(choice))
        self.assertTrue(self.stream.connect(self.stream.scan()[0]))

    def test_no_follow_replacement_or_switch_to_other_table(self):
        path = self.connected(START + DRAW[:10])
        self.stream.poll(now=0)
        path.rename(path.with_suffix(".old"))
        self.make(data=DRAW[10:] + START)
        self.make("alternate")
        with patch.object(Path, "open", side_effect=AssertionError):
            self.lost()

    def test_replaced_during_poll_discards_batch(self):
        path = self.connected()
        original = Tail.poll

        def replace(tail, *, now):
            rows = original(tail, now=now)
            path.rename(path.with_suffix(".old"))
            self.make()
            return rows

        with patch.object(Tail, "poll", replace):
            self.lost()

    def test_truncate_regrow_and_prior_invalid_epoch(self):
        path = self.connected(b"bad\n" + START)
        reset, start = self.stream.poll(now=1)
        self.assertEqual(reset["data"]["reason"], "invalid")
        self.assertEqual(start["epoch"], 2)
        path.write_bytes(START + DRAW)
        self.lost(3)

    def test_unreadable_and_close(self):
        self.connected()
        with patch.object(Path, "open", side_effect=PermissionError("private")):
            self.lost()
        self.stream.close()
        self.stream.close()
        self.assertEqual(self.stream.status, "closed")
        self.assertEqual(self.stream.poll(now=5), [])

    def test_game_and_stream_isolation(self):
        path = self.connected()
        guard = Guard()
        start, = self.stream.poll(now=0)
        self.assertFalse(guard.feed(start, now=0)["allow"])
        with path.open("ab") as out:
            out.write(event("end_game", 3) + DRAW + event("start_game", 4, id=2) + DRAW)
        rows = self.stream.poll(now=1)
        self.assertTrue(all(row["live"] for row in rows))
        self.assertEqual([guard.feed(row, now=1)["reason"] for row in rows],
                         ["boundary", "unsynced", "boundary", "missing_hand"])
        self.assertEqual(rows[-1]["data"]["event"]["pai"], "?")
        path.unlink()
        self.assertEqual(guard.feed(self.lost(), now=3)["op"], "reset")
        self.make(data=DRAW)
        fresh = Discovery(self.root)
        self.addCleanup(fresh.close)
        self.assertTrue(fresh.connect(fresh.scan()[0]))
        row, = fresh.poll(now=5)
        self.assertFalse(row["live"])
        self.assertEqual(row["data"]["event"]["pai"], "?")
        self.assertEqual(Guard().feed(row, now=5)["reason"], "unsynced")

    def test_denied_on_connect(self):
        self.make()
        choice, = self.stream.scan()
        with patch.object(Path, "open", side_effect=PermissionError("private")):
            self.assertFalse(self.stream.connect(choice))
        self.assertEqual(self.stream.status, "stale")
        self.assertEqual(self.stream.poll(now=1), [])

    def test_file_symlink_after_selection(self):
        path = self.connected()
        target = path.with_name("alternate")
        path.rename(target)
        try:
            path.symlink_to(target)
        except OSError:
            self.skipTest("symlink creation unavailable")
        with patch.object(Path, "open", side_effect=AssertionError):
            self.lost()

    def test_only_selected_file_opened_read_only(self):
        self.make("other")
        path = self.make("table")
        original = Path.open
        opened = []

        def check(file, mode, **kwargs):
            opened.append((file, mode))
            return original(file, mode, **kwargs)

        with patch.object(Path, "open", check):
            _, choice = self.stream.scan()
            self.assertTrue(self.stream.connect(choice))
            self.assertEqual(len(self.stream.poll(now=1)), 1)
        self.assertEqual(set(opened), {(path, "rb")})
