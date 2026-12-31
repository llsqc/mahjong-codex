import io
import os
import subprocess
import sys
import unittest
from contextlib import redirect_stderr, redirect_stdout
from unittest.mock import patch

from src.manual import main

HAND = "12340m123p123s77z"


def run(*args, lines=""):
    out, err = io.StringIO(), io.StringIO()
    with redirect_stdout(out), redirect_stderr(err), patch("sys.stdin", io.StringIO(lines)):
        code = main(list(args))
    return code, out.getvalue(), err.getvalue()


class Manual(unittest.TestCase):
    def test_demo(self):
        code, out, err = run("--demo")
        self.assertEqual((code, err), (0, ""))
        for expected in ("本地算法", "东风战", "建议打 1z（摸切）", "0 向听",
                         "2 种", "未见上限 7 张", "3m×3 6m×4", "不判断攻守"):
            self.assertIn(expected, out)
        self.assertNotRegex(out.lower(), "codex|akagi")

    def test_help(self):
        code, out, err = run("--help")
        self.assertEqual((code, err), (0, ""))
        for token in ("--hand", "--draw", "--format", "0m/0p/0s", "半庄战"):
            self.assertIn(token, out)

    def test_red_identity(self):
        for hand, draw, mode in (("123456m123p123s7z", "0m", "手切"),
                                 ("123406m123p123s7z", "5m", "摸切")):
            code, out, err = run("--format", "hanchan", "--draw", draw, "--hand", hand)
            self.assertEqual((code, err), (0, ""))
            self.assertIn("半庄战", out)
            self.assertIn(f"建议打 5m（{mode}）", out)
            self.assertIn("7z×3", out)

    def test_invalid_tiles(self):
        for hand, draw, msg in (
            (HAND + "1z", "1z", "13 张"), ("12340m123p123s7z", "1z", "13 张"),
            (HAND, "12p", "1 张"), (HAND, "", "1 张"),
            ("0555m123p123s777z", "5m", "四张"),
            ("05555p123m123s77z", "1s", "四张"),
            (HAND, "8z", "牌码"), (HAND, "0z", "牌码"), (HAND + "!", "1s", "牌码"),
        ):
            with self.subTest(hand=hand, draw=draw):
                code, out, err = run("--hand", hand, "--draw", draw)
                self.assertEqual((code, out), (2, ""))
                self.assertIn(msg, err)

    def test_invalid_options(self):
        args = ["--hand", HAND, "--draw", "1z"]
        for case in (args[:2], args[:-1], args + ["--draw", "2z"],
                     args + ["--format", "unknown"], ["--demo", "--help"]):
            code, out, err = run(*case)
            self.assertEqual((code, out), (2, ""))
            self.assertIn("输入错误", err)

    def test_same_round_and_retry(self):
        round_input = "1\n1m 2m 3m 4m 0m 123p 123s 77z\n1z\n"
        code, out, err = run(lines=round_input * 2 +
                             "3\n2\n12m\n0555m123p123s777z\n5m\n9s\nq\n")
        self.assertEqual((code, err), (0, ""))
        self.assertEqual(out.count("输入错误"), 3)
        self.assertEqual(out.count("建议打 1z（摸切）"), 2)
        self.assertEqual(out.count("建议打"), 3)
        self.assertIn("【本地算法 · 半庄战】", out)

    def test_exit(self):
        for lines in ("", "q\n", "1\n退出\n", f"2\n{HAND}\nexit\n"):
            code, out, err = run(lines=lines)
            self.assertEqual((code, err), (0, ""))
            self.assertIn("已退出", out)
            self.assertNotIn("建议打", out)

    def test_complete_shape(self):
        code, out, err = run("--hand", HAND, "--draw", "6m")
        self.assertEqual((code, err), (0, ""))
        self.assertIn("未核验", out)
        self.assertNotIn("建议打", out)

    def test_module_utf8_pipes(self):
        proc = subprocess.run(
            [sys.executable, "-m", "src.manual"], capture_output=True,
            input=f"半庄战\n{HAND}\n1z\n退出\n".encode(),
            env=dict(os.environ, PYTHONIOENCODING="gbk"), timeout=15,
        )
        self.assertEqual((proc.returncode, proc.stderr), (0, b""))
        out = proc.stdout.decode("utf-8")
        self.assertIn("【本地算法 · 半庄战】", out)
        self.assertIn("3m×3 6m×4", out)
        self.assertIn("已退出", out)
