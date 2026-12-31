import json
import unittest
from pathlib import Path

from src.domain import Action, Event, Request, State
from src.mahjong.risk import assess, risk_facts


def fixture():
    return json.loads(Path("contracts/example.json").read_text(encoding="utf8"))


def discard(tile, kind="discard"):
    return Action(dict(id=kind + tile, kind=kind, tile=tile, tsumogiri=tile == "9m"))


def event(seq, actor, kind, tile):
    payload = dict(tile=tile)
    if kind != "draw":
        payload["tsumogiri"] = False
    return Event(dict(match_id="test", hand_id="one", seq=seq, actor=actor,
                      kind=kind, payload=payload))


class TestRisk(unittest.TestCase):
    def setUp(self):
        self.s = fixture()["state"]
        self.s["riichi"] = [False] * 4

    def first(self, tile, events=()):
        return assess(State(self.s), [discard(tile)], events)[0]

    def test_contract(self):
        raw = fixture()
        facts = risk_facts(State(raw["state"]), map(Action, raw["actions"]))
        self.assertEqual(len(facts), 12)
        for key, fact in facts.items():
            self.assertEqual(key, f"risk.{fact.precision}.{fact.actor}.{fact.action_id}")
            self.assertNotIn("%", fact.text)
            self.assertEqual("危险度" in fact.text, fact.precision == "estimate")
            self.assertEqual("已确认现物" in fact.text, fact.precision == "exact")
        raw["facts"].update({key: f.to_dict() for key, f in facts.items()})
        req = Request.from_fixture(raw)
        self.assertEqual(req, Request.from_json(req.to_json()))

    def test_reserve_physical_and_order(self):
        self.s["discards"][1] = ["5m", "5z"]
        self.s["hand"][0] = "0m"
        actions = [discard("0m"), discard("5m", "riichi")]
        risks = assess(State(self.s), actions)
        self.assertEqual([r.actor for r in risks], [1, 2, 3] * 2)
        self.assertEqual(risks[0].evidence.reserve, ("5m", "5z", "5z"))
        self.assertEqual(risks[3].evidence.reserve, ("0m", "5z", "5z"))
        self.assertEqual(risks[1].evidence.reserve, ())
        self.assertEqual(risks[0].estimate.danger, "现物")
        self.assertEqual(risks[1].evidence.tile_bonus, 1)
        self.assertEqual(risks[4].evidence.tile_bonus, 0)
        self.s["hand"].reverse()
        self.assertEqual(assess(State(self.s), actions), risks)

    def test_two_sided_routes(self):
        self.s["discards"][1] = ["1m"]
        self.assertIn("仅部分两面受限", self.first("4m").estimate.reasons)
        self.s["discards"][2] = ["5m", "0m"]
        r = self.first("4m")
        self.assertEqual(r.evidence.walls, (("5m", 3),))
        self.assertIn("剩余两面受限", r.estimate.reasons)
        self.s["discards"][2].append("5m")
        r = self.first("4m")
        self.assertEqual(r.evidence.suji, ("1m",))
        self.assertEqual(r.evidence.walls, (("5m", 4),))
        self.assertEqual(r.estimate.danger, "低")
        self.assertFalse(r.evidence.genbutsu)

    def test_honor_and_draw(self):
        self.s["discards"][3] = ["5z"]
        r = self.first("5z")
        self.assertEqual((r.evidence.visible, r.evidence.walls, r.estimate.danger), (3, (), "低"))
        self.assertEqual(self.first("9m").evidence.visible, 1)

    def test_declaration_and_response_window(self):
        self.s.update(history_complete=True, riichi=[False, True, False, False])
        self.s["discards"][1] = ["3m"]
        self.s["discards"][2] = ["4m"]
        events = [event(1, 1, "riichi", "3m"), event(2, 2, "discard", "4m")]
        r = self.first("4m", iter(events))
        self.assertEqual(r.evidence.early, ("3m",))
        self.assertIn("宣言牌附近", r.estimate.reasons)
        self.assertEqual(r.estimate.danger, "高")
        events.append(event(3, 3, "draw", None))
        self.assertTrue(self.first("4m", events).evidence.genbutsu)
        self.s["history_complete"] = False
        r = self.first("4m", events)
        self.assertFalse(r.evidence.genbutsu)
        self.assertIsNone(r.evidence.declaration)
        self.assertIsNone(r.evidence.early)

    def test_points_and_unknowns(self):
        self.s.update(honba=3, sticks=4)
        a, b, c = assess(State(self.s), [discard("9m")])
        self.assertEqual(a.estimate.ron_points, (1000, 6400))
        self.assertEqual(c.estimate.ron_points, (1500, 9600))
        self.s["riichi"][1] = True
        self.assertEqual(self.first("9m").estimate.ron_points, (1000, 8000))
        self.s.update(dealer=None, riichi=None, dora_indicators=[None])
        self.s["hand"][0] = None
        r = self.first("9m")
        self.assertEqual(r.estimate.ron_points, (1000, 12000))
        self.assertIsNone(r.evidence.dealer)
        self.assertIsNone(r.evidence.riichi)
        self.assertFalse(r.evidence.indicators_known)

    def test_calls_and_flush(self):
        self.s["melds"][1] = [
            dict(kind="pon", tile="7p", consumed=["7p", "7p"], target=2),
            dict(kind="chi", tile="2p", consumed=["1p", "3p"], target=0)]
        self.s["discards"][2] = [dict(tile="7p", called_by=1)]
        self.s["discards"][0] = [dict(tile="2p", called_by=1)]
        self.s["history_complete"] = True
        self.s["hand"][0] = "7p"
        r, provider, _ = assess(State(self.s), [discard("7p")])
        self.assertEqual(r.evidence.visible, 4)
        self.assertTrue(provider.evidence.genbutsu)
        self.assertIn("疑似p染手", r.estimate.reasons)
        self.assertEqual(r.evidence.meld_bonus, 1)
        self.assertEqual(self.first("3p").estimate.ron_points, (3900, 12000))
        self.s["riichi"][1] = True
        with self.assertRaisesRegex(ValueError, "open_riichi"):
            self.first("3p")

    def test_ankan_and_wind_dora(self):
        self.s["melds"][1] = [dict(kind="ankan", consumed=["1z"] * 4)]
        self.s.update(dealer=1, dora_indicators=["4z"])
        r = self.first("9m")
        self.assertEqual((r.evidence.open_count, r.evidence.meld_bonus), (0, 4))
        self.assertEqual(r.estimate.ron_points, (18000, 24000))

    def test_known_fu_and_safe_scenario(self):
        self.s["melds"][1] = [dict(kind="ankan", consumed=["9s"] * 4)]
        self.s["discards"][1] = ["3p"]
        # 20 base + 10 closed ron + 32 terminal kan -> 70 fu.
        r = self.first("3p")
        self.assertEqual(r.estimate.ron_points, (2300, 8000))
        facts = risk_facts(State(self.s), [discard("3p")])
        self.assertIn("其他牌荣和", facts["risk.estimate.1.discard3p"].text)
        self.assertEqual(self.first("9m").estimate.ron_points, r.estimate.ron_points)

    def test_action_and_event_guards(self):
        state = State(self.s)
        self.assertFalse(assess(state, [Action(dict(id="p", kind="pass"))]))
        with self.assertRaisesRegex(ValueError, "duplicate_action_id"):
            assess(state, [discard("4m")] * 2)
        with self.assertRaisesRegex(ValueError, "hand_discard"):
            self.first("7z")
        with self.assertRaisesRegex(ValueError, "event_order"):
            self.first("9m", [event(0, 1, "draw", None), event(2, 2, "draw", None)])
        with self.assertRaisesRegex(ValueError, "private_draw"):
            self.first("9m", [event(0, 1, "draw", "5p")])
        with self.assertRaisesRegex(ValueError, "finished_hand"):
            self.first("9m", [Event(dict(match_id="x", hand_id="1", seq=0, actor=1,
                                         kind="ron", payload=dict(target=0)))])
