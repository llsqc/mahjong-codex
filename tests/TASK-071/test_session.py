import io
import json
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest.mock import patch

from src import akagi
from src.manual import main
from src.manual.turns import example


def cli(lines, *args):
    output = io.StringIO()
    with patch("builtins.input", side_effect=lines), redirect_stdout(output), redirect_stderr(output):
        code = main(list(args))
    return code, output.getvalue()


SESSION = "--turn-session"
DEMO = "demo east_only"


class Session(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=Path(__file__).parent)
        self.addCleanup(tmp.cleanup)
        self.doc = Path(tmp.name) / "多 轮.json"
        self.command = f'file "{self.doc}"'
        self.worker = self.doc.with_name("akagi-worker.exe")
        self.worker.touch()
        self.args = SESSION, "--akagi-worker", str(self.worker)

    @patch("subprocess.Popen")
    def test_disabled_and_archives(self, spawn):
        self.doc.write_text(json.dumps(example("hanchan")), encoding="utf8")
        code, out = cli([self.command, DEMO, "q"], SESSION)
        self.assertEqual(code, 0)
        self.assertEqual(out.count("本地牌效"), 2)
        self.assertIn("Akagi 未启用", out)
        hand = {"--hand": "12340m123p123s77z", "--draw": "1z"}
        self.doc.write_text(json.dumps({"manual-v1": hand}), encoding="utf8")
        self.assertEqual(cli([], "--load", str(self.doc))[0], 0)
        for bad in ({"manual-v1": hand}, dict(example("east_only"), worker=str(self.worker)),
                    dict(example("east_only"), rows=[])):
            self.doc.write_text(json.dumps(bad), encoding="utf8")
            code, out = cli([self.command, "q"], *self.args)
            self.assertIn("输入错误", out)
            self.assertNotIn("Akagi 参考", out)
            self.assertNotIn(str(self.worker), out)
        spawn.assert_not_called()

    @patch("subprocess.Popen")
    def test_paths_options_and_lazy_exit(self, spawn):
        for path in ("//host/private", str(self.doc), "missing/akagi-worker.exe"):
            code, out = cli([DEMO, "q"], SESSION, "--akagi-worker", path)
            self.assertEqual(code, 0)
            self.assertIn("unavailable", out)
            self.assertNotIn(path, out)
        for tail in (("--timeout-ms", "0"), ("--timeout-ms", "abc"), ("--load", "save")):
            self.assertEqual(cli([], *self.args, *tail)[0], 2)
        self.assertEqual(cli(["reset", "q"], *self.args)[0], 0)
        spawn.assert_not_called()

    @patch("src.akagi.decide")
    @patch("src.manual.turns.ResidentClient")
    def test_timeout_recovery_and_close(self, client, single):
        def decide(prefix, key, legal, *, timeout_ms):
            self.assertEqual(timeout_ms, 123)
            if key.startswith("practice-1/"):
                raise akagi.AdapterError("timeout")
            action = legal.require_complete()[0]
            from src.domain import Reference
            return Reference(dict(decision_id=key, action_id=action.id, ranked=[action.id]))

        for end in ("q", EOFError, KeyboardInterrupt):
            client.reset_mock()
            client.return_value.decide.side_effect = decide
            code, out = cli([DEMO, "demo hanchan", end], *self.args, "--timeout-ms", "123")
            self.assertEqual(code, 0)
            self.assertIn("timeout", out)
            self.assertEqual(out.count("回退"), 1)
            self.assertEqual(client.return_value.decide.call_count, 2)
            client.assert_called_once_with(worker=self.worker.absolute())
            client.return_value.close.assert_called_once()
        single.assert_not_called()

    @patch("src.akagi.decide")
    @patch("subprocess.Popen")
    def test_old_reply_no_automatic_retry(self, spawn, single):
        process = spawn.return_value
        process.stdout.readline.return_value = b'{"decision_id":"practice-1/1/9"}\n'
        code, out = cli([DEMO, "q"], *self.args)
        self.assertEqual(code, 0)
        self.assertIn("invalid", out)
        self.assertIn("旧版", out)
        self.assertIn("回退至本地牌效", out)
        spawn.assert_called_once()
        process.wait.assert_called_once()
        single.assert_not_called()
