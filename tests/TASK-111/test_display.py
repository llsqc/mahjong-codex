"""Synthetic display traces only. No windows, threads or production adapters."""
import unittest
from importlib import import_module

budget = import_module("tests.TASK-108.budget")
A, B, C = "demo/1/2", "demo/1/3", "demo/2/2"
MOVE = "吃 六万 用四万、赤五万"
PASS = "过"
WHY = "保留赤五万。"
LABEL = {"Cloud": "模拟 Codex", "Akagi": "降级 · 模拟 Akagi 参考兜底",
         "Offline": "降级 · 模拟本地建议"}


def fields(source, move, reason, ref, expanded=False):
    """Ordered rows for one synthetic hand. Reference identity checked upstream."""
    if source not in LABEL or move not in (MOVE, PASS) or not reason.strip():
        return ()
    if ref is not None and ref not in (MOVE, PASS):
        return ()
    if (source != "Offline" and ref is None) or (source == "Akagi" and move != ref):
        return ()
    rows = (move, LABEL[source], reason, "模拟 · 真人自行操作")
    if expanded:
        rows += ("东风战 · 东一局 · 0 本场", "Akagi 日志 · 已同步",
                 "模拟 Akagi 参考 · " + (ref or "无"), "策略 均衡 · 已用 0.3 秒")
    return rows


def replay(*events):
    """Events at equal times are supplied withdrawal first. Port = (generation, seq)."""
    generation, sequence, now = 1, -1, 0
    seen = set()
    ready = True
    port = visible = None
    trace = []
    for at, kind, *args in events:
        if at < now:
            raise ValueError("non-monotone trace")
        now = at
        if port and now >= deadline:
            port = visible = None
        if kind == "bind":
            generation, sequence = args[0], -1
            seen.clear()
            ready = False
            port = visible = None
        elif kind in ("blur", "pause", "hide", "cancel", "played", "desync"):
            port = visible = None
            if kind not in ("cancel", "played"):
                ready = False
        elif kind == "resume":
            ready = True
        elif kind == "begin":
            gen, seq, key, end = args
            if gen == generation and seq > sequence:
                sequence = seq
                port = visible = None
                if ready and key and key not in seen and now < end:
                    port, decision, deadline = (gen, seq), key, end
        elif kind == "show":
            sender, key, source = args
            if port == sender and port and decision == key and visible is None:
                seen.add(key)
                visible = key, source
        elif kind == "clear":
            if args[0] == port:
                port = visible = None
        elif kind != "tick":
            raise ValueError(kind)
        trace.append(visible)
    return trace


START = (0, "begin", 1, 1, A, 5000)
SHOW = (300, "show", (1, 1), A, "Cloud")
FIRST = (A, "Cloud")


