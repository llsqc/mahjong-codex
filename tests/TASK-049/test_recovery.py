"""TASK-049. Real offline scheduler and answer parser, synthetic adapters only."""
import sys
import time
import unittest
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from threading import Event
from unittest.mock import Mock

from src.akagi import AdapterError
from src.codex_client.client import Failure, Outcome, _Peer, _infer, _params
from src.decision.offline import Offline
from src.domain import Reference, State
from src.mahjong.actions import ActionRules, PassedWin, Window
from src.replay import Replay

HERE = Path(__file__).resolve().parent
RULES = ActionRules("fixture", "strict", "off")
DRAW = Window("draw", frozenset())


class TurnPipe(_Peer):
    def call(self, method, *args):
        result = super().call(method, *args)
        self.ack.set()
        return result


class SimulatedClient:
    """Only exercise turn parsing. Never initialize a DecisionClient or CLI."""
    def __init__(self, clock):
        self.clock = clock
        self.mode = "ok"
        self.ack = Event()
        self.peers = []
        self.calls = []

    def decide(self, req, legal, *, deadline, cancel):
        req.validate_complete(legal.require_complete())
        self.calls.append((req.decision_id, deadline))
        mode = self.mode
        # A Windows venv redirector can retain a duplicate stdout handle
        # while the worker is alive, masking EOF in the disconnect scenario.
        # The isolated worker uses only the standard library.
        python = getattr(sys, "_base_executable", None) if sys.platform == "win32" else None
        peer = TurnPipe([python or sys.executable, "-I", "-B", str(HERE / "worker.py"), mode], HERE)
        self.peers.append(peer)
        peer.ack = self.ack if len(self.peers) == 1 else Event()
        # Wall time only bounds test failures. Scheduler time is virtual.
        watchdog = time.monotonic() + 10

        def guard():
            if cancel.is_set():
                raise Failure("cancelled")
            if self.clock() >= deadline:
                raise Failure("timeout")
            if time.monotonic() >= watchdog:
                raise AssertionError("worker watchdog")

        peer.guard = guard
        out = Outcome(req.decision_id)
        try:
            out.answer = _infer(peer, req, _params(req, "fixture"), watchdog, out)
            out.status = out.code = "ok"
        except Failure as exc:
            out.code = str(exc)
            out.status = {"disconnected": "unavailable", "invalid_answer": "invalid",
                          "timeout": "timeout", "cancelled": "cancelled"}[out.code]
            if mode == "exit":
                peer.proc.wait(timeout=5)
            if mode == "disconnect" and peer.proc.poll() is not None:
                raise AssertionError("expected a live worker after EOF")
        finally:
            peer.close()
        return out


def valid(prefix, legal, **kwargs):
    key = legal.require_complete()[0].id
    return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))


