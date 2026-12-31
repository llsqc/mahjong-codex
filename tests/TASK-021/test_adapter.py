import json
import sys
import threading
import time
import unittest
from dataclasses import replace
from unittest.mock import patch

from src import akagi
from src.domain import Action, Event, State
from src.mahjong.actions import ActionRules, PassedWin, Result, Window, enumerate_actions
from src.replay import Replay

HAND = "1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split()
RULES = ActionRules("fixture", "strict", "off")
DRAW = dict(type="tsumo", actor=0, pai="9m")


def opening(wind="E", seat=0):
    hands = [["?"] * 13 for _ in range(4)]
    hands[seat] = HAND
    return dict(type="start_kyoku", bakaze=wind, kyoku=1, oya=0, honba=0,
                kyotaku=0, scores=[25000]*4, dora_marker="2p", tehais=hands)


def fixture():
    return list(Replay("case", 0, "east_only").play([opening(), DRAW]))[-1]


def legal(p):
    data = p.opening.to_dict()
    data.update(history_complete=True, remaining=69, riichi=[False]*4, rule_profile="fixture")
    if p.opening.self == 0:
        if len(p.events) > 1:
            data.update(remaining=65, discards=[["9m"], ["8p"], ["8s"], ["1z"]])
        data["hand"].append("9m")
        data["draw"] = "9m"
        window = Window("draw", frozenset())
    else:
        data["discards"][0].append("5m")
        window = Window("discard", frozenset({"chi", "pass"}), 0, "5m")
    return enumerate_actions(State(data), window, RULES, passed=PassedWin.CLEAR)


def reply(p, *moves):
    return json.dumps(dict(decision_id=p.decision_id, first=moves[0], ranked=moves))


class Simulated(unittest.TestCase):
    def setUp(self):
        self.p = fixture()
        self.actions = legal(self.p)
        self.move = dict(kind="discard", tile="9m", tsumogiri=True)

    def error(self, code, p=None, actions=None, **kw):
        p = p or self.p
        with self.assertRaisesRegex(akagi.AdapterError, "^" + code + "$"):
            akagi.decide(p, p.decision_id, actions or self.actions, **kw)

    def test_subset_red_and_duplicates(self):
        red = dict(kind="discard", tile="0m", tsumogiri=False)
        actions = self.actions.require_complete()
        with patch.object(akagi, "_exchange", return_value=reply(self.p, red, red, self.move)):
            ref = akagi.decide(self.p, self.p.decision_id, self.actions)
        self.assertEqual([next(a.tile for a in actions if a.id == i) for i in ref.ranked],
                         ["0m", "9m"])
        self.assertEqual(ref.action_id, ref.ranked[0])
        self.assertLess(len(ref.ranked), len(actions))

    def test_invalid_first_never_promotes_second(self):
        for bad in (dict(self.move, tile="5m", tsumogiri=False), None, dict(kind="pass")):
            with patch.object(akagi, "_exchange", return_value=reply(self.p, bad, self.move)):
                self.error("invalid")
        with patch.object(akagi, "_exchange", return_value=reply(self.p, self.move, None)):
            self.assertEqual(len(akagi.decide(self.p, self.p.decision_id, self.actions).ranked), 1)

    def test_chi_variant_with_red(self):
        rows = [opening(seat=1), DRAW, dict(type="dahai", actor=0, pai="6m", tsumogiri=False)]
        p = list(Replay("chi", 1).play(rows))[-1]
        move = dict(kind="chi", tile="6m", target=0)
        actions = Result(tuple(Action(dict(move, id=name, consumed=tiles))
                               for name, tiles in [("low", ["4m", "0m"]),
                                                   ("middle", ["0m", "7m"])]), ())
        with patch.object(akagi, "_exchange", return_value=reply(
                p, dict(move, consumed=["7m", "0m"]), dict(move, consumed=["5m", "4m"]))):
            self.assertEqual(akagi.decide(p, p.decision_id, actions).ranked, ("middle",))

    def test_ambiguous_riichi(self):
        move = dict(kind="riichi", tile="9m")
        actions = Result(tuple(Action(dict(move, id=str(x), tsumogiri=x))
                               for x in (True, False)), ())
        with patch.object(akagi, "_exchange", return_value=reply(self.p, move)):
            self.error("invalid", actions=actions)

    def test_number_and_protocol(self):
        with self.assertRaisesRegex(akagi.AdapterError, "invalid"):
            akagi.decide(self.p, "case/2/1", self.actions)
        for raw in ("bad", "{}", reply(replace(self.p, source_seq=8), self.move),
                    json.dumps(dict(decision_id=self.p.decision_id, first=self.move,
                                    ranked=[dict(kind="pass")]))):
            with patch.object(akagi, "_exchange", return_value=raw):
                self.error("invalid")
        with patch.object(akagi, "_exchange", return_value='{"error":"unsupported"}'):
            self.error("unsupported")

    def test_incomplete_duplicate_and_terminal(self):
        self.error("invalid", actions=replace(self.actions, reasons=("history",)))
        self.error("invalid", actions=replace(self.actions, actions=self.actions.actions * 2))
        self.error("invalid", replace(self.p, ended=True))
        self.error("invalid", replace(self.p, hand_id="2"))

    def test_gap_and_private_draw(self):
        for seq, tile in ((2, None), (0, None), (1, "1p")):
            draw = Event(dict(self.p.events[0].to_dict(), seq=seq, actor=1,
                              payload=dict(tile=tile)))
            self.error("invalid", replace(self.p, events=(*self.p.events, draw),
                                           source_seq=4))

    def test_marker_order_and_mask(self):
        rows = [opening(seat=1), DRAW, dict(type="reach", actor=0),
                dict(type="dahai", actor=0, pai="5mr", tsumogiri=False),
                dict(type="reach_accepted", actor=0), dict(type="dora", dora_marker="C"),
                dict(type="tsumo", actor=1, pai="5pr")]
        p = list(Replay("case", 1).play(rows))[-1]
        out = list(akagi._rows(p))
        self.assertEqual([r["type"] for r in out[1:]], [r["type"] for r in rows])
        self.assertEqual(out[2]["pai"], "?")
        self.assertEqual(out[1]["tehais"][0], ["?"] * 13)
        self.assertEqual(out[-1]["pai"], "0p")
        self.assertEqual(out[-2]["dora_marker"], "7z")

    def test_deadline_and_cancel(self):
        with patch.object(akagi.time, "monotonic", side_effect=[0, 0, 0, 2]), \
                patch.object(akagi, "_exchange", return_value=reply(self.p, self.move)):
            self.error("timeout")
        signal = threading.Event()
        signal.set()
        self.error("cancelled", cancel=signal)

    def test_cancel_inflight(self):
        signal = threading.Event()
        exchange = akagi._exchange

        def run(command, payload, remaining):
            with patch.object(signal, "is_set", return_value=True):
                return exchange([sys.executable, "-c", "import time; time.sleep(10)"],
                                payload, remaining)

        with patch.object(akagi, "_exchange", run):
            self.error("cancelled", cancel=signal)

    def test_wrong_win_context(self):
        win = Action(dict(id="w", kind="tsumo", target=0, tile="1m"))
        with patch.object(akagi, "_exchange", return_value=reply(
                self.p, dict(kind="tsumo", target=0))):
            self.error("invalid", actions=Result((win,), ()))

    def test_process_failure_and_retry(self):
        exchange = akagi._exchange
        for script, code in [("import os;os._exit(2)", "unavailable"),
                             ("import time;time.sleep(10)", "timeout"),
                             ("print('bad')", "invalid")]:
            def run(command, payload, remaining):
                return exchange([sys.executable, "-c", script], payload, remaining)
            with patch.object(akagi, "_exchange", run):
                self.error(code, timeout_ms=200 if code == "timeout" else 3000)
        self.error("unavailable", worker="scratch/missing-worker.exe")
        with patch.object(akagi, "_exchange", return_value=reply(self.p, self.move)):
            self.assertEqual(akagi.decide(self.p, self.p.decision_id, self.actions).decision_id,
                             self.p.decision_id)


