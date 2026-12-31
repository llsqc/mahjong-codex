import io
import json
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest.mock import patch

from src.manual import main
from src.manual.snapshot import snapshot


HAND = "12340m123p123s77z"
BASE = ("--hand", HAND, "--draw", "1z")
EXTRA = ("--rivers", "-/1z 6m@2/-/-", "--melds", "2:pon:1:6m:66m",
         "--dora", "3m", "--scores", "25000,24000,?,26000",
         "--round", "S2,1,0,3", "--riichi", "1,0,?")


def invoke(*args, lines=""):
    out, err = io.StringIO(), io.StringIO()
    with redirect_stdout(out), redirect_stderr(err), patch("sys.stdin", io.StringIO(lines)):
        code = main(list(args))
    return code, out.getvalue(), err.getvalue()


class Practice(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(dir=Path(__file__).parent)
        self.addCleanup(temp.cleanup)
        self.file = Path(temp.name) / "手动 牌局.json"

    def accepted(self, *args, **kwargs):
        code, out, err = invoke(*args, **kwargs)
        self.assertEqual((code, err), (0, ""))
        return out

    def rejected(self, *args):
        code, out, err = invoke(*args)
        self.assertEqual((code, out), (2, ""))
        self.assertIn("输入错误", err)
        return err

    def test_called_once_and_risk_by_seat(self):
        out = self.accepted(*BASE, *EXTRA)
        self.assertIn("3m×2 6m×1", out)
        self.assertIn("1z 摸切 ｜ 0 向听 ｜ 进张 2 种 3 张 ｜ 下家 现物 ｜ 对家 中 ｜ 上家 未知", out)
        self.assertIn("1m 手切 ｜ 1 向听", out)
        self.assertIn("下家 高", out)
        state = snapshot(dict(zip((BASE + EXTRA)[::2], (BASE + EXTRA)[1::2])), "manual")
        self.assertEqual(state.scores, (25000, 24000, None, 26000))
        self.assertEqual((state.round_wind, state.round_number, state.honba,
                          state.sticks, state.dealer), ("S", 2, 1, 0, 3))

    def test_unknown_and_red_identity(self):
        out = self.accepted("--hand", "123456m123p123s7z", "--draw", "0m")
        self.assertIn("下家 未知 ｜ 对家 未知 ｜ 上家 未知", out)
        self.assertIn("5m 手切", out)
        self.assertIn("0m 摸切", out)
        self.assertNotIn("现物", out)

    def test_invalid_before_save(self):
        for args in (
            ("--rivers", "-/555m/-/-", "--dora", "5m"),
            ("--rivers", "-/0p@2/-/-", "--melds", "2:pon:1:5p:55p"),
            ("--rivers", "-/6m@2/-/-"),
            ("--melds", "1:chi:3:1m:23m"),
            ("--melds", "2:pon:1:6m:66m", "--riichi", "?,1,0"),
            ("--melds", "0:ankan:9999p"),
            ("--scores", "1,2,3"), ("--round", "S5"), ("--round", "E1,0,-1,3"),
            ("--riichi", "1,2,0"), ("--dora", "123456p"),
        ):
            with self.subTest(args=args):
                self.rejected(*BASE, *args, "--save", str(self.file))
                self.assertFalse(self.file.exists())

    def test_kan_and_chi(self):
        out = self.accepted(*BASE, "--rivers", "-/0p@3/-/-",
                            "--melds", "3:kakan:1:5p:055p;1:chi:0:7m:89m;2:ankan:9999s")
        self.assertIn("建议打", out)
        self.accepted(*BASE, "--melds", "1:daiminkan:2:9p:999p")

    def test_roundtrip_and_no_overwrite(self):
        name = str(self.file)
        expected = self.accepted(*BASE, *EXTRA)
        self.assertIn("已保存", self.accepted(*BASE, *EXTRA, "--save", name))
        self.rejected(*BASE, "--save", name)
        self.rejected("--load", name, "--draw", "2z")
        self.assertNotIn(name, self.file.read_text(encoding="utf8"))
        self.assertEqual(self.accepted("--load", name), expected)

    def test_interactive_save_load(self):
        lines = ["a", "2", HAND, "1z", *EXTRA[1::2], str(self.file), "l", str(self.file), "q"]
        out = self.accepted(lines="\n".join(lines))
        self.assertEqual(out.count("3m×2 6m×1"), 2)
        self.assertEqual(out.count("【本地算法 · 半庄战】"), 2)

    def test_corruption(self):
        name = str(self.file)
        self.rejected("--load", name)
        for data in (b"\xff", b"{", b"[]", b" " * 16385, b'{"manual-v1":{},"manual-v1":{}}',
                     b'{"manual-v1":{"--hand":[]}}', b'{"manual-v1":{"--save":"x"}}',
                     json.dumps({"manual-v1": {"--hand": HAND, "--draw": "8z"}}).encode()):
            self.file.write_bytes(data)
            self.rejected("--load", name)

    def test_explicit_local_only(self):
        with patch("pathlib.Path.open") as op, patch("pathlib.Path.is_file") as check:
            self.accepted(*BASE)
            for name in ("", "//server/share/file.json", "https://example.invalid", "file:stream"):
                self.rejected(*BASE, "--save", name)
                self.rejected("--load", name)
            self.rejected(*BASE, "--save", "--help")
            op.assert_not_called()
            check.assert_not_called()
