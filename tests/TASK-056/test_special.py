import json
import unittest
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from unittest.mock import Mock

from src.codex_client.client import Outcome
from src.decision.facts import collect
from src.decision.offline import Offline
from src.decision.verify import verify
from src.domain import Answer, Reference, Request, State
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.replay import Replay

RULES = ActionRules("fixture", "strict", "off")
HAND = "1m 2m 3m 4m 5m 6m 3p 4p 5p 6s 7s 5z 5z".split()


def snapshot(hand=HAND, incoming="8s", **changes):
    data = json.loads(Path("contracts/example.json").read_text(encoding="utf8"))["state"]
    data.update(hand=hand, draw=None, discards=[[], [], [], [incoming] if incoming else []],
                riichi=[False]*4, remaining=60, history_complete=True, rule_profile="fixture")
    return State(dict(data, **changes))


def request(state, buttons, tile="8s", eligible=True):
    window = (Window("discard", frozenset(buttons.split()), 3, tile) if tile else
              Window("draw", frozenset(buttons.split())))
    legal = enumerate_actions(state, window, RULES, passed=PassedWin.CLEAR,
                              eligible=lambda *_: eligible)
    actions = legal.require_complete()
    key = actions[0].id
    req = Request(dict(schema_version=1, decision_id="offline/1/1", mode="deep",
                       state=state.to_dict(), actions=[a.to_dict() for a in actions],
                       facts=collect(state, actions, (), None),
                       akagi=dict(decision_id="offline/1/1", action_id=key, ranked=[key])))
    req.validate_complete(actions)
    return req


def move(req, kind, tile=None):
    return next(a for a in req.actions if a.kind == kind and (not tile or a.tile == tile))


def fake(req, action, keys=None):
    return Answer(dict(decision_id=req.decision_id, action_id=action.id,
                       fact_ids=keys if keys is not None else ["special."+action.id],
                       reason="必有役且绝对安全"*10))


