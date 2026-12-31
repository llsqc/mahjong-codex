import json
import unittest

from bench import cases, sample
from src.codex_client.client import _params
from src.codex_client.compact import restore, serialize, verify
from src.decision.facts import collect
from src.domain import Answer, Request, State
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions


class Compact(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.samples = {c.decision_id.split("/")[0]: sample(c) for c in cases()
                       if c.name in ("red", "narrow", "direct")}
        cls.req, cls.legal = cls.samples["east_only-red"]

    def test_round_trip_and_mock_answer(self):
        self.assertEqual(len(self.samples), 6)
        for name, (req, legal) in self.samples.items():
            with self.subTest(name=name):
                params = _params(req, "offline")
                raw = params["input"][0]["text"]
                self.assertEqual(serialize(req, legal), raw)
                text = serialize(req, legal, compact=True)
                self.assertLess(len(text.encode()), len(raw.encode()))
                result = verify(text, req, legal)
                self.assertEqual(result.actions, req.actions)
                self.assertEqual(result.akagi, req.akagi)
                self.assertEqual(result.facts, req.facts)
                self.assertEqual(_params(result, "offline"), params)
                self.assertTrue(any(k.startswith("endgame.") for k in req.facts))
                self.assertEqual({f.precision for f in req.facts.values()}, {"estimate", "exact"})
                if name.endswith("red"):
                    for prefix in ("defense.", "ukeire.", "special.", "endgame.standing."):
                        self.assertTrue(any(k.startswith(prefix) for k in result.facts))
                # Cite an action omitted from the mock Akagi ranking.
                key, fact = next((k, f) for k, f in result.facts.items()
                                 if f.action_id and f.action_id not in result.akagi.ranked)
                answer = Answer(dict(decision_id=result.decision_id, action_id=fact.action_id,
                                     fact_ids=[key], reason="合成引用"))
                req.validate_answer(answer)
                self.assertEqual(req.facts[key].action_id, answer.action_id)

    def test_fallback_and_fixture_boundary(self):
        req, legal = self.samples["hanchan-direct"]
        data = dict(req.to_dict(), facts={"old": "短文本"}, deadline_ms=123456789,
                    answer={"reason": "PRIVATE_ANSWER"})
        clean = Request.from_fixture(data)
        text = serialize(clean, legal, compact=True)
        self.assertEqual(text, _params(clean, "offline")["input"][0]["text"])
        self.assertEqual(verify(text, clean, legal), clean)
        self.assertNotIn("PRIVATE_ANSWER", text)
        self.assertNotIn("deadline_ms", text)

    def test_mixed_order_falls_back(self):
        data = self.req.to_dict()
        key = next(iter(data["facts"]))
        data["facts"][key] = dict(reversed(data["facts"][key].items()))
        req = Request(data)
        text = serialize(req, self.legal, compact=True)
        self.assertEqual(text, serialize(req, self.legal))
        verify(text, req, self.legal)

    def test_no_hidden_inputs(self):
        data = dict(self.req.to_dict(), deadline_ms=99, answer="PRIVATE_ANSWER")
        with self.assertRaises(ValueError):
            serialize(data, self.legal, compact=True)
        text = serialize(Request.from_fixture(data), self.legal, compact=True)
        for marker in ("PRIVATE_ANSWER", "deadline_ms", "strategy", "opponent_hand", "future"):
            self.assertNotIn(marker, text)
        for path, key in [([], "events"), (["state"], "opponent_hand"),
                          (["akagi"], "future"), (["facts", next(iter(data["facts"]))], "hidden")]:
            dirty = self.req.to_dict()
            value = dirty
            for part in path:
                value = value[part]
            value[key] = "PRIVATE"
            with self.assertRaises(ValueError):
                Request.from_fixture(dirty)

    def test_red_consumption_and_legacy(self):
        data = self.req.state.to_dict()
        data.update(hand="0m 5m 5m 1p 3p 4p 6p 1s 2s 4s 7s 2z 3z".split(), draw=None,
                    discards=[[], [], [], ["5m"]], riichi=[False]*4)
        state = State(data)
        window = Window("discard", frozenset({"pon", "daiminkan", "pass"}), 3, "5m")
        def moves():
            return enumerate_actions(state, window, ActionRules("quality", "strict", "off"),
                                     passed=PassedWin.CLEAR).require_complete()
        actions = moves()
        facts = collect(state, actions, (), None)
        facts.update(old="旧事实", general=dict(actor=None, action_id=None, precision="estimate",
                                               text="全局"))
        key = actions[0].id
        req = Request(dict(schema_version=1, decision_id="calls/2/1", mode="deep", state=data,
                           facts=facts, actions=[a.to_dict() for a in actions],
                           akagi=dict(decision_id="calls/2/1", action_id=key, ranked=[key])))
        legal = moves()
        text = serialize(req, legal, compact=True)
        self.assertIn("compact", json.loads(text))
        result = verify(text, req, legal)
        self.assertEqual({tuple(sorted(a.consumed)) for a in result.actions if a.kind == "pon"},
                         {("0m", "5m"), ("5m", "5m")})

    def test_corrupt_or_stale(self):
        text = serialize(self.req, self.legal, compact=True)
        with self.assertRaises(ValueError):
            serialize(self.req, self.legal[:-1], compact=True)
        for bad in (text.replace('"compact":1', '"compact":1,"compact":1'),
                    text.replace('"compact":1', '"compact":2'),
                    text.replace(self.req.decision_id, "other/1/1")):
            with self.assertRaises(ValueError):
                verify(bad, self.req, self.legal)
        for mutation in ("columns", "width", "actor", "ref", "hidden", "swap", "drop", "citation"):
            with self.subTest(mutation=mutation), self.assertRaises(ValueError):
                envelope = json.loads(text)
                req = envelope["request"]
                rows = req["actions"]["rows"]
                fact = next(iter(req["facts"]["rows"].values()))
                if mutation == "columns":
                    req["facts"]["columns"].reverse()
                elif mutation == "width":
                    fact.append(None)
                elif mutation == "actor":
                    fact[req["facts"]["columns"].index("actor")] = 3
                elif mutation == "ref":
                    req["akagi"]["decision_id"] = "other/1/1"
                elif mutation == "hidden":
                    req["state"]["future"] = "PRIVATE"
                elif mutation == "swap":
                    rows[0][0], rows[1][0] = rows[1][0], rows[0][0]
                elif mutation == "drop":
                    rows.pop(0)
                else:
                    idx = req["facts"]["columns"].index("action_id")
                    fact[idx] = rows[-1][0] if fact[idx] != rows[-1][0] else rows[0][0]
                verify(json.dumps(envelope), self.req, self.legal)