class Recovery(unittest.TestCase):
    def setUp(self):
        hand = "1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split()
        opening = dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0,
                       kyotaku=0, scores=[25000]*4, dora_marker="2p", tehais=[hand, [], [], []])
        draw = dict(type="tsumo", actor=0, pai="9m")
        self.rows = list(Replay("synthetic", 0, "east_only").play(
            [opening, draw, dict(type="end_kyoku"), dict(opening, honba=1), draw]))
        self.now = 10
        self.ref = Mock(side_effect=valid)
        self.client = SimulatedClient(lambda: self.now)
        pool = self.enterContext(ThreadPoolExecutor(3))
        self.app = Offline("synthetic", self.ref, self.client, pool, clock=lambda: self.now)
        self.addCleanup(self.app.close)
        self.app.update(self.rows[0])

    def start(self, row, deadline=None):
        self.app.update(row)
        data = row.opening.to_dict()
        state = State(dict(data, hand=data["hand"]+["9m"], draw="9m", remaining=69,
                           riichi=[False]*4, history_complete=True, rule_profile="fixture"))
        args = dict(started=self.now, passed=PassedWin.CLEAR, deadline=deadline)
        run = self.app.start(state, DRAW, RULES, **args)
        self.assertIs(run, self.app.start(state, DRAW, RULES, **args))
        run.ticket.facts.result(5)
        return run

    def pending(self, row, mode, deadline=None):
        self.client.mode = mode
        run = self.start(row, deadline)
        run.ticket.ref_job.result(5)
        self.assertIsNone(self.app.poll(run))
        self.assertIsNotNone(run.ticket.cloud)
        return run

    def recover(self, old):
        terminal = old.ticket.result
        self.assertIsNotNone(terminal)
        self.assertTrue(old.ticket.stop.is_set())
        self.assertIsNone(self.app.poll(old))
        self.now = 20
        for row in self.rows[2:4]:
            self.app.update(row)
        new = self.pending(self.rows[4], "ok")
        self.assertIsNone(new.ticket.cloud.result(10)[0])
        self.now += .125
        result = self.app.poll(new)
        self.assertEqual((result.source, result.decision_id, result.elapsed_ms),
                         ("cloud", self.rows[4].decision_id, 125))
        self.assertEqual(result.action, new.ticket.legal.require_complete()[-1])
        self.assertIsNone(self.app.poll(new))
        self.assertIsNone(self.app.poll(old))
        self.assertIs(old.ticket.result, terminal)
        self.assertEqual(self.ref.call_count, 2)
        expected = [(new.ticket.decision_id, 24.5)]
        if old.ticket.reference:
            expected.insert(0, (old.ticket.decision_id, old.ticket.cutoff))
        self.assertEqual(self.client.calls, expected)
        self.assertEqual(len(self.client.peers), len(expected))
        for peer in self.client.peers:
            self.assertTrue(peer.ack.is_set())
            self.assertEqual(peer.seq, 1)
            self.assertIsNotNone(peer.proc.poll())
            self.assertTrue(peer.proc.stdin.closed and peer.proc.stdout.closed)
            self.assertFalse(peer.reader.is_alive() or peer.writer.is_alive())
        rows = self.app.metrics.report()["decisions"]
        self.assertEqual(len(rows), 2)
        self.assertNotIn("private-detail", str(rows))
        self.assertNotIn("synthetic", str(rows))

    def missing(self, fault, code):
        self.ref.side_effect = fault
        run = self.start(self.rows[1])
        run.ticket.ref_job.exception(5)
        self.check_missing(run, code)

    def check_missing(self, run, code):
        result = self.app.poll(run)
        self.assertEqual((result.source, result.action, result.fallback_reason),
                         ("none", None, "missing_reference"))
        self.assertEqual(run.ticket.reference_error, code)
        self.assertIsNone(run.ticket.request)
        self.assertIsNone(run.ticket.cloud)
        self.assertFalse(self.client.calls)
        self.ref.side_effect = valid
        self.recover(run)

    def test_absent(self):
        self.missing(lambda *a, **kw: None, "invalid")

    def test_reference_timeout(self):
        self.missing(AdapterError("timeout"), "timeout")

    def test_reference_exception(self):
        self.missing(RuntimeError("private-detail"), "unavailable")

    def test_late_reference(self):
        entered = Event()

        def slow(prefix, legal, *, deadline, cancel):
            entered.set()
            if not cancel.wait(5):
                raise AssertionError("missing cancellation")
            return valid(prefix, legal)

        self.ref.side_effect = slow
        run = self.start(self.rows[1])
        self.assertTrue(entered.wait(5))
        self.now = 14.5
        self.check_missing(run, "timeout")
        self.assertIsInstance(run.ticket.ref_job.result(5), Reference)
        self.assertIsNone(run.ticket.cloud)

    def fallback(self, mode, reason, code):
        run = self.pending(self.rows[1], mode)
        self.assertEqual(run.ticket.cloud.result(10), (reason, None))
        self.assertEqual(run.ticket.client_code, code)
        result = self.app.poll(run)
        self.assertEqual((result.source, result.fallback_reason), ("fallback", reason))
        self.assertEqual(result.action, run.ticket.legal.require_complete()[0])
        self.assertTrue(result.reason)
        self.recover(run)

    def test_malformed(self):
        self.fallback("malformed", "invalid", "invalid_answer")

    def test_unknown_action(self):
        self.fallback("unknown", "invalid", "invalid_answer")

    def test_stale_reply(self):
        self.fallback("stale", "invalid", "invalid_answer")

    def test_disconnect(self):
        self.fallback("disconnect", "unavailable", "disconnected")

    def test_abnormal_exit(self):
        self.fallback("exit", "unavailable", "disconnected")
        self.assertEqual(self.client.peers[0].proc.returncode, 23)

    def hang(self):
        run = self.pending(self.rows[1], "hang", deadline=14)
        self.assertTrue(self.client.ack.wait(5))
        self.now = 12.499
        self.assertIsNone(self.app.poll(run))
        self.assertFalse(run.ticket.cloud.done())
        return run

    def test_hang_cutoff(self):
        run = self.hang()
        self.now = 12.5
        result = self.app.poll(run)
        self.assertEqual((result.source, result.fallback_reason, result.elapsed_ms),
                         ("fallback", "timeout", 2500))
        self.assertEqual(result.action, run.ticket.legal.require_complete()[0])
        self.assertIn(run.ticket.cloud.result(5)[0], ("cancelled", "timeout"))
        self.recover(run)

    def test_cancel_hung(self):
        run = self.hang()
        self.app.cancel()
        self.app.cancel()
        self.assertEqual(run.ticket.cloud.result(5), ("cancelled", None))
        self.assertEqual(run.ticket.result.fallback_reason, "cancelled")
        self.assertIsNone(run.ticket.result.action)
        self.recover(run)

    def test_expired(self):
        run = self.hang()
        self.now = 14
        self.assertIsNone(self.app.poll(run).action)
        self.assertEqual(run.ticket.result.source, "none")
        self.assertIn(run.ticket.cloud.result(5)[0], ("cancelled", "timeout"))
        self.recover(run)

    def test_old_answer_arrives_after_recovery(self):
        ready, release = Event(), Event()
        decide = self.client.decide

        def delayed(req, *args, **kwargs):
            out = decide(req, *args, **kwargs)
            if req.decision_id == self.rows[1].decision_id:
                ready.set()
                if not release.wait(10):
                    raise AssertionError("reply not released")
            return out

        self.client.decide = delayed
        self.addCleanup(release.set)
        run = self.pending(self.rows[1], "ok")
        self.assertTrue(ready.wait(5))
        self.now = 14.5
        result = self.app.poll(run)
        self.assertEqual((result.source, result.fallback_reason), ("fallback", "timeout"))
        self.recover(run)
        release.set()
        self.assertEqual(run.ticket.cloud.result(5), ("timeout", None))
        self.assertEqual(run.ticket.late, 1)
        self.assertIs(run.ticket.result, result)
        self.assertIsNone(self.app.poll(run))
        self.assertEqual(len(self.app.metrics.report()["decisions"]), 2)
