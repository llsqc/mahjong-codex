"""Offline-only, synchronous model for synthetic web decisions. No window lifecycle."""
from dataclasses import dataclass
from functools import partial
from math import isfinite

from src.decision import Decision
from src.domain import Action
from src.web.flow import Flow
from src.web.guard import Guard
from src.web.match import Matcher
from src.web.state import Tracker

__all__ = ["WebPanel", "View"]


def _tile(code):
    number, suit = code
    if suit == "z":
        return "东南西北白发中"[int(number) - 1]
    rank = "赤五" if number == "0" else "〇一二三四五六七八九"[int(number)]
    return rank + {"m": "万", "p": "筒", "s": "索"}[suit]


def _move(action):
    verb = {"discard": "打", "riichi": "立直打", "chi": "吃", "pon": "碰",
            "ankan": "暗杠", "daiminkan": "大明杠", "kakan": "加杠",
            "ron": "荣和", "tsumo": "自摸", "pass": "过"}
    parts = [verb[action.kind]]
    if hasattr(action, "tile"):
        parts.append(_tile(action.tile))
    if hasattr(action, "consumed"):
        parts.append("用" + "、".join(map(_tile, action.consumed)))
    if hasattr(action, "tsumogiri"):
        parts.append("摸切" if action.tsumogiri else "手切")
    return " ".join(parts)


@dataclass(frozen=True)
class View:
    match_format: str
    status: str
    decision_id: str | None = None
    source: str = ""
    move: str = ""
    reference: str = ""
    reason: str = ""
    elapsed_ms: int | None = None
    expires_at: float | None = None
    notice: str = "网页模拟演示 · 非实战推荐 · 真人自行操作"


@dataclass(frozen=True)
class _Turn:
    key: str
    actions: tuple[Action, ...]
    end: float

    def project(self, decision: Decision, fmt):
        if (decision.decision_id != self.key or decision.action not in self.actions
                or decision.reference not in self.actions or not decision.reason
                or type(decision.elapsed_ms) is not int or not 0 <= decision.elapsed_ms < 5000):
            return None
        if decision.source == "cloud":
            source = "模拟 Codex"
        elif decision.source == "fallback" and decision.action == decision.reference:
            source = "模拟 Akagi 参考兜底"
        else:
            return None
        return View(fmt, "模拟结果", self.key, source, _move(decision.action),
                    "模拟 Akagi 参考 · " + _move(decision.reference),
                    decision.reason, decision.elapsed_ms, self.end)


class _Gate:
    """Observe public admission events. An empty Flow.poll alone is ambiguous."""

    def __init__(self):
        self.guard = Guard()
        self.allowed = False
        self.turn = None
        self.warning = ""

    def feed(self, row, *, now):
        result = self.guard.feed(row, now=now)
        self.allowed = result["allow"] is True
        if result["op"] == "reset":
            self.turn = None
            self.warning = ("来源断开或重置，等待重新开局" if result["reason"] == "source_reset"
                            else "失同步，等待重新开局")
        elif result["op"] == "apply" and row["kind"] == "mjai_event":
            self.turn = None
            if row["data"]["event"]["type"] == "start_game":
                self.warning = ""
        return result

    def desync(self):
        self.guard.desync()
        self.turn = None
        self.warning = "连接异常或失同步，等待重新开局"

    def reset(self):
        self.guard.reset()
        self.turn = None
        self.warning = ""


class _Tracker(Tracker):
    def __init__(self, gate, match_id, match_format):
        super().__init__(match_id, match_format)
        self.gate = gate

    def feed(self, row):
        state = super().feed(row)
        legal = state["legal"]
        if self.gate.allowed and state["snapshot"] and legal and legal.complete:
            self.gate.turn = _Turn(state["prefix"].decision_id, tuple(legal.actions),
                                   row["seen"] + 5)
        return state


class WebPanel:
    """One owner polls even on idle ticks. render(View | None) replaces or clears."""

    def __init__(self, *, tail, client, match_format, clock, render):
        gate = self._gate = _Gate()

        self._flow = Flow(tail=tail, guard=gate, tracker_factory=partial(_Tracker, gate),
                          matcher=Matcher(), client=client, match_format=match_format,
                          clock=clock)
        self._format = match_format
        self._clock = clock
        self._render = render
        self._view = None
        self._closed = False

    def _replace(self, view):
        if view != self._view:
            self._view = view
            self._render(view)
        return view

    def poll(self):
        if self._closed:
            return None
        try:
            results = self._flow.poll()
            turn = self._gate.turn
            if self._gate.warning:
                return self._replace(View(self._format, self._gate.warning))
            now = self._clock()
            if turn is None or not isfinite(now) or now >= turn.end:
                self._gate.turn = None
                return self._replace(None)
            if self._view and self._view.decision_id == turn.key:
                return self._view
            view = turn.project(results[0], self._format) if results else None
            return self._replace(view)
        except Exception:
            self.close()
            raise

    def close(self):
        if not self._closed:
            self._closed = True
            try:
                self._replace(None)
            finally:
                self._flow.close()
