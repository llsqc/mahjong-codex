import json
import unittest
from concurrent.futures import Future, ThreadPoolExecutor
from dataclasses import replace
from threading import Barrier
from types import SimpleNamespace
from unittest.mock import Mock, patch

from src import akagi
from src.codex_client.client import DecisionClient, Outcome
from src.decision import Scheduler
from src.decision.facts import collect
from src.domain import Action, Answer, State
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.scoring import Events
from src.replay import Replay


class Queue:
    def __init__(self):
        self.jobs = []

    def submit(self, fn, *args):
        future = Future()
        self.jobs.append((future, fn, args))
        return future

    def run(self, index=0):
        future, fn, args = self.jobs.pop(index)
        try:
            result = fn(*args)
        except Exception as error:
            future.set_exception(error)
        else:
            future.set_result(result)


class Scheduling(unittest.TestCase):
    def setUp(self):
        hand = "1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split()
        rows = [dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0,
                     kyotaku=0, scores=[25000]*4, dora_marker="2p",
                     tehais=[hand]+[["?"]*13 for _ in range(3)]),
                dict(type="tsumo", actor=0, pai="9m")]
        self.prefix = list(Replay("synthetic", 0, "east_only").play(rows))[-1]
        data = self.prefix.opening.to_dict()
        data["hand"].append("9m")
        self.state = State(dict(data, draw="9m", history_complete=True, remaining=69,
                                riichi=[False]*4, rule_profile="fixture"))
        self.legal = enumerate_actions(self.state, Window("draw", frozenset()),
                                        ActionRules("fixture", "strict", "off"),
                                        passed=PassedWin.CLEAR)
        self.red = next(a for a in self.legal.require_complete() if a.tile == "0m")
        move = dict(kind="discard", tile="9m", tsumogiri=True)
        self.exchange = self.enterContext(patch.object(akagi, "_exchange", return_value=json.dumps(
            dict(decision_id=self.prefix.decision_id, first=move, ranked=[move]))))
        self.now = 10.75
        self.queue = Queue()
        self.client = Mock(spec=DecisionClient)
        self.client.decide.side_effect = self.success
        self.s = Scheduler(self.client, self.queue, clock=lambda: self.now)

    def success(self, req, legal, *, deadline, cancel):
        return Outcome(req.decision_id, "ok", "ok", Answer(dict(
            decision_id=req.decision_id, action_id=self.red.id,
            fact_ids=["ukeire."+self.red.id], reason="假现物，999向听")), sent=True)

    def start(self, **kwargs):
        return self.s.start(self.prefix, self.state, self.legal, started=10, **kwargs)

    def ready(self, **kwargs):
        t = self.start(**kwargs)
        self.assertEqual(len(self.queue.jobs), 2)
        self.queue.run(1)
        self.queue.run()
        self.assertIsNone(self.s.poll(t))
        return t

    def test_change_once_and_local_reason(self):
        t = self.ready()
        self.assertIs(t, self.start())
        self.queue.run()
        self.now = 14.499
        d = self.s.poll(t)
        self.assertEqual((d.action, d.agrees, d.source), (self.red, False, "cloud"))
        self.assertEqual(d.reference.tile, "9m")
        self.assertNotIn("999", d.reason)
        self.assertIn("向听", d.reason)
        self.assertIn("defense.1."+self.red.id, t.request.facts)
        self.assertNotIn("deadline_ms", t.request.to_dict())
        self.assertEqual(set(t.stages), {"akagi", "local", "cloud", "validate"})
        self.assertEqual(self.client.decide.call_args.kwargs["deadline"], 14.5)
        self.client.decide.assert_called_once()
        self.assertIs(self.start(), t)
        self.assertIsNone(self.s.poll(t))

    def test_cutoff_late_and_single_consumer(self):
        t = self.ready()
        self.now = 14.5
        with ThreadPoolExecutor(4) as pool:
            results = list(pool.map(self.s.poll, [t]*10))
        self.assertEqual(results.count(None), 9)
        self.assertEqual(t.result.source, "fallback")
        self.assertEqual(t.result.elapsed_ms, 4500)
        self.assertTrue(t.stop.is_set())
        self.queue.run()
        self.client.decide.assert_not_called()
        self.assertIsNone(self.s.poll(t))

    def test_inflight_late(self):
        t = self.ready()

        def slow(*args, **kwargs):
            self.now = 14.5
            self.assertEqual(self.s.poll(t).source, "fallback")
            return self.success(*args, **kwargs)

        self.client.decide.side_effect = slow
        self.queue.run()
        self.assertEqual(t.late, 1)
        self.assertIsNone(self.s.poll(t))
        self.assertIsNone(t.answer)
        self.assertEqual(t.result.action.tile, "9m")

    def test_short_without_waiting_for_facts_or_cloud(self):
        t = self.start(deadline=12.999)
        self.queue.run()
        d = self.s.poll(t)
        self.assertEqual((d.source, d.fallback_reason), ("fallback", "short_time"))
        self.queue.run()
        self.queue.run()
        self.assertEqual(self.client.decide.call_args.kwargs["deadline"], 12.999)
        self.assertIsNone(self.s.poll(t))
        self.assertEqual(t.late, 1)
        self.assertIsNone(t.answer)

    def test_three_seconds_and_margin(self):
        t = self.ready(deadline=13)
        self.queue.run()
        self.assertEqual(self.client.decide.call_args.kwargs["deadline"], 11.5)
        self.now = 11.5
        self.assertEqual(self.s.poll(t).fallback_reason, "timeout")

    def test_hard_limit(self):
        t = self.ready(deadline=20)
        self.queue.run()
        self.now = 15
        self.assertEqual(self.s.poll(t).source, "none")
        self.assertIsNone(t.result.action)
        self.assertEqual(t.result.elapsed_ms, 5000)

    def test_expired_before_start(self):
        t = self.start(deadline=10.75)
        self.assertFalse(self.queue.jobs)
        self.assertIsNone(self.s.poll(t).action)

    def test_no_reference_by_cutoff(self):
        t = self.start()
        self.now = t.cutoff
        self.assertEqual(self.s.poll(t).fallback_reason, "missing_reference")
        self.assertEqual(t.reference_error, "timeout")
        self.queue.run()
        self.exchange.assert_not_called()
        self.assertIsNone(self.s.poll(t))

    def test_cancel_before_reference(self):
        t = self.start()
        self.s.cancel(t)
        self.queue.run()
        self.exchange.assert_not_called()
        self.assertEqual(self.s.poll(t).fallback_reason, "cancelled")
        self.assertIsNone(self.s.poll(t))

    def test_missing_reference(self):
        self.exchange.side_effect = OSError("private")
        t = self.start()
        self.queue.run()
        d = self.s.poll(t)
        self.assertEqual(d.reason, "本地参考不可用，请自行判断")
        self.assertEqual(d.fallback_reason, "missing_reference")
        self.client.decide.assert_not_called()

    def test_stale_reference(self):
        self.exchange.return_value = self.exchange.return_value.replace("synthetic", "old")
        t = self.start()
        self.queue.run()
        self.assertIsNone(self.s.poll(t).action)
        self.assertIsNone(t.cloud)

    def test_cancel_during_validation(self):
        t = self.ready()

        def verify(req, answer):
            self.s.cancel(t)
            return answer

        self.s.verify = verify
        self.queue.run()
        self.assertEqual(self.s.poll(t).fallback_reason, "cancelled")
        self.assertTrue(t.stop.is_set())
        self.assertIsNone(t.result.action)

    def test_newer_retires_old(self):
        t = self.ready()
        newer = replace(self.prefix, source_seq=self.prefix.source_seq+1)
        self.s.start(newer, self.state, self.legal, started=10)
        self.queue.run()
        self.assertTrue(t.stop.is_set())
        self.client.decide.assert_not_called()
        self.assertIsNone(self.s.poll(t))
        with self.assertRaisesRegex(ValueError, "stale"):
            self.start()

    def test_incomplete(self):
        self.legal = replace(self.legal, reasons=("unknown",))
        self.assertIsNone(self.s.poll(self.start()).action)
        self.assertFalse(self.queue.jobs)

    def test_invalid_fact(self):
        t = self.ready()
        answer = Answer(dict(decision_id=t.decision_id, action_id=self.red.id,
                             fact_ids=["invented"], reason="假现物"))
        self.client.decide.side_effect = None
        self.client.decide.return_value = Outcome(t.decision_id, "ok", "ok", answer)
        self.queue.run()
        self.assertEqual(self.s.poll(t).fallback_reason, "invalid")
        self.assertIsNone(t.result.agrees)

    def test_real_client_offline_failure(self):
        # End the actual TASK-022 path before any process, account or quota access.
        client = self.s.client = DecisionClient()
        with patch("src.codex_client.client.time", SimpleNamespace(monotonic=lambda: self.now)), \
                patch.object(client, "_connect", side_effect=OSError("offline")) as connect:
            t = self.ready()
            self.queue.run()
            connect.assert_called_once()
        d = self.s.poll(t)
        self.assertEqual((d.source, d.fallback_reason), ("fallback", "unavailable"))

    def test_parallel_workers_and_repaired_reason(self):
        barrier = Barrier(2, timeout=3)

        def local(*args):
            barrier.wait()
            return collect(*args)

        def reference(*args):
            barrier.wait()
            return self.exchange.return_value

        def verify(req, answer):
            return Answer(dict(answer.to_dict(), reason=req.facts[answer.fact_ids[0]].text))

        self.exchange.side_effect = reference
        with ThreadPoolExecutor(2) as workers, patch("src.decision.collect", local):
            self.s = Scheduler(self.client, workers, clock=lambda: self.now, verify=verify)
            t = self.start()
            t.ref_job.result(timeout=5)
            t.facts.result(timeout=5)
            self.s.poll(t)
            t.cloud.result(timeout=5)
            d = t.result or self.s.poll(t)
            self.assertEqual(d.source, "cloud")
            self.assertEqual(d.reason, t.request.facts[t.answer.fact_ids[0]].text)
            self.assertEqual(t.late, 0)

    def test_verifier_cannot_change_action(self):
        self.s.verify = lambda req, ans: Answer(dict(ans.to_dict(), action_id=req.akagi.action_id))
        t = self.ready()
        self.queue.run()
        self.assertEqual(self.s.poll(t).fallback_reason, "invalid")
        self.assertIsNone(t.answer)

    def test_tighter_deadline_never_extended(self):
        t = self.ready()
        self.start(deadline=13.5)
        self.start(deadline=18)
        self.now = 12
        self.assertEqual(self.s.poll(t).source, "fallback")
        self.queue.run()
        self.client.decide.assert_not_called()
        self.assertEqual(t.late, 0)

    def test_deadline_revised_during_inference(self):
        t = self.ready()
        observed = []

        def revise(*args, **kwargs):
            self.now = 11
            observed.append(self.start(deadline=12.25))
            observed.append(self.s.poll(t))
            return self.success(*args, **kwargs)

        self.client.decide.side_effect = revise
        self.queue.run()
        self.assertIs(observed[0], t)
        self.assertEqual(observed[1].source, "fallback")
        self.assertEqual(observed[1].action.tile, "9m")
        self.assertTrue(t.stop.is_set())
        self.assertEqual(t.late, 1)
        self.assertIsNone(self.s.poll(t))
        self.client.decide.assert_called_once()

    def test_agreement(self):
        t = self.ready()
        self.red = t.reference
        self.queue.run()
        self.assertTrue(self.s.poll(t).agrees)

    def test_invalid_action(self):
        t = self.ready()
        answer = Answer(dict(decision_id=t.decision_id, action_id="absent",
                             fact_ids=[], reason="invalid"))
        self.client.decide.side_effect = None
        self.client.decide.return_value = Outcome(t.decision_id, "ok", "ok", answer)
        self.queue.run()
        self.assertEqual(self.s.poll(t).source, "fallback")
        self.assertEqual(t.result.action, t.reference)

    def test_expired_short(self):
        t = self.start(deadline=11)
        self.queue.run()
        self.now = 11
        self.assertEqual(self.s.poll(t).source, "none")
        self.assertIsNone(t.cloud)

    def test_scoring(self):
        hand = "1m 2m 3m 4m 5m 6m 3p 4p 5p 6s 7s 8s 5z 5z".split()
        state = State(dict(self.state.to_dict(), hand=hand, draw="8s"))
        win = Action(dict(id="win", kind="tsumo", tile="8s", target=0))
        facts = collect(state, (win,), (), Events())
        self.assertIn("不含供托", facts["score.win"]["text"])
