"""Non-activating Qt view. Only the host controls lifecycle and provenance."""
import sys
from dataclasses import dataclass
from time import monotonic

from PySide6.QtCore import QPoint, Qt, QTimer, Signal, Slot
from PySide6.QtWidgets import QFrame, QLabel, QVBoxLayout, QWidget

from src.domain import Answer, Request


def tile(code):
    n, suit = code
    if suit == "z":
        return "东南西北白发中"[int(n) - 1]
    return ("赤五" if n == "0" else "〇一二三四五六七八九"[int(n)]) + dict(m="万", p="筒", s="索")[suit]


def action_text(action):
    verb = dict(discard="打", riichi="立直打", chi="吃", pon="碰", ankan="暗杠",
                kakan="加杠", daiminkan="大明杠", ron="荣和", tsumo="自摸", **{"pass": "过"})
    parts = [verb[action.kind]]
    if getattr(action, "tile", None):
        parts.append(tile(action.tile))
    if getattr(action, "consumed", None):
        parts.append("用 " + "、".join(map(tile, action.consumed)))
    if hasattr(action, "tsumogiri"):
        parts.append("摸切" if action.tsumogiri else "手切")
    return "  ".join(parts)


@dataclass(frozen=True)
class Result:
    """Final, semantically checked result. Metadata comes from the application."""
    version: int
    answer: Answer
    source: str
    applied_style: str | None
    elapsed_ms: int
    shanten: int | None = None
    ukeire: int | None = None

    def __post_init__(self):
        if type(self.version) is not int or not isinstance(self.answer, Answer):
            raise ValueError("decision")
        for value in (self.shanten, self.ukeire):
            if value is not None and type(value) is not int:
                raise ValueError("metric")
        if self.source not in ("Codex", "Akagi", "本地"):
            raise ValueError("source")
        if self.applied_style not in (None, "balanced", "safe", "high_value"):
            raise ValueError("style")
        if type(self.elapsed_ms) is not int or self.elapsed_ms < 0:
            raise ValueError("elapsed")


