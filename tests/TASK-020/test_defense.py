import json
from pathlib import Path
import unittest

from src.domain import Action, Event, Request, State
from src.mahjong.defense import defense_facts, opponents, visible_counts


def fixture():
    return json.loads(Path("contracts/example.json").read_text(encoding="utf8"))


def snapshot(**changes):
    return State(dict(fixture()["state"], **changes))


def event(seq, actor, tile, kind="discard"):
    payload = dict(tile=tile)
    if kind != "draw":
        payload["tsumogiri"] = False
    return Event(dict(match_id="m", hand_id="h", seq=seq, actor=actor,
                      kind=kind, payload=payload))


class DefenseTests(unittest.TestCase):
    def test_red_identity_and_request(self):
        data = fixture()
        data["state"]["hand"][0] = "0m"
        data["state"]["discards"][1] = ["5m"]
        actions = [Action(dict(id=i, kind=k, tile=t, tsumogiri=False))
                   for i, k, t in (("a", "discard", "0m"), ("b", "riichi", "5m"))]
        state = State(data["state"])
        facts = defense_facts(state, actions)
        self.assertEqual(len(facts), 6)
        for action in actions:
            fact = facts["defense.1." + action.id]
            self.assertEqual((fact.actor, fact.action_id, fact.precision), (1, action.id, "exact"))
            self.assertIn("舍" + action.tile, fact.text)
            self.assertIn("可见3张", fact.text)
            self.assertIn("该家曾舍", fact.text)
            self.assertIn("未确认现物", facts["defense.2." + action.id].text)
        data.update(actions=[a.to_dict() for a in actions],
                    facts={k: v.to_dict() for k, v in facts.items()})
        request = Request.from_fixture(data)
        self.assertEqual(Request.from_json(request.to_json()), request)

    def test_suji_and_wall_do_not_prove_genbutsu(self):
        state = snapshot(self=2, discards=[["4m"], [], [], []],
                         melds=[[], [], [], [dict(kind="ankan", consumed=["2z"] * 4)]],
                         dora_indicators=["3m"] * 3)
        players = opponents(state)
        self.assertEqual([p.actor for p in players], [0, 1, 3])
        self.assertEqual(visible_counts(state)["3m"], 4)
        self.assertEqual(visible_counts(state)["2z"], 4)
        for p in players:
            self.assertFalse(p.genbutsu("1m"))
            self.assertFalse(p.genbutsu("7m"))
            self.assertFalse(p.genbutsu("2z"))

    def test_called_and_draw_count_once(self):
        state = snapshot(history_complete=True,
                         discards=[[], [dict(tile="0p", called_by=2)], [], []],
                         melds=[[], [], [dict(kind="chi", target=1, tile="0p",
                                               consumed=["4p", "6p"])], []])
        source, caller, _ = opponents(state)
        self.assertEqual(source.river, ("0p",))
        self.assertTrue(source.genbutsu("5p"))
        self.assertFalse(caller.genbutsu("5p"))
        counts = visible_counts(state)
        self.assertEqual((counts["9m"], counts["0p"], counts["5p"], sum(counts.values())),
                         (1, 1, 1, 18))

    def test_missing_river_kakan_source(self):
        state = snapshot(history_complete=False, hand=[None] * 14, draw=None,
                         dora_indicators=[None], melds=[[], [], [], [
                             dict(kind="kakan", target=2, tile="5s",
                                  consumed=["0s", "5s", "5s"])]])
        _, source, caller = opponents(state)
        self.assertTrue(source.genbutsu("0s"))
        self.assertEqual(source.river, ())
        self.assertFalse(caller.genbutsu("5s"))
        self.assertEqual(visible_counts(state), {"0s": 1, "5s": 3})

    def test_action_validation(self):
        request = Request.from_fixture(fixture())
        with self.assertRaisesRegex(ValueError, "duplicate_action_id"):
            defense_facts(request.state, request.actions * 2)
        with self.assertRaisesRegex(ValueError, "hand_discard"):
            defense_facts(request.state, [Action(dict(id="x", kind="discard",
                                                      tile="0p", tsumogiri=False))])
        self.assertEqual(defense_facts(request.state, [Action(dict(id="x", kind="pass"))]), {})


class TimingTests(unittest.TestCase):
    def setUp(self):
        self.events = [
            event(7, 3, "1z"), event(8, 0, "2z"), event(9, 1, "3z", "riichi"),
            event(10, 2, "0s", "riichi"), event(11, 3, "4z"),
        ]
        self.data = dict(history_complete=True, riichi=[False, True, True, False],
                         discards=[["2z"], ["3z"], ["0s"], ["1z", "4z"]])

    def test_independent_riichi_boundaries(self):
        state = snapshot(**self.data)
        a, b, c = opponents(state, self.events + [event(12, 0, "9m", "draw")])
        self.assertEqual(a.passed, {"5s", "4z"})
        self.assertEqual(b.passed, {"4z"})
        self.assertFalse(c.passed)
        self.assertFalse(a.genbutsu("1z"))
        self.assertTrue(b.genbutsu("5s"))
        self.assertFalse(b.genbutsu("3z"))

    def test_last_discard_pending_even_with_one_pass(self):
        skip = Event(dict(match_id="m", hand_id="h", seq=12, actor=1, kind="pass", payload={}))
        for events in (self.events, self.events + [skip]):
            a, b, _ = opponents(snapshot(**self.data), events)
            self.assertFalse(a.genbutsu("4z"))
            self.assertFalse(b.genbutsu("4z"))

    def test_call_closes_window(self):
        payload = dict(target=3, tile="4z", consumed=["4z", "4z"])
        call = Event(dict(match_id="m", hand_id="h", seq=12, actor=0, kind="pon",
                          payload=payload))
        self.data["discards"][3][-1] = dict(tile="4z", called_by=0)
        state = snapshot(**self.data, hand=[None] * 11, draw=None,
                         melds=[[dict(kind="pon", **payload)], [], [], []])
        a, b, c = opponents(state, self.events + [call])
        self.assertTrue(all(p.genbutsu("4z") for p in (a, b, c)))
        self.assertEqual(visible_counts(state)["4z"], 3)

    def test_reject_unrelated_call(self):
        payload = dict(target=3, tile="4z", consumed=["4z", "4z"])
        call = Event(dict(match_id="m", hand_id="h", seq=12, actor=0, kind="pon",
                          payload=payload))
        with self.assertRaisesRegex(ValueError, "call_mismatch"):
            opponents(snapshot(**self.data), self.events + [call])

    def test_unknown_history_or_flags(self):
        for changes in (dict(history_complete=False), dict(history_complete=None),
                        dict(riichi=None), dict(riichi=[False, None, True, False])):
            state = snapshot(**(self.data | changes))
            a = opponents(state, self.events)[0]
            self.assertTrue(a.genbutsu("3z"))
            self.assertFalse(a.genbutsu("0s"))
        self.assertFalse(opponents(snapshot(**self.data))[0].passed)

    def test_reject_misaligned_history(self):
        state = snapshot(**self.data)
        for events, reason in [(self.events[1:], "river_mismatch"),
                               (self.events + self.events[-1:], "event_order"),
                               (self.events + [event(12, 2, "6z", "draw")], "private_draw")]:
            with self.assertRaisesRegex(ValueError, reason):
                opponents(state, events)
        self.data["riichi"][1] = False
        with self.assertRaisesRegex(ValueError, "riichi_conflict"):
            opponents(snapshot(**self.data), self.events)
