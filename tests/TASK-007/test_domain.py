import json
import unittest
from pathlib import Path

from src.codex_client import probe
from src.domain import (Action, Answer, Event, Frame, Observation, Request,
                        State, Tile, event_prefix)


class DomainTests(unittest.TestCase):
    def setUp(self):
        path = Path(__file__).resolve().parents[2] / "contracts/example.json"
        self.fixture = json.loads(path.read_text(encoding="utf8"))
        self.s = self.fixture["state"]

    def roundtrip(self, obj):
        self.assertEqual(type(obj).from_json(obj.to_json()), obj)

    def test_fixture_and_probe(self):
        self.fixture["deadline_ms"] = 5
        req = Request.from_fixture(self.fixture)
        self.roundtrip(req)
        data, _ = probe.request()
        self.assertEqual(req.to_dict(), data)
        ans = Answer(self.fixture["answer"])
        self.roundtrip(ans)
        req.validate_answer(ans)
        probe.validate(ans.to_dict(), req.to_dict())
        with self.assertRaises(ValueError):
            Request(self.fixture)

    def test_tiles(self):
        for suit in "mps":
            self.assertEqual(Tile("0" + suit).base, "5" + suit)
            self.assertNotEqual(Tile("0" + suit), Tile("5" + suit))
        for bad in (None, {}, 1, "0z", "8z", "5mr", "５p", "1m\n", "?"):
            with self.assertRaises(ValueError):
                Tile(bad)

    def test_count(self):
        self.s["hand"][:3] = ["0m", "5m", "5m"]
        self.s["draw"] = "0m"
        self.roundtrip(State(self.s))
        self.s["discards"][2].append("5m")
        with self.assertRaises(ValueError):
            State(self.s)

    def test_bad_state(self):
        for key, bad in (("scores", [0] * 3), ("dealer", True), ("self", 4),
                         ("hand", ["1m"] * 15), ("hand", self.s["hand"][:12]),
                         ("draw", "1z"), ("round_wind", "east"), ("round_number", 0),
                         ("remaining", 71), ("sticks", -1), ("honba", 1.0),
                         ("history_complete", 1), ("riichi", [0] * 4),
                         ("melds", [[]] * 3), ("discards", [None] * 4),
                         ("dora_indicators", ["7z"] * 6), ("opponent_hand", [])):
            with self.subTest(key=key), self.assertRaises(ValueError):
                State(dict(self.s, **{key: bad}))

    def test_unknown_and_immutability(self):
        self.s.update(match_format="unknown", round_number=None, round_wind=None,
                      dealer=None, history_complete=False, riichi=[None] * 4)
        self.s["scores"][2] = None
        self.s["hand"][0] = None
        req = Request.from_fixture(self.fixture)
        self.roundtrip(req)
        self.assertEqual(req.state.to_dict(), self.s)
        with self.assertRaises(ValueError):
            req.validate_complete(req.actions)
        self.s["hand"].clear()
        req.to_dict()["state"]["hand"].clear()
        self.assertEqual(len(req.state.hand), 14)
        with self.assertRaises(AttributeError):
            req.state.hand = ()
        with self.assertRaises(TypeError):
            req.facts["f1"] = "x"

    def test_discard_identity(self):
        for kind in ("discard", "riichi"):
            action = dict(id="r", kind=kind, tile="9m")
            with self.assertRaises(ValueError):
                Action(action)
            state = State(self.s)
            state.validate_action(Action(dict(action, tsumogiri=True)))
            with self.assertRaises(ValueError):
                state.validate_action(Action(dict(action, tsumogiri=False)))
            self.s["hand"][0] = "9m"
            State(self.s).validate_action(Action(dict(action, tsumogiri=False)))
            self.s["hand"][0] = "1m"

    def test_chi_variants(self):
        self.s["hand"].pop()
        self.s["draw"] = None
        self.s["hand"][7] = "0m"
        self.s["discards"][3] = ["4m"]
        state = State(self.s)
        base = dict(kind="chi", target=3, tile="4m")
        variants = [["2m", "3m"], ["3m", "5m"], ["5m", "6m"], ["0m", "6m"]]
        actions = [Action(dict(base, id=str(i), consumed=v)) for i, v in enumerate(variants)]
        for a in actions:
            state.validate_action(a)
        self.assertEqual(len({a.signature() for a in actions}), 4)
        self.assertEqual(actions[0].signature(),
                         Action(dict(base, id="x", consumed=["3m", "2m"])).signature())
        for change in (dict(target=2), dict(consumed=["2m", "3p"]),
                       dict(consumed=["5m", "7m"]), dict(tile="4z", consumed=["2z", "3z"])):
            with self.assertRaises(ValueError):
                state.validate_action(Action(dict(actions[0].to_dict(), **change)))

    def test_called_and_kakan(self):
        self.s["hand"] = self.s["hand"][:11]
        self.s.update(draw="5m", history_complete=True)
        group = dict(kind="pon", tile="0m", target=2, consumed=["5m", "5m"])
        self.s["melds"][0].append(group)
        self.s["discards"][2].append(dict(tile="0m", called_by=0))
        added = dict(kind="kakan", tile="5m", consumed=["0m", "5m", "5m"])
        State(self.s).validate_action(Action(dict(added, id="a")))
        with self.assertRaises(ValueError):
            State(self.s).validate_action(Action(dict(added, id="a", consumed=["5m"] * 3)))
        self.s["hand"].remove("5m")
        self.s["draw"] = None
        self.s["melds"][0] = [dict(added, target=2)]
        self.roundtrip(State(self.s))
        self.s["discards"][2] = ["0m"]
        with self.assertRaises(ValueError):
            State(self.s)

    def test_kan_win_pass(self):
        self.s["hand"][:3] = ["5m", "5m", "0m"]
        state = State(self.s)
        state.validate_action(Action(dict(id="a", kind="ankan", consumed=["0m"] + ["5m"] * 3)))
        state.validate_action(Action(dict(id="t", kind="tsumo", target=0)))
        self.s["hand"].pop(2)
        self.s["draw"] = None
        self.s["discards"][1] = ["0m"]
        state = State(self.s)
        for d in (dict(kind="pass"), dict(kind="ron", target=1),
                  dict(kind="daiminkan", tile="0m", target=1, consumed=["5m"] * 3)):
            state.validate_action(Action(dict(id="x", **d)))
        with self.assertRaises(ValueError):
            state.validate_action(Action(dict(id="x", kind="pon", tile="5m",
                                              target=1, consumed=["5m", "0m"])))

    def test_independent_set_and_ranking(self):
        req = Request.from_fixture(self.fixture)
        extra = Action(dict(kind="discard", id="c", tile="1m", tsumogiri=False))
        legal = (*req.actions, extra)
        with self.assertRaises(ValueError):
            req.validate_complete(legal)
        self.fixture["actions"].append(extra.to_dict())
        req = Request.from_fixture(self.fixture)
        req.validate_complete(legal)
        with self.assertRaises(ValueError):
            req.validate_complete(legal, require_full_ranking=True)
        with self.assertRaises(ValueError):
            req.validate_complete((*legal[:2], Action(dict(extra.to_dict(), tile="2m"))))

    def test_reference(self):
        for change in (dict(decision_id="old"), dict(ranked=["b"]), dict(ranked=[]),
                       dict(ranked=["a", "a"]), dict(ranked=["a", "x"]),
                       dict(probabilities={"a": True}), dict(probabilities={"x": 0.1})):
            with self.assertRaises(ValueError):
                Request.from_fixture(dict(self.fixture, akagi=dict(self.fixture["akagi"], **change)))

    def test_facts_and_answers(self):
        self.fixture.pop("play_style")
        fact = dict(text="合成", actor=3, action_id="a", precision="estimate")
        self.fixture["facts"]["f1"] = fact
        req = Request.from_fixture(self.fixture)
        self.assertEqual(req.play_style, "balanced")
        self.roundtrip(req)
        fact["action_id"] = "bad"
        with self.assertRaises(ValueError):
            Request.from_fixture(self.fixture)
        for change in (dict(decision_id="stale"), dict(action_id="z"), dict(reason=" "),
                       dict(reason="x" * 81), dict(fact_ids=["bad"]), dict(source="model")):
            with self.assertRaises(ValueError):
                req.validate_answer(Answer(dict(self.fixture["answer"], **change)))

    def test_event_order_and_visibility(self):
        data = dict(match_id="m", hand_id="h", actor=1, kind="draw", seq=1, payload={"tile": None})
        first = Event(data)
        second = Event(dict(data, seq=2, kind="discard", payload=dict(tile="0p", tsumogiri=True)))
        self.roundtrip(first)
        self.roundtrip(second)
        self.assertEqual(event_prefix([first, second], 0), (first, second))
        for change in (dict(seq=1), dict(seq=3), dict(hand_id="h2"), dict(payload={"tile": "1m"}),
                       dict(payload={"tile": None, "future": 1}), dict(kind="unknown")):
            with self.assertRaises(ValueError):
                event_prefix([first, Event(dict(data, seq=2) | change)], 0)

    def test_local_values(self):
        Frame(1, 2, (-2, 0, 1, 1), 96, True, b"123")
        with self.assertRaises(ValueError):
            Frame(1, 2, (0, 0, 1, 1), 96, False, b"123")
        self.roundtrip(Observation(dict(frame_seq=1, region="hand", value=None,
                                        confidence=0.1, calibration_id="c")))

    def test_malformed(self):
        for raw in ('{"id":"a","id":"b","kind":"pass"}', 'null', '[]', '{'):
            with self.assertRaises(ValueError):
                Action.from_json(raw)
        for change in (dict(schema_version=True), dict(actions=[]), dict(mode="fast"),
                       dict(actions=self.fixture["actions"] * 2), dict(akagi=None),
                       dict(decision_id=[]), dict(actions=[None]), dict(facts={"f": []})):
            with self.assertRaises(ValueError):
                Request.from_fixture(dict(self.fixture, **change))

    def test_partial_bot_signature(self):
        from src.domain import match_signature
        sig = dict(kind="riichi", tile="0m")
        a = Action(dict(sig, id="a", tsumogiri=True))
        b = Action(dict(sig, id="b", tsumogiri=False))
        self.assertEqual(match_signature(sig, [a]), a)
        for bad in (sig, dict(sig, tile="5m"), dict(sig, id="a"), dict(kind="kita")):
            with self.assertRaises(ValueError):
                match_signature(bad, [a, b])
        pon = dict(kind="pon", target=1, tile="5p", consumed=["0p", "5p"])
        legal = Action(dict(pon, id="p", consumed=["5p", "0p"]))
        self.assertEqual(match_signature(pon, [legal]), legal)

    def test_incoming_identity(self):
        self.s["draw"] = None
        self.s["hand"].pop()
        self.s["discards"][3].append("0m")
        call = dict(id="a", kind="chi", target=3, consumed=["3m", "4m"])
        State(self.s).validate_action(Action(dict(call, tile="0m")))
        with self.assertRaises(ValueError):
            State(self.s).validate_action(Action(dict(call, tile="5m")))

    def test_unknown_style_and_bad_numbers(self):
        req = Request.from_fixture(dict(self.fixture, play_style="future"))
        self.assertEqual(req.play_style, "balanced")
        with self.assertRaises(ValueError):
            Request.from_json(req.to_json().replace('"balanced"', 'NaN'))
        with self.assertRaises(ValueError):
            Request.from_fixture(dict(self.fixture, play_style={}))
