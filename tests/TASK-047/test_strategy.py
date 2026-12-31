import json
import unittest
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from unittest.mock import Mock

from src.codex_client.client import Outcome
from src.decision.facts import collect
from src.decision.offline import Offline
from src.decision.verify import verify
from src.domain import Answer, Event, Reference, Request, State
from src.mahjong.actions import ActionRules, PassedWin, Window
from src.replay import Replay


def reply(req, keys, text="比打六索多进张99张，三家现物。", action="a"):
    return Answer(dict(decision_id=req.decision_id, action_id=action,
                       fact_ids=keys, reason=text))


class Strategy(unittest.TestCase):
    def setUp(self):
        fixture = json.loads(Path("contracts/example.json").read_text(encoding="utf8"))
        self.data = Request.from_fixture(fixture).to_dict()
        self.data["state"].update(riichi=[False, True, True, None],
                                  discards=[[], ["9m"], ["2s"], []])
        self.refresh()

    def refresh(self):
        req = Request(self.data)
        self.facts = collect(req.state, req.actions, (), None)
        self.data["facts"] = self.facts
        self.req = Request(self.data)

    def test_exact_joint_reason_and_reverification(self):
        keys = ["defense.1.a", "ukeire.a"]
        result = verify(self.req, reply(self.req, keys))
        self.assertEqual(result, reply(self.req, keys,
            "打出9m后向听数为0，改善牌中未见8张（含他家暗手等）。"
            "对座位1（已立直）现物（该家曾舍同种牌），可防该家荣和。"))
        self.assertIs(verify(self.req, result), result)

    def test_never_transfer_safety_or_copy_comparisons(self):
        for text in ("对座位2是现物。", "比打六索少一向听，多８张进张。", "牌山还剩99张。", "错"*80):
            with self.subTest(text=text):
                keys = ["ukeire.a", "defense.2.a"]
                result = verify(self.req, reply(self.req, keys, text))
                self.assertEqual(result, reply(self.req, keys,
                    "打出9m后向听数为0，改善牌中未见8张（含他家暗手等）。"
                    "对座位2（已立直）未确认现物，仍需防范荣和。"))
        with self.assertRaises(ValueError):
            reply(self.req, [], "错"*81)

    def test_cross_action_and_cross_actor(self):
        self.facts["defense.2.a"]["actor"] = 1
        req = Request(self.data)
        result = verify(req, reply(req, ["ukeire.b", "defense.2.a", "ukeire.a"]))
        self.assertEqual(result, reply(req, ["ukeire.a"], req.facts["ukeire.a"].text))

    def test_forged_local_claims_are_not_quoted(self):
        for key, old, new in (("defense.2.a", "未确认现物", "现物（该家曾舍同种牌）"),
                              ("defense.1.a", "座位1", "座位2"),
                              ("defense.1.a", "9m", "6s"),
                              ("ukeire.a", "8张", "88张")):
            with self.subTest(key=key):
                fact = self.facts[key]
                fake = fact["text"].replace(old, new)
                req = Request(dict(self.data, facts={key: dict(fact, text=fake)}))
                self.assertIsNone(verify(req, reply(req, [key], fake)))

    def test_no_combination_without_two_exact_citations(self):
        self.facts["defense.1.a"]["precision"] = "estimate"
        req = Request(self.data)
        for keys in ([], ["ukeire.a"], ["ukeire.a", "defense.1.a"]):
            self.assertEqual(verify(req, reply(req, keys)),
                             reply(req, ["ukeire.a"], req.facts["ukeire.a"].text))
        self.assertIsNone(verify(req, reply(req, ["missing"])))

    def test_post_riichi_pass_requires_missing_event_prefix(self):
        self.data["state"].update(history_complete=True, riichi=[False, True, False, False],
                                  discards=[[], ["2s"], ["9m"], ["3s"]])
        req = Request(self.data)
        events = [Event(dict(match_id="sample", hand_id="1", seq=i, actor=i, kind=kind,
                             payload=dict(tile=tile, tsumogiri=False)))
                  for i, kind, tile in [(1, "riichi", "2s"), (2, "discard", "9m"),
                                        (3, "discard", "3s")]]
        facts = collect(req.state, req.actions, events, None)
        self.assertIn("立直后同种牌已通过", facts["defense.1.a"]["text"])
        req = Request(dict(self.data, facts=facts))
        result = verify(req, reply(req, ["ukeire.a", "defense.1.a"]))
        self.assertEqual(result, reply(req, ["ukeire.a"], req.facts["ukeire.a"].text))

    def test_overflow_keeps_one_whole_quote(self):
        keys = ["ukeire.a", "defense.1.a", "defense.2.a", "defense.3.a"]
        result = verify(self.req, reply(self.req, keys))
        self.assertEqual(result, reply(self.req, ["ukeire.a"], self.req.facts["ukeire.a"].text))

    def test_riichi_preserves_red_identity(self):
        self.data["state"]["hand"][-1] = self.data["state"]["draw"] = "0m"
        self.data["state"]["discards"][1] = ["5m"]
        self.data["actions"][0].update(kind="riichi", tile="0m")
        self.refresh()
        result = verify(self.req, reply(self.req, ["ukeire.a", "defense.1.a"]))
        self.assertIn("立直打出0m", result.reason)
        self.assertIn("可防该家荣和", result.reason)