class Special(unittest.TestCase):
    def checked(self, req, kind, tile=None):
        action = move(req, kind, tile)
        raw = fake(req, action)
        self.assertEqual(len(raw.reason), 80)
        result = verify(req, raw)
        self.assertEqual(result.fact_ids, raw.fact_ids)
        fact = req.facts[result.fact_ids[0]]
        self.assertEqual((fact.actor, fact.action_id, fact.precision, fact.text),
                         (req.state.self, action.id, "exact", result.reason))
        self.assertNotIn("必有役", result.reason)
        self.assertLessEqual(len(result.reason), 80)
        self.assertIs(verify(req, result), result)
        return result.reason

    def test_ron_declined_by_call_or_pass(self):
        req = request(snapshot(), "pass ron chi")
        for kind in ("chi", "pass"):
            self.assertIn("临时振听，自己下次摸牌前不能荣和", self.checked(req, kind))
        self.assertIn("6s、7s吃座位3的8s", self.checked(req, "chi"))
        locked = request(snapshot(riichi=[True, False, False, False]), "ron pass")
        self.assertIn("立直振听，本局不能再荣和", self.checked(locked, "pass"))
        data = locked.to_dict()
        data["state"]["riichi"][0] = None
        unknown = State(data["state"])
        data["facts"] = collect(unknown, locked.actions, (), None)
        self.assertIn("期限未确认", self.checked(Request(data), "pass"))

    def test_no_ron_no_assumed_consequence(self):
        for req in (request(snapshot(), "chi pass", eligible=False),
                    request(snapshot(discards=[["0s"], [], [], ["8s"]]), "chi pass")):
            self.assertIn("保留门前", self.checked(req, "pass"))
            for kind in ("chi", "pass"):
                self.assertNotIn("振听", self.checked(req, kind))

    def test_pon_and_kans(self):
        hand = "0m 5m 5m 1p 3p 4p 6p 1s 2s 4s 7s 2z 3z".split()
        req = request(snapshot(hand, "5m"), "pon daiminkan pass", "5m")
        self.assertIn("0m、5m、5m大明杠", self.checked(req, "daiminkan"))
        for action in req.actions:
            if action.kind == "pon":
                self.assertIn("、".join(action.consumed)+"碰", verify(req, fake(req, action)).reason)
        req = request(snapshot(hand+["5m"], None, draw="5m"), "ankan pass", None)
        self.assertIn("不改变门前", self.checked(req, "ankan"))
        self.assertNotIn("振听", self.checked(req, "pass"))
        group = dict(kind="pon", consumed=["5m", "5m"], target=3, tile="5m")
        state = snapshot(hand[3:]+["0m"], draw="0m", melds=[[group], [], [], []],
                         discards=[[], [], [], [dict(tile="5m", called_by=0)]])
        self.assertIn("用手中0m给原碰", self.checked(request(state, "kakan", None), "kakan"))

    def test_exact_pair_and_own_river(self):
        state = snapshot(HAND+["9m"], None, draw="9m", discards=[["0s"], [], [], []])
        req = request(state, "riichi", None)
        for kind, text in (("riichi", "选择立直"), ("discard", "选择默听")):
            reason = self.checked(req, kind, "9m")
            self.assertIn(text, reason)
            self.assertIn("自舍0s命中待牌", reason)
        discard = move(req, "discard", "9m")
        self.assertNotIn("special."+discard.id, collect(state, (discard,), (), None))

    def test_identity_and_new_discard(self):
        for draw in ("0m", "5m"):
            state = snapshot(HAND+[draw], None, draw=draw)
            req = request(state, "riichi", None)
            drawn = next(a for a in req.actions if a.kind == "discard" and a.tsumogiri)
            cut = next(a for a in req.actions if a.kind == "riichi" and a.tile == "5m"
                       and not a.tsumogiri)
            facts = collect(state, (drawn, cut), (), None)
            self.assertFalse(any(k.startswith("special.") for k in facts))
            raw = fake(req, drawn, ["special."+cut.id, "special."+drawn.id])
            result = verify(req, raw)
            self.assertEqual(result.fact_ids, ("special."+drawn.id,))
            self.assertIn("摸切"+draw, result.reason)
        state = snapshot(HAND+["8s"], None, draw="8s")
        req = request(state, "riichi", None, eligible=False)
        self.assertIn("自舍8s命中待牌", self.checked(req, "discard", "8s"))

    def test_pass_without_alternative_has_no_evidence(self):
        req = request(snapshot(), "chi pass ron")
        action = move(req, "pass")
        self.assertEqual(collect(req.state, (action,), (), None), {})

    def test_tamper_and_cross_action(self):
        req = request(snapshot(), "chi pass ron")
        action = move(req, "pass")
        raw = fake(req, action, ["special."+move(req, "chi").id])
        self.assertEqual(verify(req, raw).fact_ids, ("special."+action.id,))
        for change in (dict(text="可获役满"), dict(actor=1), dict(precision="estimate"),
                       dict(action_id=move(req, "chi").id)):
            data = req.to_dict()
            data["facts"]["special."+action.id].update(change)
            self.assertIsNone(verify(Request(data), raw))
        with self.assertRaises(ValueError):
            Answer(dict(raw.to_dict(), reason=raw.reason+"。"))

    def test_offline_delivery(self):
        rows = [dict(type="start_kyoku", bakaze="E", kyoku=1, oya=3, honba=0,
                     kyotaku=0, scores=[25000]*4, dora_marker="2p",
                     tehais=[HAND[:-2]+["P", "P"], [], [], []]),
                dict(type="tsumo", actor=3, pai="?"),
                dict(type="dahai", actor=3, pai="8s", tsumogiri=True)]

        def reference(prefix, legal, **kwargs):
            key = legal.require_complete()[0].id
            return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))

        def infer(req, legal, **kwargs):
            req.validate_complete(legal.require_complete())
            raw = fake(req, move(req, "pass"), ["special."+move(req, "chi").id])
            return Outcome(req.decision_id, "ok", "ok", raw, sent=True)

        pool = self.enterContext(ThreadPoolExecutor(3))
        client = Mock()
        client.decide.side_effect = infer
        app = Offline("synthetic", reference, client, pool, verify=verify, clock=lambda: 10.125)
        self.addCleanup(app.close)
        for prefix in Replay("synthetic", 0, "hanchan").play(rows):
            app.update(prefix)
        run = app.start(snapshot(remaining=69), Window("discard", frozenset({"chi", "pass", "ron"}),
                        3, "8s"), RULES, started=10, passed=PassedWin.CLEAR, eligible=lambda *_: True)
        t = run.ticket
        t.ref_job.result(5)
        t.facts.result(5)
        self.assertIsNone(app.poll(run))
        t.cloud.result(5)
        result = app.poll(run)
        self.assertIsNone(app.poll(run))
        client.decide.assert_called_once()
        self.assertEqual(result.decision_id, prefix.decision_id)
        self.assertEqual((result.source, result.action.kind), ("cloud", "pass"))
        self.assertEqual(t.answer.fact_ids, ("special."+result.action.id,))
        self.assertIn("临时振听", result.reason)
        self.assertNotIn("必有役", result.reason)
        self.assertEqual(set(t.stages), {"akagi", "local", "cloud", "validate"})