@unittest.skipUnless(akagi.WORKER.exists(), "build akagi-worker first")
class NativeCPU(unittest.TestCase):
    def run_case(self, p):
        actions = legal(p)
        start = time.monotonic()
        ref = akagi.decide(p, p.decision_id, actions, timeout_ms=5000)
        print(p.decision_id, p.opening.match_format, p.opening.round_wind,
              round(1000 * (time.monotonic() - start)), ref.ranked)
        self.assertEqual(ref.decision_id, p.decision_id)
        self.assertTrue(set(ref.ranked) <= {a.id for a in actions.require_complete()})
        return ref.ranked

    def test_multiple_hands_and_reset(self):
        east = self.run_case(fixture())
        rows = [opening(), DRAW, dict(type="end_kyoku"), opening("S"), DRAW]
        replay = Replay("long", 0, "hanchan")
        checkpoints = list(replay.play(rows))
        self.assertEqual(east, self.run_case(checkpoints[1]))
        self.run_case(checkpoints[-1])
        replay.reset()
        self.assertEqual(east, self.run_case(list(replay.play(rows[:2]))[-1]))

    def test_restore_next_turn(self):
        rows = [opening(), DRAW, dict(type="dahai", actor=0, pai="9m", tsumogiri=True)]
        for actor, tile in enumerate(("8p", "8s", "E"), 1):
            rows.extend([dict(type="tsumo", actor=actor, pai="?"),
                         dict(type="dahai", actor=actor, pai=tile, tsumogiri=True)])
        p = list(Replay("restore", 0, "east_only").play([*rows, DRAW]))[-1]
        actions = legal(p)
        gap = replace(p, events=p.events[:2] + p.events[3:])
        with self.assertRaisesRegex(akagi.AdapterError, "invalid"):
            akagi.decide(gap, gap.decision_id, actions)
        with self.assertRaisesRegex(akagi.AdapterError, "unavailable"):
            akagi.decide(p, p.decision_id, actions, worker="scratch/missing.exe")
        self.run_case(p)

    def test_opponent_draw_and_chi_window(self):
        rows = [opening(seat=1), DRAW, dict(type="dahai", actor=0, pai="5m", tsumogiri=False)]
        self.run_case(list(Replay("call", 1, "hanchan").play(rows))[-1])
