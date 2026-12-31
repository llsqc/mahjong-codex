"""Synthetic, clock-controlled joins. No client or file input."""
import unittest
from dataclasses import replace

from src.decision.unified import Snapshot
from src.domain import Action, Reference, State
from src.mahjong.actions import ActionRules, Result, Window
from src.replay import Replay
from src.web.match import Matcher


DRAW = dict(type="tsumo", actor=0, pai="5mr")
DROP = dict(type="dahai", actor=0, pai="5mr", tsumogiri=True)
OTHER = dict(type="dahai", actor=3, pai="5m", tsumogiri=False)
DISCARD = dict(kind="discard", tile="0m", tsumogiri=True)
PASS = dict(kind="pass")
NONE = dict(type="none")


def turn_for(event=DRAW, *moves, before=(), match="synthetic"):
    replay = Replay(match, 0, "east_only")
    replay.append(dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0,
                       kyotaku=0, dora_marker="P", tehais=[["1p", "2p", "3p", "4p",
                       "5p", "6p", "7p", "8p", "9p", "E", "S", "W", "N"], [], [], []]))
    for raw in before:
        replay.append(raw)
    p = replay.append(event)
    last = p.events[-1]
    state = p.opening.to_dict()
    if last.kind == "draw":
        state["draw"] = last.payload["tile"]
        state["hand"].append(state["draw"])
        window = Window("draw", frozenset())
    elif last.actor == 0:
        window = Window("after_call", frozenset())
    else:
        phase = "discard" if last.kind == "riichi" else last.kind
        tile = last.payload["consumed"][0] if phase == "ankan" else last.payload["tile"]
        window = Window(phase, frozenset(), last.actor, tile)
    snapshot = Snapshot(p, State(state), window, ActionRules("synthetic", "strict", "off"))
    actions = tuple(Action(dict(id=f"a{i}", **m)) for i, m in enumerate(moves or [DISCARD]))
    return dict(prefix=p, snapshot=snapshot, legal=Result(actions, ()), deadline=5)