class Overlay(QWidget):
    # begin / invalidate / place are GUI-thread calls. Workers only emit final.
    final = Signal(object)

    def __init__(self, clock=monotonic):
        super().__init__(None, Qt.Tool | Qt.FramelessWindowHint |
                         Qt.WindowStaysOnTopHint | Qt.WindowDoesNotAcceptFocus)
        self.setAttribute(Qt.WA_ShowWithoutActivating)
        self.setAttribute(Qt.WA_TranslucentBackground)
        self.setFocusPolicy(Qt.NoFocus)
        self.setFixedWidth(390)
        self.clock = clock
        self.version = 0
        self.request = None
        self.paused = False
        self.concealed = False
        self.through = False
        self.anchor = QPoint()
        self.offset = QPoint(16, 16)
        self.drag = None
        self.timer = QTimer(self)
        self.timer.setSingleShot(True)
        self.timer.setTimerType(Qt.PreciseTimer)
        self.timer.timeout.connect(self.expire)
        self.final.connect(self._render, Qt.QueuedConnection)

        outer = QVBoxLayout(self)
        outer.setContentsMargins(0, 0, 0, 0)
        panel = QFrame()
        panel.setObjectName("panel")
        outer.addWidget(panel)
        layout = QVBoxLayout(panel)
        layout.setContentsMargins(18, 14, 18, 14)
        layout.setSpacing(7)
        self.lines = {}
        for name in ("context", "action", "reason", "stats", "source"):
            line = QLabel()
            line.setObjectName(name)
            line.setTextFormat(Qt.PlainText)
            line.setWordWrap(True)
            line.setAttribute(Qt.WA_TransparentForMouseEvents)
            self.lines[name] = line
            layout.addWidget(line)
        self.setStyleSheet("""
            #panel { background: rgba(16,30,43,242); border: 1px solid #476271;
                     border-radius: 14px; }
            QLabel { color: #b4c9d9; font: 14px "Microsoft YaHei UI"; }
            #action { font-size: 24px; font-weight: bold; color: #71ebcb; }
            #reason { color: white; font-size: 17px; }
            #source { border-top: 1px solid #395364; padding-top: 7px; color: #ffc987; }
        """)

    def nativeEvent(self, kind, message):
        if sys.platform == "win32":
            from ctypes.wintypes import MSG
            if MSG.from_address(int(message)).message == 0x21:  # WM_MOUSEACTIVATE
                return True, 3  # MA_NOACTIVATE, keep the click for dragging
        return super().nativeEvent(kind, message)

    def set_through(self, enabled):
        self.drag = None
        if sys.platform != "win32":
            self.winId()
            self.windowHandle().setFlag(Qt.WindowTransparentForInput, enabled)
            self.through = enabled
            return
        from ctypes import windll, wintypes
        user = windll.user32
        handle = wintypes.HWND(self.winId())
        # Qt's layered window can retain WS_EX_TRANSPARENT after a flag toggle.
        style = user.GetWindowLongW(handle, -20)
        user.SetWindowLongW(handle, -20, style | 0x20 if enabled else style & ~0x20)
        self.through = bool(user.GetWindowLongW(handle, -20) & 0x20)
        if self.through != enabled:
            self.invalidate()
            raise OSError("Cannot change overlay input mode")

    def place(self, physical_origin, dpi, screen_origin=(0, 0)):
        # On Windows monitor origins stay in native coordinates in Qt's virtual desktop.
        self.anchor = QPoint(*(base + round((pos - base) * 96 / dpi)
                               for pos, base in zip(physical_origin, screen_origin)))
        self.move(self.anchor + self.offset)

    def mousePressEvent(self, event):
        if not self.through and event.button() == Qt.LeftButton:
            self.drag = event.globalPosition().toPoint() - self.pos()

    def mouseMoveEvent(self, event):
        if self.drag is not None:
            self.offset = event.globalPosition().toPoint() - self.drag - self.anchor
            self.move(self.anchor + self.offset)

    def mouseReleaseEvent(self, event):
        self.drag = None

    def hideEvent(self, event):
        if self.request is not None:
            self.invalidate()
        super().hideEvent(event)

    def invalidate(self):
        self.version += 1
        self.request = self.drag = None
        self.timer.stop()
        for line in self.lines.values():
            line.clear()
        if self.isVisible():
            self.hide()

    def set_paused(self, value):
        self.paused = value
        if value:
            self.invalidate()

    def set_hidden(self, value):
        self.concealed = value
        if value:
            self.invalidate()

    def begin(self, request: Request, deadline: float):
        """Open a fresh generation with an absolute monotonic deadline in seconds."""
        self.invalidate()
        if self.paused or self.concealed or deadline <= self.clock():
            return None
        self.request = request
        self.deadline = deadline
        self.finished = False
        self.expire()
        return self.version if self.request is not None else None

    def expire(self):
        if self.request is None:
            return
        remaining = self.deadline - self.clock()
        if remaining <= 0:
            self.invalidate()
        else:
            self.timer.start(max(1, round(remaining * 1000)))

    @Slot(object)
    def _render(self, result):
        self.expire()
        if (self.request is None or self.finished or not isinstance(result, Result)
                or result.version != self.version):
            return
        answer = result.answer
        try:
            self.request.validate_answer(answer)
        except ValueError:
            return
        action = next(a for a in self.request.actions if a.id == answer.action_id)
        if result.source == "Akagi" and action.id != self.request.akagi.action_id:
            return
        state = self.request.state
        match = {"east_only": "东风战", "hanchan": "半庄战"}.get(state.match_format, "赛制待确认")
        wind = dict(E="东", S="南", W="西", N="北").get(state.round_wind, "?")
        number = "？一二三四"[state.round_number or 0]
        style = dict(balanced="均衡", safe="安全", high_value="高打点").get(result.applied_style, "未应用")
        honba = state.honba if state.honba is not None else "?"
        shanten = result.shanten if result.shanten is not None else "—"
        ukeire = result.ukeire if result.ukeire is not None else "—"
        self.lines["context"].setText(f"MahjongCodex    {match} · {wind}{number}局 · {honba} 本场")
        self.lines["action"].setText(action_text(action))
        self.lines["reason"].setText(answer.reason)
        self.lines["stats"].setText(f"向听 {shanten}     进张 {ukeire}     策略 {style}")
        self.lines["source"].setText(f"来源  {result.source}     已用 {result.elapsed_ms / 1000:.1f} 秒")
        self.finished = True
        self.adjustSize()
        self.show()
