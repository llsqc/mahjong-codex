import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import Mock, patch

from scripts.bench import cases, live, stats
from src.codex_client.probe import Failure


class Bench(unittest.TestCase):
    def test_openings(self):
        hands = set()
        for i in range(30):
            key, events, state = cases.sample(i)
            self.assertEqual(cases.sample(i), (key, events, state))
            self.assertEqual(events[1]["tehais"][1:], [["?"]*13]*3)
            self.assertEqual(state["match_format"], "hanchan" if i % 2 else "east_only")
            self.assertEqual(state["draw"], state["hand"][-1])
            self.assertEqual(len(set(state["hand"])), 14)
            hands.add(tuple(state["hand"]))
        self.assertEqual(len(hands), 30)

    def test_nearest_rank_and_failures(self):
        self.assertEqual(stats.percentiles(range(1, 31)), [15, 29])
        self.assertIsNone(stats.percentiles([]))
        rows = [dict(id=str(i), route="json", cold=i == 0, status=status, sent=True,
                     ranked=["A"], total_ms=5010, turn_ms=4000, setup_ms=1010, first_ms=100)
                for i, status in enumerate(("ok", "timeout", "invalid_answer"))]
        data = stats.summary(rows)["json_all"]
        self.assertEqual((data["attempts"], data["failed"], data["timeout"], data["invalid"]),
                         (3, 2, 1, 1))
        self.assertEqual((data["within_5s"], data["turn_5s"]), (0, 1))
        with self.assertRaises(ValueError):
            stats.summary(rows + [rows[0]])
        with self.assertRaises(ValueError):
            stats.summary(rows + [dict(rows[0], route="image", ranked=["B"])])

    def test_account_and_quota(self):
        for account, limits in (
            (None, {}), (dict(type="apiKey"), {}),
            (dict(type="chatgpt", planType="plus"), {}),
            (dict(type="chatgpt", planType="prolite"), {}),
            (dict(type="chatgpt", planType="pro"), dict(primary=dict(usedPercent=100))),
            (dict(type="chatgpt", planType="pro"),
             dict(primary=dict(usedPercent=5), rateLimitReachedType="usageLimitExceeded")),
        ):
            server = Mock()
            server.call.side_effect = [dict(account=account), dict(rateLimits=limits)]
            with self.assertRaises(Failure):
                live.quota(server, {})

    def test_gate_and_exclusive_log(self):
        req = Mock(decision_id="test/1/2", akagi=Mock(ranked=["A"]))
        Path("scratch").mkdir(exist_ok=True)
        with (tempfile.TemporaryDirectory(dir="scratch") as directory,
              patch.object(live, "LOG", Path(directory)/"test.ndjson"),
              patch.object(live, "requests", return_value=[(req, 1)]*30),
              patch.object(live, "payload", return_value=([], {})),
              patch.object(live, "connect"), patch.object(live, "thread"),
              patch.object(live, "quota"), patch.dict(live.os.environ),
              patch("builtins.print"),
              patch.object(live, "turn", side_effect=[None, Failure("timeout")]) as turn):
            self.assertEqual(live.run(), 1)
            self.assertEqual(turn.call_count, 2)
            with self.assertRaises(FileExistsError):
                live.run()

    def test_wrong_decision(self):
        server = Mock()
        server.call.return_value = {"turn": {"id": "t"}}
        final = json.dumps(dict(decision_id="other/1/2", action_id="N", fact_ids=[], reason="test"))
        server.receive.side_effect = [
            (1, dict(method="item/completed", params=dict(threadId="x", turnId="t",
                     item=dict(type="agentMessage", text=final)))),
            (2, dict(method="turn/completed", params=dict(threadId="x",
                     turn=dict(status="completed", id="t"))))]
        req = Mock()
        req.validate_answer.side_effect = ValueError("decision")
        with self.assertRaisesRegex(Failure, "invalid_answer"):
            live.turn(server, "x", req, [], {}, {})

    @unittest.skipUnless(Path("scratch/bench-target/debug/akagi-probe.exe").exists(), "build first")
    def test_real_akagi_and_inputs(self):
        log = Path("reports/TASK-009/campaign.ndjson")
        recorded = [json.loads(line) for line in log.read_text().splitlines()] if log.exists() else []
        batch = list(cases.requests(30))
        self.assertEqual(len(batch), 30)
        for req, elapsed in batch:
            self.assertGreater(elapsed, 0)
            for row in recorded:
                if row["id"] == req.decision_id:
                    self.assertEqual(row["ranked"], list(req.akagi.ranked))
            with patch.object(cases, "table", return_value="png"):
                image, schema = cases.payload(req, "image")
            text, other = cases.payload(req, "json")
            self.assertEqual(schema, other)
            self.assertEqual(image[1], dict(type="image", url="png"))
            self.assertEqual(len(text), 1)
            for key in ("state", "actions"):
                self.assertNotIn('"'+key+'"', image[0]["text"])
                self.assertIn('"'+key+'"', text[0]["text"])
            for inputs in (image, text):
                raw = inputs[0]["text"]
                self.assertIn(json.dumps(req.akagi.to_dict()), raw)
                self.assertNotIn("deadline_ms", raw)
                self.assertNotIn('"answer"', raw)

    def test_recorded_pairs(self):
        log = Path("reports/TASK-009/campaign.ndjson")
        if not log.exists():
            self.skipTest("no archived campaign")
        rows = [json.loads(line) for line in log.read_text().splitlines()]
        self.assertLessEqual(len(rows), 60)
        for n, row in enumerate(rows):
            i = n // 2
            self.assertEqual(row["id"], cases.sample(i)[0])
            self.assertEqual(row["route"], ("image", "json")[(i+n) % 2])
            self.assertEqual(row["cold"], i == 0)
            if n % 2:
                self.assertEqual(row["akagi_us"], rows[n-1]["akagi_us"])
                self.assertEqual(row["ranked"], rows[n-1]["ranked"])
            if row["status"] != "ok":
                self.assertEqual(n, len(rows)-1)
                continue
            self.assertTrue(row["sent"])
            self.assertIn(row["account"], ("chatgpt/pro", "chatgpt/prolite"))
            self.assertLess(max(row["quota"]), 100)
            self.assertIn(row["action"], list("ABCDEFGHIJKLMN"))
            self.assertLessEqual(abs(row["total_ms"]-row["setup_ms"]-row["turn_ms"]), 1)
        if rows[-1]["status"] == "ok":
            self.assertEqual(stats.summary(rows)["pairs"]["valid"], 30)
