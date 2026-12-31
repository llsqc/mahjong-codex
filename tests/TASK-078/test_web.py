import json
import tempfile
import time
import unittest
from pathlib import Path

from src.web.integration import assemble
from src.web.integration.__main__ import summary

HAND = "1m 2m 4m 5mr 8m 3p 4p 6p 9p 6s 7s P P"
DRAW = dict(type="tsumo", actor=0, pai="5m")
PLAY = dict(type="dahai", actor=0, pai="5m", tsumogiri=True)


def opening(hand=HAND, wind="E"):
    return (dict(type="start_game", id=0, names=["PRIVATE"]*4),
            dict(type="start_kyoku", bakaze=wind, kyoku=1, honba=0, kyotaku=0,
                 oya=0, scores=[25000]*4, dora_marker="2p",
                 tehais=[hand.split()] + [["PRIVATE"]*13]*3))


def reply(trigger=DRAW, action=PLAY):
    return dict(kind="bot_reaction", actor_id=0, trigger=trigger,
                action=action, meta={"show": "PRIVATE"})


def cycle():
    yield PLAY
    for seat, tile in enumerate(("3s", "4s", "C"), 1):
        yield dict(type="tsumo", actor=seat, pai="?")
        yield dict(type="dahai", actor=seat, pai=tile, tsumogiri=True)


