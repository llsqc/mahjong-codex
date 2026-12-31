import json
import unittest
from concurrent.futures import ThreadPoolExecutor, wait
from pathlib import Path
from unittest.mock import Mock, patch

from src.codex_client.client import Outcome
from src.decision import Scheduler
from src.decision.verify import verify
from src.domain import Answer, Reference, Request, State
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.replay import Replay


def reply(req, action, keys, text):
    return Answer(dict(decision_id=req.decision_id, action_id=action,
                       fact_ids=keys, reason=text))


class Verification(unittest.TestCase):
    def setUp(self):
        fixture = json.loads(Path("contracts/example.json").read_text(encoding="utf8"))
        self.data = Request.from_fixture(fixture).to_dict()
        self.fact = dict(actor=0, action_id="a", precision="exact",
                         text="舍牌后向听数为0，改善牌中未见8张（含他家暗手等）。")
        self.data["facts"]["ukeire.a"] = self.fact
        self.req = Request(self.data)

    def test_score_income_does_not_certify_gap(self):
        self.data["state"]["hand"][9:11] = ["7m", "8m"]
        self.data["actions"][1] = dict(id="b", kind="tsumo", target=0, tile="9m")
        income = "单家和牌收入8000点（不含供托）。"
        self.data["facts"]["score.b"] = dict(self.fact, action_id="b", text=income)
        req = Request(self.data)
        ans = reply(req, "b", ["score.b"], "领先8000点。")
        self.assertEqual(verify(req, ans), reply(req, "b", ["score.b"], income))

    def test_invalid_envelope(self):
        for fields in (dict(decision_id="sample/1/9"), dict(action_id="x"),
                       dict(fact_ids=["ukeire.a", "missing"])):
            ans = reply(self.req, "a", [], "错误")
            self.assertIsNone(verify(self.req, Answer(dict(ans.to_dict(), **fields))))

    def test_no_safe_source(self):
        for change in (dict(actor=1), dict(action_id="b"), dict(action_id=None),
                       dict(precision="estimate"), dict(text="错"*81)):
            with self.subTest(change=change):
                self.data["facts"]["ukeire.a"] = dict(self.fact, **change)
                req = Request(self.data)
                self.assertIsNone(verify(req, reply(req, "a", ["f1", "ukeire.a"], "现物")))

    def test_defense_actor_must_match(self):
        self.data["facts"] = {"defense.2.a": dict(self.fact, actor=1)}
        req = Request(self.data)
        self.assertIsNone(verify(req, reply(req, "a", ["defense.2.a"], "现物")))

    def test_empty_citations_and_mixed_legacy(self):
        for keys in ([], ["f1", "ukeire.a"]):
            ans = reply(self.req, "a", keys, self.fact["text"] + "领先八千点。")
            self.assertEqual(verify(self.req, ans),
                             reply(self.req, "a", ["ukeire.a"], self.fact["text"]))


class Scheduled(unittest.TestCase):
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
        actions = self.legal.require_complete()
        self.move = next(a for a in actions if a.tile == "0m")
        self.ref = next(a for a in actions if a.tile == "9m")
        self.key = "ukeire." + self.move.id
        self.defense = "defense.1." + self.move.id

    def decide(self, key, reason):
        def simulate(req, legal, **kwargs):
            text = reason or req.facts[key].text
            self.original = reply(req, self.move.id, [key] if key else [], text)
            return Outcome(req.decision_id, "ok", "ok", self.original, sent=True)

        ref = Reference(dict(decision_id=self.prefix.decision_id,
                             action_id=self.ref.id, ranked=[self.ref.id]))
        client = Mock()
        client.decide.side_effect = simulate
        with patch("src.decision.akagi.decide", return_value=ref), ThreadPoolExecutor(2) as pool:
            scheduler = Scheduler(client, pool, clock=lambda: 10.25, verify=verify)
            ticket = scheduler.start(self.prefix, self.state, self.legal, started=10)
            ticket.ref_job.result(timeout=5)
            self.assertIsNone(scheduler.poll(ticket))
            self.assertFalse(wait([ticket.cloud], timeout=10).not_done)
            result = scheduler.poll(ticket)
            self.assertIsNone(scheduler.poll(ticket))
        client.decide.assert_called_once()
        self.assertEqual(result.decision_id, self.prefix.decision_id)
        self.assertEqual(set(ticket.stages), {"akagi", "local", "cloud", "validate"})
        return ticket, result

    def check_reason(self, key, reason, expected):
        ticket, result = self.decide(key, reason)
        self.assertEqual((result.source, result.action), ("cloud", self.move))
        text = ticket.request.facts[expected].text
        self.assertEqual(result.reason, text)
        self.assertEqual(ticket.answer, reply(ticket.request, self.move.id, [expected], text))
        if reason:
            self.assertNotIn(reason, result.reason)
        return ticket

    def test_false_genbutsu(self):
        ticket = self.check_reason(self.defense, "对座位1是现物。", self.defense)
        self.assertIn("未确认现物", ticket.answer.reason)

    def test_false_ukeire_difference(self):
        self.check_reason(self.key, "比打九万多进张99张。", self.key)

    def test_false_score_gap(self):
        self.check_reason(self.key, "落后上家８０００点。", self.key)

    def test_other_action_even_if_exact_quote(self):
        self.check_reason("ukeire." + self.ref.id, None, self.key)

    def test_correct_quote(self):
        ticket = self.check_reason(self.defense, None, self.defense)
        self.assertIs(ticket.answer, self.original)

    def test_rejected_answer_uses_reference(self):
        with patch("src.decision.collect", return_value={}):
            ticket, result = self.decide(None, "现物")
        self.assertIsNone(ticket.answer)
        self.assertEqual((result.source, result.action, result.fallback_reason),
                         ("fallback", self.ref, "invalid"))
        self.assertNotIn("现物", result.reason)
