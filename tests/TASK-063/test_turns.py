import io
import json
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest.mock import patch

from src import akagi
from src.manual import main
from src.manual.turns import example, prepare


def cli(*args):
    output = io.StringIO()
    with redirect_stdout(output), redirect_stderr(output):
        code = main(list(args))
    return code, output.getvalue()


DEMO = ("--turn-demo", "east_only")
CPU = ("--akagi-worker", "akagi-worker.exe")


class Turns(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=Path(__file__).parent)
        self.addCleanup(tmp.cleanup)
        self.file = Path(tmp.name) / "逐巡.json"

    def load(self, doc, *args):
        self.file.write_text(json.dumps(doc), encoding="utf8")
        return cli("--turn-file", str(self.file), *args)

    @patch("subprocess.Popen")
    def test_default_and_roundtrip(self, spawn):
        for fmt, label in (("east_only", "东风战"), ("hanchan", "半庄战")):
            code, raw = cli("--turn-template", fmt)
            self.assertEqual(code, 0)
            code, out = self.load(json.loads(raw))
            self.assertEqual(code, 0)
            for token in (label, "本地牌效", "Akagi 未启用", "13 项"):
                self.assertIn(token, out)
            self.assertEqual(cli("--turn-demo", fmt)[0], 0)
        spawn.assert_not_called()

    @patch("src.akagi.decide")
    def test_bad_prefix(self, decide):
        for index, changes in (
            (0, dict(seq=1)), (0, dict(oya=None)), (0, dict(dora_marker="?")),
            (1, dict(actor=1)), (1, dict(pai="?")), (2, dict(tsumogiri=False)),
            (2, dict(pai="P")), (3, dict(pai="1s")), (4, dict(seq=5)),
            (5, dict(type="reach")), (7, dict(worker="secret")), (9, dict(seq=None)),
        ):
            doc = example("east_only")
            doc["rows"][index].update(changes)
            with self.subTest(index=index, changes=changes):
                self.assertEqual(self.load(doc, *CPU)[0], 2)
        for n in (0, 1, 3, 4, 8):
            doc = example("east_only")
            doc["rows"] = doc["rows"][:n]
            self.assertEqual(self.load(doc, *CPU)[0], 2)
        doc = example("east_only")
        doc["rows"][0]["tehais"][2][0] = "2p"
        self.assertEqual(self.load(doc, *CPU)[0], 2)
        decide.assert_not_called()

    @patch("subprocess.Popen")
    def test_no_archive_commands(self, spawn):
        for extra in (dict(worker="secret"), dict(actions=[]), dict(buttons=["riichi"]),
                      dict(buttons=None), dict(match_format="unknown")):
            code, out = self.load(dict(example("east_only"), **extra), *CPU)
            self.assertEqual(code, 2)
            self.assertNotIn("secret", out)
        self.file.write_text('{"seat":0,"seat":1}', encoding="utf8")
        self.assertEqual(cli("--turn-file", str(self.file), *CPU)[0], 2)
        self.assertEqual(cli("--load", str(self.file), *CPU)[0], 2)
        self.assertEqual(cli(*DEMO, *CPU, "--timeout-ms", "0")[0], 2)
        self.assertEqual(cli("--demo", *CPU)[0], 2)
        spawn.assert_not_called()

    def test_fixture_and_missing_history(self):
        sample = Path(__file__).with_name("example.json")
        self.assertEqual(json.loads(sample.read_text(encoding="utf-8-sig")), example("hanchan"))
        with patch("src.akagi.decide") as decide:
            snapshot = {"manual-v1": {"--hand": "12340m123p123s77z", "--draw": "1z"}}
            self.assertEqual(self.load(snapshot, *CPU)[0], 2)
            self.assertEqual(cli("--load", str(self.file), *CPU)[0], 2)
            for key in ("buttons", "rows", "seat", "match_format"):
                doc = example("east_only")
                del doc[key]
                self.assertEqual(self.load(doc, *CPU)[0], 2)
            decide.assert_not_called()

    def test_non_dealer_hand_cut(self):
        doc = example("hanchan")
        doc["seat"] = 1
        rows = doc["rows"]
        hands = rows[0]["tehais"]
        hands[0], hands[1] = hands[1], hands[0]
        rows[1]["pai"] = rows[9]["pai"] = "?"
        rows[3]["pai"] = "8p"
        rows[4].update(pai="5mr", tsumogiri=False)
        rows.extend([dict(seq=10, type="dahai", actor=0, pai="9m", tsumogiri=True),
                     dict(seq=11, type="tsumo", actor=1, pai="9m")])
        p, state, legal = prepare(doc)
        self.assertEqual(state.remaining, 64)
        self.assertEqual(state.discards[1][0]["tile"], "0m")
        self.assertNotIn("0m", state.hand)
        self.assertTrue(legal.complete)
        self.assertIsNone(p.events[0].payload["tile"])

    def test_win_and_buttons(self):
        doc = example("east_only")
        doc["rows"] = doc["rows"][:2]
        doc["rows"][0]["tehais"][0] = "1m 2m 3m 4m 5mr 1p 2p 3p 1s 2s 3s C C".split()
        doc["rows"][1]["pai"] = "6m"
        self.assertEqual(self.load(doc)[0], 2)
        doc["buttons"] = ["riichi", "tsumo"]
        self.assertIn("可自摸", self.load(doc)[1])

    @patch("src.akagi.decide")
    def test_missing_worker(self, decide):
        for path in (self.file, self.file.parent / "akagi-worker.exe"):
            code, out = cli(*DEMO, "--akagi-worker", str(path))
            self.assertEqual(code, 0)
            self.assertIn("unavailable", out)
            self.assertIn("回退", out)
            self.assertNotIn(str(path), out)
        decide.assert_not_called()

    @patch("pathlib.Path.is_file", return_value=True)
    @patch("src.akagi._exchange")
    def test_adapter(self, exchange, exists):
        move = dict(kind="discard", tile="9m", tsumogiri=True)
        for key, first, expected in (
            ("practice/1/9", move, "打 9m（摸切）"),
            ("practice/1/9", dict(move, tile="1z"), "invalid"),
            ("practice/1/8", move, "invalid"),
        ):
            exchange.return_value = json.dumps(dict(decision_id=key, first=first, ranked=[first]))
            code, out = cli(*DEMO, *CPU)
            self.assertEqual(code, 0)
            self.assertIn(expected, out)
            self.assertNotIn("打 1z", out)
            command, payload, _ = exchange.call_args.args
            self.assertEqual(Path(command[0]).name, CPU[1])
            self.assertEqual(json.loads(payload)["events"][4]["pai"], "?")
        exchange.side_effect = akagi.AdapterError("timeout")
        out = cli(*DEMO, *CPU)[1]
        self.assertIn("timeout", out)
        self.assertIn("回退至本地牌效", out)