class OfflineStrategy(unittest.TestCase):
    def test_once_with_different_reference(self):
        hand = "1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split()
        rows = [dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0,
                     kyotaku=0, scores=[25000]*4, dora_marker="2p",
                     tehais=[hand, [], [], []]), dict(type="tsumo", actor=0, pai="9m")]
        opening, draw = Replay("synthetic", 0, "east_only").play(rows)
        data = opening.opening.to_dict()
        state = State(dict(data, hand=data["hand"]+["9m"], draw="9m", remaining=69,
                           riichi=[False]*4, history_complete=True, rule_profile="fixture"))

        def reference(prefix, legal, **kwargs):
            key = legal.require_complete()[0].id
            return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))

        def infer(req, legal, **kwargs):
            key = req.actions[-1].id
            ans = reply(req, ["ukeire."+key, "defense.2."+key], action=key)
            return Outcome(req.decision_id, "ok", "ok", ans, sent=True)

        client = Mock()
        client.decide.side_effect = infer
        pool = self.enterContext(ThreadPoolExecutor(3))
        app = Offline("synthetic", reference, client, pool, verify=verify, clock=lambda: 10.125)
        self.addCleanup(app.close)
        app.update(opening)
        app.update(draw)
        run = app.start(state, Window("draw", frozenset()), ActionRules("fixture", "strict", "off"),
                        started=10, passed=PassedWin.CLEAR)
        t = run.ticket
        t.ref_job.result(5)
        t.facts.result(5)
        self.assertIsNone(app.poll(run))
        t.cloud.result(5)
        decision = app.poll(run)
        self.assertIsNone(app.poll(run))
        client.decide.assert_called_once()
        self.assertEqual(decision.decision_id, draw.decision_id)
        self.assertEqual(decision.source, "cloud")
        self.assertEqual(decision.action, t.request.actions[-1])
        self.assertNotEqual(decision.action.id, t.request.akagi.action_id)
        self.assertEqual(decision.reason, t.answer.reason)
        self.assertIn("含他家暗手等", decision.reason)
        self.assertIn("对座位2（未立直）未确认现物", decision.reason)
        self.assertNotIn("99", decision.reason)
        self.assertLessEqual(len(decision.reason), 80)
        self.assertEqual(len(t.answer.fact_ids), 2)
        self.assertEqual(set(t.stages), {"akagi", "local", "cloud", "validate"})
        row, = app.metrics.report()["decisions"]
        self.assertEqual(row["ms"]["complete"], 125)
