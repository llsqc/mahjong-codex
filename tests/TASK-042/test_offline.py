import unittest
from concurrent.futures import ThreadPoolExecutor
from dataclasses import replace
from hashlib import sha256
from threading import Event
from unittest.mock import Mock

from src.codex_client.client import Outcome
from src.decision.offline import Offline
from src.decision.verify import verify
from src.domain import Answer, Reference, State
from src.mahjong.actions import ActionRules, PassedWin, Window
from src.replay import Replay
from src.rules.match import Rules

RULES = ActionRules("fixture", "strict", "off")
MATCH = Rules(30000, 4, "negative", True, "tenpai", True, True, True,
              True, True, "leader", (0, 1, 2, 3))
DRAW = Window("draw", frozenset())


def reference(prefix, legal, **kwargs):
    key = legal.require_complete()[0].id
    return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))


def infer(req, legal, **kwargs):
    key = req.actions[-1].id
    return Outcome(req.decision_id, "ok", "ok", Answer(dict(
        decision_id=req.decision_id, action_id=key, fact_ids=["ukeire."+key],
        reason="999")), sent=True)


class Integration(unittest.TestCase):
    def setUp(self):
        hand = "1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split()
        opening = dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0,
                       kyotaku=0, scores=[25000]*4, dora_marker="2p",
                       tehais=[hand, [], [], []])
        draw = dict(type="tsumo", actor=0, pai="9m")
        self.rows = list(Replay("synthetic", 0, "east_only").play(
            [opening, draw, dict(type="end_kyoku"), dict(opening, honba=1), draw]))
        data = self.rows[0].opening.to_dict()
        self.before = State(dict(data, remaining=70, riichi=[False]*4,
                                 history_complete=True, rule_profile="fixture"))
        self.state = State(dict(self.before.to_dict(), hand=data["hand"]+["9m"],
                                draw="9m", remaining=69))
        self.ref = Mock(side_effect=reference)
        self.client = Mock()
        self.client.decide.side_effect = infer
        self.now = 10
        self.pool = self.enterContext(ThreadPoolExecutor(3))
        self.open()

    def open(self, verify=None):
        self.app = Offline("synthetic", self.ref, self.client, self.pool,
                           verify=verify, clock=lambda: self.now)
        self.addCleanup(self.app.close)
        self.app.update(self.rows[0])

    def start(self, state=None, **options):
        self.app.update(self.rows[1])
        return self.app.start(state or self.state, DRAW, RULES, started=10,
                              passed=PassedWin.CLEAR, **options)

    def pending(self, run):
        run.ticket.ref_job.result(5)
        run.ticket.facts.result(5)
        self.assertIsNone(self.app.poll(run))
        return run.ticket.cloud

    def finish(self, run):
        future = self.pending(run)
        future.exception(5)
        self.now += .125
        return self.app.poll(run)

    def test_hit_once_boundary_and_metrics(self):
        self.assertTrue(self.app.prepare(self.before, RULES).result(30))
        run = self.start(match_rules=MATCH)
        self.assertIs(run, self.start(match_rules=MATCH))
        d = self.finish(run)
        self.assertEqual(d.source, "cloud")
        self.assertNotIn("999", d.reason)
        self.assertIsNone(self.app.poll(run))
        self.ref.assert_called_once()
        self.client.decide.assert_called_once()
        req = self.client.decide.call_args.args[0]
        local = run.local
        self.assertTrue(local.cache_hit)
        self.assertEqual(local.analysis.result, run.ticket.legal)
        self.assertEqual(len(local.placements), 16)
        self.assertEqual(len(local.risks), 3*len(req.actions))
        self.assertEqual({local.memory.decision_id, local.decision_id, req.decision_id,
                          d.decision_id, req.akagi.decision_id}, {self.rows[1].decision_id})
        self.assertEqual(set(req.to_dict()), set(
            "schema_version decision_id mode play_style state actions facts akagi".split()))
        self.assertEqual(set(req.facts), set(local.analysis.defense) |
                         {"ukeire."+key for key in local.analysis.ukeire})
        row, = self.app.metrics.report()["decisions"]
        self.assertEqual(row["decision_id"], sha256(d.decision_id.encode()).hexdigest())
        self.assertEqual(row["ms"]["complete"], 125)
        self.assertTrue({"akagi", "local", "cloud", "validate"} <= row["ms"].keys())
        self.assertFalse(row["agrees"])
        self.assertNotIn("synthetic", str(row))

    def test_snapshot_miss_recomputes(self):
        self.app.prepare(self.before, RULES).result(30)
        state = State(dict(self.state.to_dict(), remaining=68))
        run = self.start(state)
        self.assertFalse(run.local.cache_hit)
        self.assertEqual(run.local.analysis.state, state)
        self.assertIsNone(run.local.placements)
        self.assertEqual(self.finish(run).source, "cloud")

    def test_missing_reference(self):
        self.ref.side_effect = None
        self.ref.return_value = None
        run = self.start()
        run.ticket.ref_job.result(5)
        self.assertEqual(self.app.poll(run).fallback_reason, "missing_reference")
        self.client.decide.assert_not_called()
        self.assertTrue(self.app.metrics.report()["decisions"][0]["missing_reference"])

    def test_incomplete_state(self):
        run = self.start(State(dict(self.state.to_dict(), remaining=None)))
        self.assertIsNone(run.local.analysis)
        self.assertIsNone(run.local.risks)
        self.assertIsNone(self.app.poll(run).action)
        self.ref.assert_not_called()
        self.client.decide.assert_not_called()

    def test_cancel_inflight_and_repeated_hand(self):
        entered, release = Event(), Event()
        self.addCleanup(release.set)

        def delayed(*args, **kwargs):
            entered.set()
            release.wait(5)
            return infer(*args, **kwargs)

        self.client.decide.side_effect = delayed
        old = self.start()
        future = self.pending(old)
        self.assertTrue(entered.wait(5))
        self.app.cancel()
        self.assertTrue(self.client.decide.call_args.kwargs["cancel"].is_set())
        self.assertIsNone(self.app.update(self.rows[2]))
        self.assertEqual(self.app.update(self.rows[3]).changed, ("opening",))
        self.app.update(self.rows[4])
        new = self.app.start(self.state, DRAW, RULES, started=10)
        release.set()
        future.result(5)
        self.assertIsNone(self.app.poll(old))
        self.assertFalse(new.local.cache_hit)
        self.assertEqual(self.finish(new).decision_id, self.rows[4].decision_id)
        first, second = self.app.metrics.report()["decisions"]
        self.assertEqual(first["error_code"], "cancelled")
        self.assertTrue(second["success"])
        with self.assertRaises(ValueError):
            self.app.update(self.rows[1])

    def test_real_verifier_replaces_unsupported_claims(self):
        self.app.close()
        callback = Mock(wraps=verify)
        self.open(callback)

        def misleading(req, legal, **kwargs):
            key = req.actions[-1].id
            return Outcome(req.decision_id, "ok", "ok", Answer(dict(
                decision_id=req.decision_id, action_id=key, fact_ids=["ukeire."+key],
                reason="三家现物，多99张进张，领先99999点")), sent=True)

        self.client.decide.side_effect = misleading
        run = self.start()
        decision = self.finish(run)
        callback.assert_called_once()
        req, answer = callback.call_args.args
        self.assertEqual(decision.source, "cloud")
        self.assertEqual(decision.action.id, answer.action_id)
        self.assertNotEqual(decision.reason, answer.reason)
        self.assertEqual(decision.reason, req.facts[answer.fact_ids[0]].text)
        self.assertIsNone(self.app.poll(run))

    def test_verify_repair(self):
        def repair(req, answer):
            return Answer(dict(answer.to_dict(), reason=req.facts[answer.fact_ids[0]].text))
        self.open(repair)
        run = self.start()
        d = self.finish(run)
        self.assertEqual(d.source, "cloud")
        self.assertIn("向听", d.reason)

    def test_reject_verifier_action_change(self):
        self.open(lambda req, ans: Answer(dict(ans.to_dict(), action_id=req.actions[0].id)))
        self.assertEqual(self.finish(self.start()).source, "fallback")

    def test_stale_reference(self):
        self.ref.side_effect = lambda p, *a, **kw: reference(replace(p, hand_id="9"), *a, **kw)
        run = self.start()
        run.ticket.ref_job.result(5)
        self.assertIsNone(self.app.poll(run).action)
        self.client.decide.assert_not_called()

    def test_prepared_branch_does_not_cross_hand(self):
        self.app.prepare(self.before, RULES).result(30)
        for row in self.rows[1:]:
            self.app.update(row)
        run = self.app.start(self.state, DRAW, RULES, started=10, passed=PassedWin.CLEAR)
        self.assertFalse(run.local.cache_hit)
        self.assertEqual(self.finish(run).source, "cloud")

    def test_no_history_summary_or_guessed_placement(self):
        self.app.update(replace(self.rows[1], source_seq=3))
        run = self.app.start(self.state, DRAW, RULES, started=10, match_rules=Rules())
        self.assertIsNone(run.local.memory)
        self.assertIsNone(run.local.placements)
        self.assertEqual(self.finish(run).source, "cloud")

    def test_unknown_fact_rejected_before_verifier(self):
        def bad(*args, **kwargs):
            out = infer(*args, **kwargs)
            out.answer = Answer(dict(out.answer.to_dict(), fact_ids=["risk.private"]))
            return out
        verify = Mock()
        self.open(verify)
        self.client.decide.side_effect = bad
        d = self.finish(self.start())
        self.assertEqual(d.source, "fallback")
        self.assertNotIn("999", d.reason)
        verify.assert_not_called()

    def test_expiry_no_display(self):
        run = self.start()
        self.pending(run).result(5)
        self.now = 15
        self.assertIsNone(self.app.poll(run).action)
        row, = self.app.metrics.report()["decisions"]
        self.assertTrue(row["timeout"])
        self.assertFalse(row["expired_display"])

    def test_invalid_event_rejected(self):
        p = self.rows[1]
        other = type(p.events[0])(dict(p.events[0].to_dict(), actor=1))
        with self.assertRaises(ValueError):
            self.app.update(replace(p, events=(other,)))
        self.ref.assert_not_called()

    def test_cancel_precompute(self):
        self.app.prepare(self.before, RULES)
        self.app.cancel()
        run = self.start()
        self.assertFalse(run.local.cache_hit)
        self.assertEqual(self.finish(run).source, "cloud")

    def test_rejected_verification_uses_local_reason(self):
        self.open(lambda req, ans: None)
        d = self.finish(self.start())
        self.assertEqual((d.source, d.fallback_reason), ("fallback", "invalid"))
        self.assertEqual(d.action, d.reference)
        self.assertNotIn("999", d.reason)

    def test_same_id_changed_input(self):
        run = self.start()
        with self.assertRaises(ValueError):
            self.start(State(dict(self.state.to_dict(), remaining=68)))
        self.assertEqual(self.finish(run).source, "cloud")
        self.client.decide.assert_called_once()
