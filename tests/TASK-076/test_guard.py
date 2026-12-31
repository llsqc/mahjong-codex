"""Synthetic Tail records only. Time advances exclusively through test inputs."""

import unittest
from unittest.mock import Mock, patch

from src.web.guard import Guard


def event(name, stamp, **fields):
    return dict(kind="mjai_event", ts_ms=stamp, event=dict(type=name, **fields))


GAME = event("start_game", 1, id=0)
HAND = event("start_kyoku", 2)
DRAW = event("tsumo", 3, actor=0, pai="3m")
ANSWER = dict(kind="bot_reaction", ts_ms=4, actor_id=0, trigger=DRAW["event"],
              action=dict(type="dahai", actor=0, pai="3m", tsumogiri=True))


class GuardTests(unittest.TestCase):
    def setUp(self):
        self.guard = Guard()
        self.epoch, self.seq, self.now = 1, 0, 10
        self.client = Mock()

    def send(self, data, /, *, live=True, seen=None, **changes):
        if "seq" not in changes:
            self.seq += 1
        row = dict(epoch=self.epoch, seq=self.seq, seen=self.now if seen is None else seen,
                   kind=data.get("kind", "reset"), data=data, live=live)
        row.update(changes)
        result = self.guard.feed(row, now=self.now)
        self.assertEqual(set(result), {"op", "allow", "reason"})
        self.assertIs(type(result["allow"]), bool)
        if result["allow"]:
            self.assertEqual(result["op"], "apply")
            if data.get("event", {}).get("type") == "tsumo":
                self.client()
        return result["op"], result["allow"]

    def start(self, live=True):
        for data in (GAME, HAND):
            self.assertEqual(self.send(data, live=live), ("apply", False))

    def rotate(self, reason="truncate"):
        self.epoch += 1
        self.seq = 0
        self.assertEqual(self.send(dict(reason=reason)), ("reset", False))

    def test_desync_keeps_cursor_and_replay_evidence(self):
        self.start()
        self.assertEqual(self.send(DRAW), ("apply", True))
        self.guard.desync()
        self.assertEqual(self.send(ANSWER), ("drop", False))
        self.start()
        self.assertEqual(self.send(DRAW), ("apply", False))
        self.assertEqual(self.send(dict(DRAW, ts_ms=10)), ("apply", True))
        self.assertEqual(self.client.call_count, 2)

    def test_desync_accepts_immediate_new_game_but_not_clock_rollback(self):
        self.start()
        self.guard.desync()
        self.assertEqual(self.send(dict(GAME, ts_ms=21)), ("apply", False))
        self.now -= 1
        self.assertEqual(self.send(dict(HAND, ts_ms=22)), ("reset", False))

    def test_mid_hand_needs_full_game(self):
        for data in (HAND, DRAW, ANSWER, event("end_kyoku", 5), event("start_kyoku", 6)):
            self.assertEqual(self.send(data), ("drop", False))
        self.client.assert_not_called()
        self.assertEqual(self.send(event("start_game", 7, id=1)), ("apply", False))
        self.send(event("start_kyoku", 8))
        self.assertEqual(self.send(dict(DRAW, ts_ms=9)), ("apply", True))

    def test_initial_history_and_late_response(self):
        self.start(live=False)
        for data in (DRAW, ANSWER):
            self.assertEqual(self.send(data, live=False), ("apply", False))
        self.assertEqual(self.send(DRAW), ("drop", False))
        self.client.assert_not_called()
        self.assertEqual(self.send(dict(DRAW, ts_ms=8)), ("apply", True))

    def test_reconnect_repeated_live_prefix(self):
        self.start()
        self.send(DRAW)
        self.send(ANSWER)
        for reason in ("truncate", "read_error", "replace"):
            self.now += 20
            self.rotate(reason)
            self.start()
            self.assertEqual(self.send(DRAW), ("apply", False))
            self.assertEqual(self.send(dict(ANSWER, reaction_ms=9)), ("apply", False))
        self.client.assert_called_once()
        self.assertEqual(self.send(dict(DRAW, ts_ms=7)), ("apply", True))
        self.assertEqual(self.client.call_count, 2)

    def test_old_epoch_cannot_interrupt_rebuild(self):
        self.start()
        self.rotate()
        self.assertEqual(self.send(DRAW), ("drop", False))
        self.start()
        old = dict(kind="reset", epoch=1, seq=99, seen=1, live=True, data={})
        self.assertEqual(self.guard.feed(old, now=self.now)["op"], "drop")
        self.assertEqual(self.send(dict(DRAW, ts_ms=6)), ("apply", True))

    def test_duplicate_sequence_and_content(self):
        self.start()
        self.send(DRAW)
        self.seq -= 1
        self.assertEqual(self.send(DRAW), ("drop", False))
        self.assertEqual(self.send(dict(DRAW, event=dict(pai="3m", actor=0, type="tsumo"))),
                         ("drop", False))
        self.assertEqual(self.send(ANSWER), ("apply", True))
        self.assertEqual(self.send(ANSWER), ("drop", False))
        self.client.assert_called_once()

    def test_gap_late_fill_and_recovery(self):
        self.start()
        self.seq += 1
        self.assertEqual(self.send(ANSWER), ("reset", False))
        self.assertEqual(self.send(DRAW, seq=3), ("drop", False))
        self.assertEqual(self.send(dict(DRAW, ts_ms=5)), ("drop", False))
        self.send(dict(GAME, ts_ms=6))
        self.send(dict(HAND, ts_ms=7))
        self.assertEqual(self.send(dict(DRAW, ts_ms=8)), ("apply", True))
        self.client.assert_called_once()

    def test_epoch_without_reset_and_live_to_history(self):
        self.start()
        self.epoch, self.seq = 2, 0
        self.assertEqual(self.send(DRAW), ("reset", False))
        self.assertEqual(self.send(ANSWER), ("drop", False))
        self.start()
        self.assertEqual(self.send(DRAW, live=False), ("reset", False))
        self.assertEqual(self.send(dict(DRAW, ts_ms=7)), ("drop", False))

    def test_deadline_exclusive_even_with_future_ts(self):
        self.start()
        self.now = 14.999
        self.assertEqual(self.send(DRAW, seen=10), ("apply", True))
        self.now = 15
        self.assertEqual(self.send(ANSWER, seen=10), ("apply", False))
        late = dict(DRAW, ts_ms=10**15)
        self.assertEqual(self.send(late, seen=10), ("apply", False))
        self.now = 16
        self.assertEqual(self.send(dict(ANSWER, ts_ms=6), seen=10), ("apply", False))
        self.assertEqual(self.send(late), ("drop", False))
        self.client.assert_called_once()

    def test_clock_rollback_and_seen_order(self):
        self.start()
        self.now = 9
        self.assertEqual(self.send(DRAW), ("reset", False))
        self.now = 11
        self.assertEqual(self.send(ANSWER), ("drop", False))
        self.send(dict(GAME, ts_ms=5))
        self.send(dict(HAND, ts_ms=6))
        self.assertEqual(self.send(dict(DRAW, ts_ms=7), seen=10), ("reset", False))
        self.client.assert_not_called()

    def test_hand_and_game_boundaries(self):
        self.start()
        self.assertEqual(self.send(event("end_kyoku", 5)), ("apply", False))
        self.assertEqual(self.send(ANSWER), ("drop", False))
        self.send(dict(HAND, ts_ms=6))
        self.assertEqual(self.send(DRAW), ("apply", True))
        self.assertEqual(self.send(event("end_game", 7)), ("apply", False))
        self.assertEqual(self.send(dict(DRAW, ts_ms=8)), ("drop", False))

    def test_early_reaction_and_explicit_reset(self):
        self.start()
        self.assertEqual(self.send(ANSWER), ("apply", True))
        self.assertEqual(self.send(DRAW), ("apply", True))
        self.guard.reset()
        self.seq = 0
        self.assertEqual(self.send(ANSWER), ("drop", False))
        self.start()
        self.assertEqual(self.send(DRAW), ("apply", True))

    def test_invalid_envelopes(self):
        for changes in (dict(seq=True), dict(epoch=0), dict(live=1), dict(seen=11),
                        dict(seen=float("nan")), dict(seen=float("inf")), dict(data={}),
                        dict(data=dict(DRAW, ts_ms=True)), dict(kind="other")):
            with self.subTest(changes=changes):
                self.guard.reset()
                self.seq = 0
                self.start()
                self.assertEqual(self.send(DRAW, **changes), ("reset", False))
        self.client.assert_not_called()

    def test_bad_game_no_payload_in_reason(self):
        for seat in (False, -1, 4, "private"):
            self.assertEqual(self.send(event("start_game", 1, id=seat)), ("reset", False))
        self.assertEqual(self.send(HAND), ("drop", False))
        self.assertNotIn("private", str(self.guard.feed({"private": 1}, now=10)))

    def test_capacity_never_evicts_replay_evidence(self):
        with patch("src.web.guard._MAX_RECORDS", 2):
            self.start()
            self.assertEqual(self.send(DRAW), ("reset", False))
            self.assertEqual(self.send(ANSWER), ("reset", False))

    def test_same_epoch_resync_requires_reapplying_prefix(self):
        self.start()
        self.send(DRAW)
        self.seq += 1
        self.assertEqual(self.send(ANSWER), ("reset", False))
        self.assertEqual(self.send(DRAW), ("drop", False))
        self.start()
        self.assertEqual(self.send(DRAW), ("apply", False))
        self.client.assert_called_once()

    def test_mid_hand_row_then_full_prefix(self):
        self.assertEqual(self.send(DRAW), ("drop", False))
        self.start()
        self.assertEqual(self.send(DRAW), ("apply", False))
        self.assertEqual(self.send(DRAW), ("drop", False))
        self.client.assert_not_called()

    def test_invalid_now_and_unexpected_boundaries(self):
        self.start()
        self.assertEqual(self.send(dict(HAND, ts_ms=8)), ("reset", False))
        self.start()
        self.assertEqual(self.send(dict(GAME, ts_ms=10)), ("reset", False))
        self.start()
        self.now = float("nan")
        self.assertEqual(self.send(DRAW), ("reset", False))
        self.client.assert_not_called()