class MatchTest(unittest.TestCase):
    def setUp(self):
        self.matcher = Matcher()
        self.seq = 0
        self.turn = turn_for()

    def feed(self, data, turn, now=1, stamp=0, **kw):
        self.seq += 1
        kind = "mjai_event" if "event" in data else "bot_reaction"
        row = dict(kind=kind, epoch=1, seq=self.seq, live=True, seen=now,
                   data=dict(kind=kind, ts_ms=stamp, **data))
        row.update(kw)
        return self.matcher.feed(row, turn=turn, now=now)

    def event(self, turn, event=DRAW, **kw):
        return self.feed(dict(event=event), turn, **kw)

    def reply(self, turn, trigger=DRAW, action=DROP, seat=0, **kw):
        return self.feed(dict(trigger=trigger, action=action, actor_id=seat), turn, **kw)

    def check_join(self, event, action, turn, expected="a0"):
        self.matcher.reset()
        self.assertIsNone(self.event(turn, event))
        ref = self.reply(turn, event, action)
        if expected is None:
            self.assertIsNone(ref)
        else:
            self.assertEqual(ref, Reference(dict(decision_id=turn["prefix"].decision_id,
                                                 action_id=expected, ranked=[expected])))
        self.assertIsNone(self.reply(turn, event, action))

    def test_single_and_nonfirst(self):
        self.check_join(DRAW, DROP, turn_for(DRAW, dict(kind="pass"), DISCARD), "a1")

    def test_early_exact_duplicate(self):
        self.assertIsNone(self.reply(None))
        self.assertIsNone(self.reply(None))
        self.assertEqual(self.event(self.turn, now=1.49).action_id, "a0")
        self.assertIsNone(self.reply(self.turn, now=1.5))

    def test_early_expiry_conflict_and_intervening_event(self):
        for case in ("expiry", "conflict", "event", "reset", "epoch", "history", "gap"):
            with self.subTest(case=case):
                self.matcher.reset()
                self.assertIsNone(self.reply(None, live=case != "history"))
                if case == "conflict":
                    self.reply(None, action=NONE)
                if case == "event":
                    self.event(None, OTHER)
                if case == "reset":
                    self.matcher.reset()
                if case == "gap":
                    self.seq += 1
                self.assertIsNone(self.event(self.turn, now=1.5 if case == "expiry" else 1,
                                             epoch=2 if case == "epoch" else 1))

    def test_repeated_draw_even_after_reset(self):
        self.event(self.turn)
        second = turn_for(DRAW, before=[DRAW, DROP])
        for reset in (False, True):
            if reset:
                self.matcher.reset()
            self.event(second)
            self.assertIsNone(self.reply(second))

    def test_same_tile_distinct_discard(self):
        changed = dict(OTHER, tsumogiri=True)
        turn = turn_for(changed, PASS, before=[OTHER])
        self.event(None, OTHER)
        self.event(turn, changed)
        self.assertIsNone(self.reply(turn, OTHER, NONE))
        self.assertEqual(self.reply(turn, changed, NONE).action_id, "a0")

    def repeated_turn(self):
        draw = dict(DRAW, pai="5m")
        play = dict(DROP, pai="5m")
        discard = dict(DISCARD, tile="5m")
        first = turn_for(draw, discard)
        self.event(first, draw, stamp=100)
        self.assertIsNotNone(self.reply(first, draw, play, stamp=101))
        self.event(None, play, stamp=105)
        return turn_for(draw, discard, before=[draw, play]), draw, play

    def test_repeat_stale_reply_does_not_consume_new_window(self):
        turn, draw, play = self.repeated_turn()
        self.matcher.cancel()
        self.event(turn, draw, stamp=300)
        self.assertIsNone(self.reply(turn, draw, play, stamp=101))
        self.assertIsNone(self.reply(turn, draw, play, stamp=299))
        ref = self.reply(turn, draw, play, stamp=300)
        self.assertEqual(ref.decision_id, turn["prefix"].decision_id)
        self.assertIsNone(self.reply(turn, draw, play, stamp=301))

    def test_repeat_early_reply_with_current_stamp(self):
        turn, draw, play = self.repeated_turn()
        self.assertIsNone(self.reply(None, draw, play, stamp=302))
        ref = self.event(turn, draw, stamp=300, now=1.2)
        self.assertEqual(ref.decision_id, turn["prefix"].decision_id)

    def test_repeat_old_early_reply_is_not_carried_forward(self):
        turn, draw, play = self.repeated_turn()
        self.reply(None, draw, play, stamp=101)
        self.assertIsNone(self.event(turn, draw, stamp=300))
        self.assertIsNotNone(self.reply(turn, draw, play, stamp=301))

    def test_repeat_requires_progress_and_previous_completion(self):
        for fault in ("no_discard", "unresolved", "clock", "reset"):
            with self.subTest(fault=fault):
                self.matcher.reset()
                turn, draw, play = self.repeated_turn()
                before = [draw, play]
                if fault == "no_discard":
                    before = [draw]
                if fault == "unresolved":
                    self.event(turn, draw, stamp=200)
                    self.event(None, play, stamp=210)
                    before *= 2
                if fault == "reset":
                    self.matcher.reset()
                turn = turn_for(draw, dict(DISCARD, tile="5m"), before=before)
                self.event(turn, draw, stamp=101 if fault == "clock" else 300)
                self.assertIsNone(self.reply(turn, draw, play, stamp=301))

    def test_wrong_seat_and_trigger(self):
        self.event(self.turn)
        for trigger, seat in [(dict(DRAW, actor=1), 0), (dict(DRAW, pai="5m"), 0), (DRAW, 1)]:
            self.assertIsNone(self.reply(self.turn, trigger, seat=seat))
        self.assertEqual(self.reply(self.turn).action_id, "a0")

    def test_cancel_late_stale_cross_turn(self):
        for case in ("cancel", "late", "cross", "reset", "changed", "epoch", "history",
                     "historical_reply", "reorder", "nan", "different_legal"):
            with self.subTest(case=case):
                self.matcher.reset()
                self.event(self.turn, live=case != "history")
                if case == "cancel":
                    self.reply(None)
                if case == "cross":
                    self.event(None, OTHER)
                if case == "reset":
                    self.matcher.reset()
                turn = self.turn
                if case == "changed":
                    turn = turn_for(match="new")
                if case == "different_legal":
                    turn = turn_for(DRAW, PASS, DISCARD)
                now = {"late": 5, "nan": float("nan")}.get(case, 1)
                self.assertIsNone(self.reply(turn, now=now, epoch=2 if case == "epoch" else 1,
                                             seq=self.seq if case == "reorder" else self.seq + 1,
                                             live=case != "historical_reply"))

    def test_bad_snapshot_incomplete_duplicate_signature(self):
        t = self.turn
        for turn in (dict(t, snapshot=turn_for(match="other")["snapshot"]),
                     dict(t, legal=replace(t["legal"], reasons=("unknown",))),
                     turn_for(DRAW, DISCARD, DISCARD), dict(t, deadline=1),
                     turn_for(dict(DRAW, pai="5m"))):
            self.check_join(DRAW, DROP, turn, None)

    def test_bad_actions(self):
        for raw in (NONE, {}, dict(DROP, pai="5m"), dict(DROP, pai="0m"),
                    dict(DROP, actor=1), dict(DROP, tsumogiri=1), dict(DROP, target=2),
                    dict(type="reach"), dict(type="ryukyoku"), dict(DROP, tsumogiri=False)):
            self.check_join(DRAW, raw, self.turn, None)

    def test_riichi_and_actual_discard(self):
        reach = dict(type="reach", actor=0, pai="5mr")
        move = dict(DISCARD, kind="riichi")
        self.check_join(DRAW, reach, turn_for(DRAW, move))
        self.check_join(DRAW, reach, turn_for(DRAW, move, dict(move, tsumogiri=False)), None)
        self.event(None, dict(type="reach", actor=0))
        self.assertIsNone(self.reply(self.turn, dict(type="reach", actor=0), DROP))
        self.check_join(OTHER, NONE, turn_for(OTHER, PASS, before=[dict(type="reach", actor=3)]))

    def test_after_call_and_locked_draw(self):
        call = dict(type="pon", actor=0, target=3, pai="5m", consumed=["5m", "5mr"])
        raw = dict(DROP, pai="E", tsumogiri=False)
        self.check_join(call, raw, turn_for(call, dict(kind="discard", tile="1z", tsumogiri=False)))
        self.check_join(DRAW, DROP, turn_for(DRAW, before=[dict(type="reach", actor=0),
                                                          raw, dict(type="reach_accepted", actor=0)]))

    def test_calls(self):
        for kind, tiles in [("chi", ["4m", "6m"]), ("pon", ["5mr", "5m"]),
                            ("daiminkan", ["5mr", "5m", "5m"])]:
            raw = dict(type=kind, actor=0, target=3, pai="5m", consumed=tiles)
            move = dict(kind=kind, target=3, tile="5m",
                        consumed=["0m" if t == "5mr" else t for t in reversed(tiles)])
            turn = turn_for(OTHER, move, PASS)
            self.check_join(OTHER, raw, turn)
            self.check_join(OTHER, dict(raw, target=1), turn, None)
            self.check_join(OTHER, dict(raw, consumed=["5m"] * len(tiles)), turn, None)

    def test_kan_and_robbery(self):
        for kind in ("ankan", "kakan"):
            raw = dict(type=kind, actor=0, consumed=["5m"] * 3)
            move = dict(kind=kind, consumed=["5m"] * 3)
            if kind == "ankan":
                raw["consumed"].insert(0, "5mr")
                move["consumed"].append("0m")
            else:
                raw["pai"], move["tile"] = "5mr", "0m"
            self.check_join(DRAW, raw, turn_for(DRAW, move))
            trigger = dict(raw, actor=3)
            ron = dict(kind="ron", target=3, tile="0m")
            self.check_join(trigger, dict(type="hora", target=3), turn_for(trigger, ron))

    def test_wins_and_none(self):
        self.check_join(OTHER, NONE, turn_for(OTHER, PASS))
        self.check_join(DRAW, dict(type="hora", target=0),
                        turn_for(DRAW, dict(kind="tsumo", target=0, tile="0m")))
        self.check_join(OTHER, dict(type="hora", target=3, pai="5mr"),
                        turn_for(OTHER, dict(kind="ron", target=3, tile="5m")), None)

    def test_reset_cannot_restage_stale_reply(self):
        self.event(self.turn)
        self.matcher.reset()
        self.assertIsNone(self.reply(self.turn))
        self.assertIsNone(self.event(self.turn))
        self.assertEqual(self.reply(self.turn).action_id, "a0")

    def test_decision_id_cannot_reopen(self):
        self.event(self.turn)
        self.assertEqual(self.reply(self.turn).action_id, "a0")
        new = turn_for(OTHER, PASS)
        self.assertEqual(new["prefix"].decision_id, self.turn["prefix"].decision_id)
        self.assertIsNone(self.event(new, OTHER))
        self.assertIsNone(self.reply(new, OTHER, NONE))

    def test_expired_early_does_not_poison_fresh_response(self):
        self.reply(None, action=NONE, seen=0)
        self.reply(None)
        self.assertEqual(self.event(self.turn).action_id, "a0")

    def test_epoch_and_hand_boundaries(self):
        for boundary in ("start_kyoku", "end_kyoku", "end_game", "start_game"):
            self.matcher.reset()
            self.reply(None)
            self.event(None, dict(type=boundary))
            self.assertIsNone(self.event(self.turn))
        self.matcher.reset()
        self.reply(None)
        self.feed(dict(reason="rotate"), None, kind="reset", epoch=2, seq=1)
        self.assertIsNone(self.event(self.turn, epoch=2, seq=2))
        self.assertEqual(self.reply(self.turn, epoch=2, seq=3).action_id, "a0")

    def test_early_other_seat_and_exact_event_only(self):
        self.reply(None, seat=1)
        self.reply(None, trigger=dict(DRAW, pai="5m"))
        self.assertIsNone(self.event(self.turn))
        self.assertEqual(self.reply(self.turn).action_id, "a0")

    def test_changed_snapshot_and_marker_only_checkpoint(self):
        t = self.turn
        self.event(t)
        changed = replace(t["snapshot"], style="defensive")
        self.assertIsNone(self.reply(dict(t, snapshot=changed)))
        from src.replay import Marker
        prefix = replace(t["prefix"], markers=(Marker(1, "dora", tile="1s"),))
        stale = dict(t, prefix=prefix, snapshot=replace(t["snapshot"], prefix=prefix))
        self.check_join(DRAW, DROP, stale, None)
