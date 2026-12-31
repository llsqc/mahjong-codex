import json
from dataclasses import replace
from pathlib import Path
import sys
import tempfile
import threading
import time
import unittest
from unittest.mock import patch

from src.codex_client.client import DecisionClient
from src.domain import Request, State
from src.mahjong.actions import ActionRules, Window, enumerate_actions


class ClientTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        state = json.loads(Path("contracts/example.json").read_bytes())["state"]
        state.update(rule_profile="test", riichi=[False]*4, history_complete=True, remaining=20)
        cls.legal = enumerate_actions(State(state), Window("draw", frozenset({"riichi"})),
                                      ActionRules("test", "strict", "waits"))
        cls.data = dict(schema_version=1, mode="deep", state=state, facts={"f": "合成"},
                        actions=[a.to_dict() for a in cls.legal.require_complete()])

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.trace = Path(folder.name, "trace")
        self.client = self.make("ok")

    def make(self, case):
        client = DecisionClient()
        client._command = [sys.executable, "-B", str(Path(__file__).with_name("peer.py").resolve()),
                           case, str(self.trace)]
        self.addCleanup(client.close)
        return client

    def count(self, name):
        return self.trace.read_text().splitlines().count(name) if self.trace.exists() else 0

    def request(self, did="m/h/1", **kw):
        return Request(dict(self.data, decision_id=did,
                            akagi=dict(decision_id=did, action_id="a0", ranked=["a0"]), **kw))

    def run_one(self, did="m/h/1", client=None, **kw):
        return (client or self.client).decide(self.request(did), self.legal,
                                             deadline=time.monotonic()+5, **kw)

    def test_warm_process_fresh_threads_late_events(self):
        warm = self.client.warmup(deadline=time.monotonic()+5)
        self.assertEqual(warm.status, "ok")
        self.assertFalse(warm.sent)
        self.assertGreater(warm.timings_ms["initialize"], 0)
        for did in ("m/h/1", "m/h/2", "m/new/1"):
            out = self.run_one(did)
            self.assertEqual(out.status, "ok", out)
            self.assertTrue(out.sent and out.warm)
            self.assertEqual(out.used_percent, (3, 7))
            self.assertEqual(out.answer.decision_id, did)
            self.assertNotEqual(out.answer.action_id, "a0")
            self.assertLessEqual(out.first_ms, out.timings_ms["inference"])
            self.assertEqual(out.timings_ms["initialize"], 0)
            for stage in ("auth", "quota", "isolation", "inference"):
                self.assertGreater(out.timings_ms[stage], 0)
            self.assertGreaterEqual(out.elapsed_ms, sum(out.timings_ms.values()))
        for name, count in [("initialize", 1), ("account/read", 4), ("account/rateLimits/read", 4),
                            ("thread/start", 3), ("mcpServerStatus/list", 3),
                            ("turn/start", 3), ("thread/unsubscribe", 2)]:
            self.assertEqual(self.count(name), count)

    def test_incomplete_or_mismatched(self):
        for legal in (replace(self.legal, reasons=("buttons",)),
                      replace(self.legal, actions=self.legal.actions[:-1])):
            client = self.make("ok")
            out = client.decide(self.request(), legal, deadline=time.monotonic()+5)
            self.assertEqual(out.code, "invalid_request")
        self.assertFalse(self.trace.exists())

    def test_duplicate_and_stale(self):
        self.assertEqual(self.run_one("m/h/3").status, "ok")
        for did in ("m/h/3", "m/h/03", "m/h/2"):
            self.assertEqual(self.run_one(did).code, "duplicate_or_stale")
        self.assertEqual(self.count("turn/start"), 1)

    def test_empty_facts(self):
        out = self.client.decide(self.request(facts={}), self.legal, deadline=time.monotonic()+5)
        self.assertEqual(out.status, "ok")

    def test_preflight_denied(self):
        for case, code in dict(bad_json="invalid_rpc", init="rpc_rejected", hidden="model_unavailable",
                               unknown="unknown_quota", unsafe="unsafe_thread", tools="mcp_enabled",
                               persistent="mcp_enabled").items():
            with self.subTest(case=case):
                out = self.run_one(client=self.make(case))
                self.assertEqual(out.code, code)
                self.assertFalse(out.sent)
                self.assertNotIn("PRIVATE", repr(out))
        self.assertEqual(self.count("turn/start"), 0)

    def test_mcp_restart(self):
        self.assertEqual(self.run_one(client=self.make("mcp")).status, "ok")
        self.assertEqual(self.count("initialize"), 2)
        self.assertEqual(self.count("turn/start"), 1)

    def test_recheck_after_warmup(self):
        for case, code in [("api", "requires_chatgpt_pro"), ("quota", "quota_exhausted")]:
            client = self.make(case)
            self.assertEqual(client.warmup(deadline=time.monotonic()+5).status, "ok")
            self.assertEqual(self.run_one(client=client).code, code)
        self.assertEqual(self.count("turn/start"), 0)

    def test_context_reuse(self):
        client = self.make("reuse")
        self.assertEqual(self.run_one(client=client).status, "ok")
        self.assertEqual(self.run_one("m/h/2", client).code, "unsafe_thread")
        self.assertEqual(self.count("turn/start"), 1)

    def test_failed_turns(self):
        for case, code in dict(approval="server_request_denied", reject="rpc_rejected",
                               changed="account_changed", limit="quota_exhausted", tool="unexpected_item",
                               reroute="turn_failed", stale="invalid_answer", action="invalid_answer",
                               fact="invalid_answer", refusal="invalid_answer", missing="missing_answer",
                               double="invalid_answer", failed="turn_failed").items():
            with self.subTest(case=case):
                client = self.make(case)
                out = self.run_one(client=client)
                self.assertEqual(out.code, code)
                self.assertIsNone(out.answer)
                self.assertIsNone(client._peer)
                self.assertNotIn("PRIVATE", repr(out))

    def test_disconnect_no_retry_next_recovers(self):
        client = self.make("disconnect")
        self.assertEqual(self.run_one(client=client).code, "disconnected")
        self.assertEqual(self.run_one(client=client).code, "duplicate_or_stale")
        client._command = self.client._command
        self.assertEqual(self.run_one("m/h/2", client).status, "ok")
        self.assertEqual(self.count("initialize"), 2)
        self.assertEqual(self.count("turn/start"), 2)

    def test_cancel_concurrent(self):
        client = self.make("late")
        cancel = threading.Event()
        results = []
        worker = threading.Thread(target=lambda: results.append(self.run_one(client=client, cancel=cancel)))
        worker.start()
        try:
            end = time.monotonic()+3
            while not self.count("turn/start") and time.monotonic() < end:
                time.sleep(.01)
            self.assertEqual(self.run_one(client=client).code, "busy")
        finally:
            cancel.set()
            worker.join(5)
        self.assertEqual(results[0].status, "cancelled")
        self.assertIsNone(results[0].answer)
        self.assertIsNone(client._peer)
        self.assertEqual(self.run_one(client=client).code, "duplicate_or_stale")
        self.assertEqual(self.count("turn/start"), 1)

    def test_deadline_equality(self):
        with patch("src.codex_client.client.time.monotonic", return_value=100):
            out = self.client.decide(self.request(), self.legal, deadline=100)
        self.assertEqual(out.status, "timeout")
        self.assertFalse(self.trace.exists())

    def test_blocked_pipe(self):
        client = self.make("blocked")
        self.assertEqual(client.warmup(deadline=time.monotonic()+5).status, "ok")
        req = self.request(facts={"f": "x"*262144})
        out = client.decide(req, self.legal, deadline=time.monotonic()+.4)
        self.assertTrue(out.sent)
        self.assertEqual(out.status, "timeout")
        self.assertLess(out.elapsed_ms, 2500)
        self.assertIsNone(client._peer)

    def test_pre_cancelled(self):
        cancel = threading.Event()
        cancel.set()
        self.assertEqual(self.run_one(cancel=cancel).status, "cancelled")
        self.assertFalse(self.trace.exists())

    def test_late_completion(self):
        client = self.make("late")
        self.assertEqual(client.warmup(deadline=time.monotonic()+5).status, "ok")
        out = client.decide(self.request(), self.legal, deadline=time.monotonic()+.35)
        self.assertEqual(out.status, "timeout")
        self.assertIsNotNone(out.first_ms)
        self.assertIsNone(out.answer)
        self.assertIsNone(client._peer)
        client._command = self.client._command
        self.assertEqual(self.run_one("m/h/2", client).status, "ok")
