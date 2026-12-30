import sys
import unittest
from pathlib import Path
from unittest.mock import patch

from src.codex_client import probe


def simulate(case):
    command = [sys.executable, str(Path(__file__).with_name("fake.py").resolve()), case]
    return probe.run(command, live=True, timeout=.2 if case in ("late", "timeout") else 3)


class ProbeTests(unittest.TestCase):
    def test_early_delta_and_interleaved_threads(self):
        report = simulate("ok")
        self.assertEqual(report["status"], "ok", report)
        self.assertEqual(report["action_id"], "a")
        self.assertLessEqual(0, report["first_ms"])
        self.assertLessEqual(report["first_ms"], report["turn_ms"])
        self.assertNotIn("PRIVATE", str(report))

    def test_fail_closed(self):
        for case, expected in {
            "unsafe": "isolation_unsupported", "init": "rpc_rejected", "garbage": "invalid", "api": "requires_chatgpt_pro",
            "logout": "not_logged_in", "quota": "quota_exhausted", "tools": "mcp_enabled",
            "reject": "rpc_rejected", "failed": "badRequest", "approval": "server_request_denied",
            "disconnect": "disconnected", "stale": "invalid_answer",
            "timeout": "timeout", "late": "timeout",
        }.items():
            with self.subTest(case=case):
                report = simulate(case)
                self.assertEqual(report["status"], expected, report)
                self.assertNotIn("PRIVATE", str(report))
                self.assertNotIn("action_id", report)

    def test_expired_message_even_if_queued(self):
        server = probe.Server.__new__(probe.Server)
        server.messages = probe.queue.Queue()
        server.messages.put((10, b'{"id": 1}'))
        with patch.object(probe.time, "monotonic", return_value=9):
            with self.assertRaisesRegex(probe.Failure, "timeout"):
                server.receive(10)

    def test_unknown_fields_and_ids(self):
        data, _ = probe.request()
        answer = dict(decision_id=data["decision_id"], action_id="a", fact_ids=["f1"], reason="ok")
        for change in (dict(action_id="x"), dict(fact_ids=["x"]), dict(reason=" "),
                       dict(reason="x"*81), dict(command="x")):
            with self.assertRaises(probe.Failure):
                probe.validate(answer | change, data)