class DisplaySpec(unittest.TestCase):
    def test_compact_and_details(self):
        compact = fields("Cloud", PASS, WHY, MOVE)
        self.assertEqual(compact, ("过", "模拟 Codex", WHY, "模拟 · 真人自行操作"))
        full = fields("Cloud", PASS, WHY, MOVE, True)
        self.assertEqual(full[:4], compact)
        self.assertEqual(full[6], "模拟 Akagi 参考 · 吃 六万 用四万、赤五万")
        self.assertEqual(fields("Akagi", MOVE, "采用本巡参考。", MOVE)[:2],
                         (MOVE, "降级 · 模拟 Akagi 参考兜底"))
        self.assertEqual(fields("Offline", PASS, WHY, None)[1], "降级 · 模拟本地建议")

    def test_reject_invalid_rows(self):
        for bad in [("Cloud", PASS, WHY, None), ("Akagi", PASS, WHY, MOVE),
                    ("?", PASS, WHY, MOVE), ("Cloud", PASS, " ", MOVE),
                    ("Cloud", "吃 六万", WHY, MOVE), ("Cloud", PASS, WHY, "旧动作")]:
            with self.subTest(bad=bad):
                self.assertEqual(fields(*bad), ())

    def test_focus_loss_does_not_restore(self):
        for kind in ("blur", "pause", "hide", "desync"):
            with self.subTest(kind=kind):
                self.assertEqual(replay(
                    START, SHOW, (301, kind), (302, "begin", 1, 2, B, 5200),
                    (303, "resume"), (304, "show", (1, 2), B, "Cloud"),
                    (305, "begin", 1, 3, A, 5000), (306, "show", (1, 3), A, "Cloud"),
                    (307, "begin", 1, 4, B, 5200), (308, "show", (1, 4), B, "Cloud")),
                    [None, FIRST] + [None] * 7 + [(B, "Cloud")])

    def test_next_turn_and_repeat_hand(self):
        for key in (B, C):
            with self.subTest(key=key):
                next_panel = (key, "Akagi")
                self.assertEqual(replay(
                    START, SHOW, (301, "show", (1, 1), A, "Akagi"),
                    (302, "begin", 1, 2, key, 5302), (303, "show", (1, 2), A, "Cloud"),
                    (304, "show", (1, 2), key, "Akagi"), (305, "clear", (1, 1)),
                    (306, "begin", 1, 1, A, 5000), (307, "begin", 1, 3, A, 5000),
                    (308, "show", (1, 3), A, "Cloud")),
                    [None, FIRST, FIRST, None, None] + [next_panel] * 3 + [None, None])

    def test_rebind_same_id_new_port(self):
        self.assertEqual(replay(
            START, SHOW, (301, "bind", 2), (302, "resume"), (303, "begin", 2, 1, A, 5303),
            (304, "show", (1, 1), A, "Cloud"), (305, "show", (2, 1), A, "Akagi")),
            [None, FIRST, None, None, None, None, (A, "Akagi")])

    def test_withdrawal_before_and_after_show(self):
        for kind in ("played", "cancel", "blur"):
            with self.subTest(kind=kind):
                self.assertEqual(replay(START, (300, kind), SHOW), [None] * 3)
                self.assertEqual(replay(START, SHOW, (301, kind), (302, kind)),
                                 [None, FIRST, None, None])

    def test_pending_replaced_and_no_decision(self):
        self.assertEqual(replay(
            START, (100, "begin", 1, 2, A, 5000), SHOW,
            (301, "show", (1, 2), A, "Cloud"), (302, "begin", 1, 3, None, 0),
            (303, "show", (1, 2), A, "Cloud")),
            [None, None, None, FIRST, None, None])

    def test_absolute_deadline(self):
        for end in (850, 5000):
            start = (0, "begin", 1, 1, A, end)
            self.assertEqual(replay(start, (end-1, *SHOW[1:]), (end, "tick"),
                                    (end+1, *SHOW[1:])), [None, FIRST, None, None])
            self.assertEqual(replay(start, (end, *SHOW[1:])), [None, None])

    def test_budget_to_visible_interval(self):
        for auth, operation, cutoff, shown in [(3299, None, None, 4499),
                                               (3300, None, 4300, 4500),
                                               (3301, None, 4300, 4500),
                                               (3300, 5000, 3500, 3700)]:
            with self.subTest(auth=auth, operation=operation):
                result = budget.run(auth=auth, operation=operation)
                self.assertEqual((result.fallback_at, result.shown_at), (cutoff, shown))
                source = "Akagi" if result.fallback_at is not None else "Cloud"
                panel = (A, source)
                self.assertEqual(replay(START, (result.shown_at, "show", (1, 1), A, source),
                                        (4600, *SHOW[1:]), (5000, "tick")),
                                 [None, panel, panel, None])

    def test_no_commit_without_reference_or_on_cancel(self):
        for options in (dict(reference=None), dict(reference=4200), dict(cancel=4300),
                        dict(cancel=4500)):
            with self.subTest(options=options):
                self.assertIsNone(budget.run(**options).shown_at)
