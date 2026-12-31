"""Load the pure child package without executing the Qt-dependent parent."""
import importlib.util
from dataclasses import replace
from pathlib import Path
from time import monotonic, sleep
import unittest

from src.decision import Decision
from src.decision.pipeline import MockCodex
from src.domain import Action

path = Path(__file__).resolve().parents[2] / "src/overlay/web/__init__.py"
spec = importlib.util.spec_from_file_location("offline_web_panel", path)
web = importlib.util.module_from_spec(spec)
spec.loader.exec_module(web)


class MemoryTail:
    def __init__(self):
        self.rows = []
        self.seq = self.closed = 0
        self.fail = False

    def add(self, event=None, *, live=True, stamp=None):
        self.seq += 1
        kind = "mjai_event" if event else "bot_reaction"
        data = dict(kind=kind, ts_ms=stamp or 100 + self.seq)
        if event:
            data.update(event=event)
        else:
            data.update(actor_id=0, trigger=DRAW,
                        action=dict(type="dahai", actor=0, pai="9m", tsumogiri=True))
        self.rows.append(dict(epoch=1, seq=self.seq, seen=0., live=live, kind=kind, data=data))

    def poll(self, *, now):
        if self.fail:
            raise OSError("private detail")
        batch, self.rows = self.rows, []
        return batch

    def close(self):
        self.closed += 1


GAME = dict(type="start_game", id=0)
HAND = dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0, honba=0, kyotaku=0,
            scores=[25000]*4, dora_marker="2p",
            tehais=["1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split(),
                    *(["?"]*13 for _ in range(3))])
DRAW = dict(type="tsumo", actor=0, pai="9m")


