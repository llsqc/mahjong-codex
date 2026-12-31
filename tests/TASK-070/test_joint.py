import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import Mock, patch

from benchmarks import joint
from benchmarks.joint import limit
from src.decision.pipeline import MockCodex
from src.replay.simulation.offline import QueueExecutor


class Joint(unittest.TestCase):
    def setUp(self):
        root = Path.cwd()
        scratch = root / "scratch"
        scratch.mkdir(exist_ok=True)
        tmp = tempfile.TemporaryDirectory(dir=scratch)
        self.addCleanup(tmp.cleanup)
        self.path = Path(tmp.name) / "fake.jsonl"
        self.trace = self.path.with_suffix(".trace")
        self.enterContext(patch.multiple(limit, ROOT=root, LEDGER=self.path))

    def simulate(self, case, provider=joint.synthetic):
        ledger = limit.Ledger()
        with ledger.file, limit.LimitedClient(ledger) as client:
            client._command = [sys.executable, "-B", str(Path("tests/TASK-022/peer.py").resolve()),
                               case, str(self.trace)]
            rows = list(joint.batch(ledger, client, provider))
        self.assertNotIn("PRIVATE", json.dumps(rows))
        trace = self.trace.read_text().splitlines() if self.trace.exists() else []
        self.assertEqual(trace.count("turn/start"), sum(r["turn_start"] for r in rows))
        return rows

    def test_default(self):
        with patch.object(joint, "LimitedClient", side_effect=AssertionError):
            rows = list(joint.offline())
        self.assertEqual(len(rows), 2)
        self.assertTrue(all(r["ok"] and not r["turn_start"] for r in rows))
        self.assertFalse(self.path.exists())

    def test_both_and_order(self):
        rows = self.simulate("ok")
        self.assertEqual([r["format"] for r in rows], list(joint.FORMATS))
        for row in rows:
            self.assertEqual((row["reserved"], row["turn_start"]), (1, 1))
            self.assertTrue(row["verified"])
            self.assertIn("validate", row["stages_ms"])
        records = list(map(json.loads, self.path.read_text().splitlines()))
        self.assertEqual(records, [{key: fmt} for fmt in joint.FORMATS
                                   for key in ("reserve", "enqueued")])

    def test_caps(self):
        ledger = limit.Ledger()
        with ledger.file:
            for fmt in joint.FORMATS:
                ledger.reserve(fmt)
                with self.assertRaises(limit.Failure):
                    ledger.reserve(fmt)
            with self.assertRaises(limit.Failure):
                ledger.reserve("another")
        self.assertEqual(len(self.path.read_text().splitlines()), 2)

    def test_partial_restart(self):
        ledger = limit.Ledger()
        with ledger.file:
            with self.assertRaises(FileExistsError):
                limit.Ledger()
            ledger.reserve("east_only")
        before = self.path.read_bytes()
        code = """
from pathlib import Path
from benchmarks.joint import limit
import sys
limit.ROOT = Path.cwd()
limit.LEDGER = Path(sys.argv[1])
try:
    limit.Ledger()
except FileExistsError:
    sys.exit(0)
sys.exit(1)
"""
        subprocess.run([sys.executable, "-B", "-c", code, str(self.path)], check=True)
        self.assertEqual(before, self.path.read_bytes())

    def test_fsync_failure(self):
        with patch.object(limit.os, "fsync", side_effect=OSError("PRIVATE")):
            rows = self.simulate("ok")
        self.assertEqual([r["reserved"] for r in rows], [1, 0])
        self.assertEqual([r["turn_start"] for r in rows], [0, 0])

    def test_missing(self):
        rows = self.simulate("ok", Mock(return_value=None))
        self.assertFalse(self.trace.exists())
        self.assertTrue(all(r["source"] == "none" and not r["reserved"] for r in rows))

    def test_exception(self):
        rows = self.simulate("ok", Mock(side_effect=RuntimeError("PRIVATE")))
        self.assertFalse(self.trace.exists())
        self.assertEqual(rows[0]["unsent"], "missing_reference")

    def test_disconnect(self):
        rows = self.simulate("disconnect")
        self.assertEqual([r["turn_start"] for r in rows], [1, 0])
        self.assertEqual(rows[0]["source"], "fallback")
        self.assertEqual(rows[1]["unsent"], "batch_stopped")

    def test_unknown_quota(self):
        self.assert_blocked("unknown", "unknown_quota")

    def test_isolation(self):
        self.assert_blocked("tools", "mcp_enabled")

    def test_model(self):
        self.assert_blocked("hidden", "model_unavailable")

    def assert_blocked(self, case, code):
        rows = self.simulate(case)
        self.assertEqual([r["unsent"] for r in rows], [code, "batch_stopped"])
        self.assertTrue(all(not r["reserved"] for r in rows))
        self.assertEqual(self.trace.read_text().count("account/read"), 1)

    def test_second_quota(self):
        rows = self.simulate("quota")
        self.assertEqual([r["turn_start"] for r in rows], [1, 0])
        self.assertEqual(rows[1]["unsent"], "quota_exhausted")

    def test_second_auth(self):
        rows = self.simulate("api")
        self.assertEqual([r["turn_start"] for r in rows], [1, 0])
        self.assertEqual(rows[1]["unsent"], "requires_chatgpt_pro")

    def test_deadlines(self):
        class Pool(QueueExecutor):
            def __init__(self, size):
                super().__init__()

        for delay, source in [(4.5, "fallback"), (5, "none")]:
            client = MockCodex("timeout")
            client.delay = delay
            pool = Pool(2)
            with patch.object(joint, "sleep", lambda _: pool.drain()):
                row = joint.measure("east_only", joint.synthetic, joint.Audit(client, False),
                                    clock=lambda: client.now, executor_factory=lambda _: pool)
            self.assertEqual(row["source"], source)
            self.assertEqual(row["terminal_ms"], delay * 1000)
            self.assertEqual(row["fallback"], "timeout")
            self.assertEqual(len(client.requests), 1)

    def test_lost_permission(self):
        rows = self.simulate("changed")
        self.assertEqual([r["turn_start"] for r in rows], [1, 0])
        self.assertEqual(rows[0]["code"], "account_changed")

    def test_cancel_after_reservation(self):
        ledger = limit.Ledger()
        with ledger.file:
            ledger.reserve("east_only")
            with self.assertRaises(limit.Failure):
                ledger.reserve("east_only")
        self.assertFalse(ledger.sent)
        with self.assertRaises(FileExistsError):
            limit.Ledger()

    def test_preflight_cancel_stops_batch(self):
        from src.codex_client.client import _Peer
        original = _Peer.call

        def cancel_quota(peer, method, *args, **kwargs):
            if method == "account/rateLimits/read":
                raise limit.Failure("cancelled")
            return original(peer, method, *args, **kwargs)

        with patch.object(_Peer, "call", cancel_quota):
            self.assert_blocked("ok", "cancelled")