class Web(unittest.TestCase):
    def start(self, fmt="east_only", history=(), fragment=b""):
        folder = tempfile.TemporaryDirectory(dir=Path(__file__).parent)
        self.addCleanup(folder.cleanup)
        self.path = Path(folder.name, "logs", "synthetic", "inspector.jsonl")
        self.path.parent.mkdir(parents=True)
        self.ts = 0
        self.now = 10.
        self.path.write_bytes(self.lines(*history) + fragment)
        self.flow, self.tail, self.client = assemble(self.path, fmt, lambda: self.now)
        self.addCleanup(self.flow.close)

    def lines(self, *items):
        result = bytearray()
        for item in items:
            self.ts += 1
            row = item if "kind" in item else dict(kind="mjai_event", event=item)
            result.extend((json.dumps(dict(row, ts_ms=self.ts)) + "\n").encode())
        return bytes(result)

    def push(self, *items, raw=None):
        with self.path.open("ab") as file:
            file.write(self.lines(*items) if raw is None else raw)
        return self.flow.poll()

    def shown(self, results):
        limit = time.monotonic() + 3
        while not results and time.monotonic() < limit:
            time.sleep(.005)
            results = self.flow.poll()
        self.assertEqual(len(results), 1)
        return results[0]

    def silent(self):
        self.assertEqual(self.flow.poll(), [])
        self.flow.close()
        self.assertEqual(self.client.requests, [])
        self.assertFalse(any(t["displayed"] for r in self.flow.reviews
                             for t in r.report()["turns"]))

    def test_formats_single_submission(self):
        for fmt, wind in (("east_only", "E"), ("hanchan", "S")):
            with self.subTest(fmt=fmt):
                self.start(fmt)
                self.assertEqual(self.push(*opening(wind=wind), DRAW), [])
                self.now += .25
                line = self.lines(reply())
                result = self.shown(self.push(raw=line*2))
                self.assertEqual(self.push(reply(), PLAY), [])
                self.flow.close()
                stats = summary(self.flow, self.tail, self.client, 1)
                self.assertEqual((stats["matched"], stats["agreed"], stats["samples"]), (1, 1, 7))
                self.assertEqual(stats["own_draw_rows"], 1)
                request, = self.client.requests
                self.assertEqual(request.state.match_format, fmt)
                self.assertEqual(result.decision_id, request.akagi.decision_id)
                self.assertEqual((result.elapsed_ms, result.source), (250, "cloud"))
                report = self.flow.reviews[0].report()
                turn, = report["turns"]
                self.assertIsNotNone(turn["displayed"])
                self.assertEqual(turn["player"], turn["akagi"])
                self.assertNotIn("PRIVATE", json.dumps([request.to_dict(), report]))

    def test_early_split(self):
        self.start(history=opening())
        self.assertEqual(self.push(reply()), [])
        data = self.lines(DRAW)
        self.assertEqual(self.push(raw=data[:-1]), [])
        self.now += .2
        self.shown(self.push(raw=data[-1:]))
        self.assertEqual(len(self.client.requests), 1)

    def test_history_including_partial(self):
        self.start(history=(*opening(), DRAW, reply()))
        self.assertEqual(self.push(reply()), [])
        self.silent()
        self.start(history=opening(), fragment=b'{"kind":')
        self.assertEqual(self.push(raw=self.lines(DRAW)[8:]), [])
        self.assertEqual(self.push(reply()), [])
        self.silent()

    def test_missing_and_stale_reference(self):
        for response in [(), (reply(dict(DRAW, pai="1m")),), (reply(action={"type": "none"}),)]:
            self.start()
            self.assertEqual(self.push(*opening(), DRAW, *response), [])
            self.assertIsNone(self.flow._slot.reference)
            self.now += 5
            self.silent()

    def test_late(self):
        for at in (.5, 3.5):
            self.start()
            first, second = (reply(), DRAW) if at == .5 else (DRAW, reply())
            self.assertEqual(self.push(*opening(), first), [])
            self.now += at
            self.assertEqual(self.push(second), [])
            self.now += 5
            self.silent()

    def test_out_of_order_and_stale(self):
        for items in [(PLAY, DRAW, reply()), (DRAW, PLAY, reply()),
                      (dict(DRAW, actor=2), DRAW, reply())]:
            self.start()
            self.assertEqual(self.push(*opening(), *items), [])
            self.silent()

    def test_special(self):
        for hand, tile in [("1m 2m 3m 1p 2p 3p 4s 5s 6s 7s 8s P P", "9s"),
                           ("1m 2m 3m 1p 2p 3p 4s 5s 6s 7s 8s P P", "C"),
                           ("1m 9m 1p 9p 1s 9s E S W 3m 4p 7s 8p", "6m")]:
            self.start()
            draw = dict(DRAW, pai=tile)
            self.assertEqual(self.push(*opening(hand), draw, reply(draw, dict(PLAY, pai=tile))), [])
            self.assertEqual(self.flow.reviews[0].report()["turns"], [])
            self.silent()

    def test_reconnect(self):
        for rotate in (True, False):
            self.start()
            old = self.lines(*opening(), DRAW)
            self.assertEqual(self.push(raw=old), [])
            self.path.rename(self.path.with_suffix(".old"))
            if rotate:
                self.path.write_bytes(old)
            self.assertEqual(self.flow.poll(), [])
            if not rotate:
                self.path.write_bytes(old)
                self.assertEqual(self.flow.poll(), [])
            self.assertEqual(self.push(reply()), [])
            self.assertFalse(self.client.requests)
            self.assertTrue(self.flow.reviews[0].report()["turns"][0]["cancelled"])
            self.assertEqual(self.push(*cycle()), [])
            draw = dict(DRAW, pai="5pr")
            self.shown(self.push(draw, reply(draw, dict(PLAY, pai="5pr"))))
            self.assertEqual(len(self.client.requests), 1)
            self.assertGreaterEqual(self.tail.counts["reset"], 1)

    def test_close_waiting(self):
        self.start()
        self.assertEqual(self.push(*opening(), DRAW), [])
        self.silent()
        self.flow.close()
        self.assertEqual(self.push(reply()), [])
        self.assertEqual(self.tail.poll(now=self.now), [])
        self.assertTrue(self.flow.reviews[0].report()["turns"][0]["cancelled"])

    def test_same_tile_three_distinct_turns(self):
        for fmt, wind in (("east_only", "E"), ("hanchan", "S")):
            with self.subTest(fmt=fmt):
                self.start(fmt)
                self.push(*opening(wind=wind))
                ids = set()
                for i in range(3):
                    if i:
                        self.now += 1
                        self.assertEqual(self.push(*cycle()), [])
                    self.assertEqual(self.push(DRAW), [])
                    if i:
                        # Same shape and legal action, but from before this draw.
                        old = dict(reply(), ts_ms=self.ts - 1)
                        self.assertEqual(self.push(raw=(json.dumps(old)+"\n").encode()), [])
                        self.assertIsNone(self.flow._slot.reference)
                    line = self.lines(reply())
                    result = self.shown(self.push(raw=line * 2))
                    self.assertEqual(result.decision_id, self.client.requests[-1].akagi.decision_id)
                    ids.add(result.decision_id)
                    self.assertEqual(self.push(reply()), [])
                self.assertEqual((len(ids), len(self.client.requests)), (3, 3))
                self.flow.close()

    def test_sixteen_draws_with_four_nonadjacent_repeats(self):
        # Synthetic counts only. No tiles or actions copied from a real game.
        self.start()
        self.push(*opening())
        draws = "5m 6m 7m 9m 1p 5p 7p 8p 1s 2s 8s 9s 5m 1p 1s 9m".split()
        others = iter("E S W N F C 3m 1m 2m 4m 8m 3p 4p 6p 9p".split() * 3)
        for i, tile in enumerate(draws):
            draw, play = dict(DRAW, pai=tile), dict(PLAY, pai=tile)
            self.now += 1
            self.shown(self.push(draw, reply(draw, play)))
            if i + 1 < len(draws):
                rows = [play]
                for actor in range(1, 4):
                    rows.extend((dict(DRAW, actor=actor, pai="?"),
                                 dict(PLAY, actor=actor, pai=next(others))))
                self.assertEqual(self.push(*rows), [])
        self.assertEqual(len(self.client.requests), 16)
        self.assertEqual(len({r.akagi.decision_id for r in self.client.requests}), 16)

    def test_same_trigger_after_cancel(self):
        self.start()
        self.assertEqual(self.push(*opening(), DRAW, *cycle(), DRAW, reply()), [])
        self.assertEqual(len(self.flow.reviews[0].report()["turns"]), 2)
        self.assertIsNone(self.flow._slot.reference)
        self.now += 1
        self.silent()

    def test_resync_after_bad_draw(self):
        self.start()
        self.assertEqual(self.push(*opening(), dict(DRAW, actor=2)), [])
        self.assertFalse(self.client.requests)
        results = self.push(*opening(), DRAW, reply())
        self.assertEqual(len(self.flow.reviews), 2)
        self.shown(results)
        self.assertEqual(len(self.client.requests), 1)

    def test_play_supersedes_reply(self):
        self.start()
        self.assertEqual(self.push(*opening(), DRAW, reply(), PLAY), [])
        self.silent()

    def test_replayed_prefix_after_damage(self):
        self.start()
        data = self.lines(*opening(), DRAW, reply())
        self.shown(self.push(raw=data))
        self.assertEqual(self.push(raw=b"bad\n" + data), [])
        self.flow.close()
        self.assertEqual(len(self.client.requests), 1)
        self.assertEqual(len(self.flow.reviews), 2)
        self.assertFalse(self.flow.reviews[-1].report()["turns"])

    def test_no_replay_after_tracker_error(self):
        self.start()
        data = self.lines(*opening(), DRAW, reply())
        self.shown(self.push(raw=data))
        self.assertEqual(self.push(dict(DRAW, actor=2)), [])
        results = self.push(raw=b"bad\n" + data)
        if self.flow.reviews[-1].report()["turns"] and not results:
            results = [self.shown(results)]
        self.flow.close()
        self.assertEqual((len(results), len(self.client.requests)), (0, 1))