class PanelTests(unittest.TestCase):
    def start(self, fmt="east_only", case="normal", live=True):
        self.tail = MemoryTail()
        self.client = MockCodex(case)
        self.frames = []
        self.panel = web.WebPanel(tail=self.tail, client=self.client, match_format=fmt,
                                  clock=lambda: self.client.now, render=self.frames.append)
        self.addCleanup(self.panel.close)
        for event in (GAME, HAND, DRAW):
            self.tail.add(event, live=live)
        self.assertIsNone(self.panel.poll())
        self.client.now = .25
        self.tail.add(live=live)

    def wait_result(self):
        limit = monotonic() + 4
        while monotonic() < limit:
            view = self.panel.poll()
            if view:
                self.assertTrue(view.move, view)
                return view
            sleep(.002)
        self.fail("No simulated decision")

    def test_formats_and_duplicate(self):
        for fmt in ("east_only", "hanchan"):
            with self.subTest(fmt=fmt):
                self.start(fmt)
                view = self.wait_result()
                self.assertEqual((view.match_format, view.decision_id), (fmt, "web-1/1/2"))
                self.assertEqual(view.source, "模拟 Codex")
                self.assertEqual(view.move, "打 九万 摸切")
                self.assertIn(view.move, view.reference)
                self.assertIn("模拟 Akagi", view.reference)
                self.assertIn("真人自行操作", view.notice)
                self.assertIn("非实战推荐", view.notice)
                self.assertEqual(view.elapsed_ms, 250)
                self.assertNotIn("offline", view.reason)
                self.assertTrue(view.reason)
                self.tail.add(DRAW, stamp=103)
                self.tail.add(stamp=104)
                self.assertIs(self.panel.poll(), view)
                self.assertEqual(self.frames, [view])
                self.assertEqual(len(self.client.requests), 1)
                self.panel.close()

    def test_hand_boundary_and_new_turn(self):
        self.start()
        old = self.wait_result()
        for event in (dict(type="ryukyoku"), dict(type="end_kyoku"), dict(HAND, honba=1)):
            self.tail.add(event)
        self.assertIsNone(self.panel.poll())
        self.assertEqual(self.frames, [old, None])
        self.tail.add(DRAW)
        self.tail.add()
        self.assertEqual(self.wait_result().decision_id, "web-1/2/6")

    def test_fallback_expires_at_original_deadline(self):
        self.start("hanchan", "timeout")
        view = self.wait_result()
        self.assertEqual(view.source, "模拟 Akagi 参考兜底")
        self.assertEqual(view.expires_at, 5)
        self.client.now = 5
        self.assertIsNone(self.panel.poll())
        self.assertIsNone(self.panel.poll())
        self.assertEqual(self.frames, [view, None])

    def test_disconnect_and_recovery(self):
        self.start()
        self.wait_result()
        self.tail.fail = True
        warning = self.panel.poll()
        self.assertIn("失同步", warning.status)
        self.assertNotIn("private", str(warning))
        self.assertFalse(warning.move or warning.reason or warning.reference)
        self.panel.poll()
        self.assertEqual(len(self.frames), 2)
        self.tail.fail = False
        self.tail.add(DRAW)
        self.assertEqual(self.panel.poll(), warning)
        for event in (GAME, HAND, DRAW, None):
            self.tail.add(event)
        self.assertEqual(self.wait_result().decision_id, "web-2/1/2")

    def test_source_reset(self):
        self.start()
        self.wait_result()
        self.tail.rows.append(dict(epoch=2, seq=1, kind="reset", seen=.25,
                                   live=True, data=dict(reason="lost")))
        warning = self.panel.poll()
        self.assertIn("断开", warning.status)
        self.assertIsNone(warning.decision_id)
        self.assertFalse(warning.move)

    def test_manual_play_clears(self):
        self.start()
        self.wait_result()
        self.tail.add(dict(type="dahai", actor=0, pai="9m", tsumogiri=True))
        self.assertIsNone(self.panel.poll())
        self.assertIsNone(self.frames[-1])

    def test_close_once(self):
        self.start()
        view = self.wait_result()
        self.panel.close()
        self.panel.close()
        self.assertIsNone(self.panel.poll())
        self.assertEqual(self.frames, [view, None])
        self.assertEqual(self.tail.closed, 1)

    def test_history_and_expired_reaction(self):
        for live in (False, True):
            self.start(live=live)
            if live:
                self.client.now = 5
            self.assertIsNone(self.panel.poll())
            self.panel.close()
            self.assertEqual(self.frames, [])
            self.assertEqual(self.client.requests, [])

    def test_distinct_reference_and_invalid_binding(self):
        a = Action(dict(id="a", kind="chi", tile="4m", consumed=["0m", "6m"], target=3))
        b = Action(dict(id="b", kind="pass"))
        turn = web._Turn("web-1/1/8", (a, b), 5)
        d = Decision(turn.key, "cloud", a, "合成证据", None, 100, b, False)
        view = turn.project(d, "hanchan")
        self.assertIn("赤五万", view.move)
        self.assertIn("过", view.reference)
        for bad in (dict(decision_id="web-1/1/7"), dict(reference=None),
                    dict(source="none"), dict(source="fallback"), dict(elapsed_ms=5000),
                    dict(action=Action(dict(id="unknown", kind="pass")))):
            self.assertIsNone(turn.project(replace(d, **bad), "hanchan"))

    def test_bad_input_retires_view(self):
        self.start()
        self.wait_result()
        self.tail.rows.append(None)
        warning = self.panel.poll()
        self.assertIn("失同步", warning.status)
        self.assertFalse(warning.move)

    def test_close_while_waiting(self):
        self.start()
        self.panel.close()
        self.assertEqual(self.tail.closed, 1)
        self.assertIsNone(self.panel.poll())
        self.assertEqual(self.client.requests, [])
        self.assertEqual(self.frames, [])

    def test_renderer_error_clears_and_closes(self):
        frames = []

        def fail(view):
            frames.append(view)
            if view:
                raise RuntimeError("mock renderer")

        tail = MemoryTail()
        tail.fail = True
        panel = web.WebPanel(tail=tail, client=MockCodex("normal"), match_format="hanchan",
                             clock=lambda: 0., render=fail)
        self.addCleanup(panel.close)
        with self.assertRaisesRegex(RuntimeError, "mock renderer"):
            panel.poll()
        self.assertEqual(len(frames), 2)
        self.assertIsNone(frames[-1])
        self.assertEqual(tail.closed, 1)
