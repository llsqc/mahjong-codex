"""Synthetic host only. Run python -m src.overlay from the checkout root."""
import json
import sys
from pathlib import Path
from time import monotonic

from PySide6.QtCore import QEvent, QPoint
from PySide6.QtWidgets import QApplication, QCheckBox, QHBoxLayout, QLabel, QPushButton, QVBoxLayout, QWidget

from src.domain import Answer, Request
from . import Overlay, Result


def sample():
    data = json.loads((Path(__file__).resolve().parents[2] / "contracts/example.json").read_text("utf8"))
    return Request.from_fixture(data), Answer(data["answer"])


class Table(QWidget):
    def __init__(self):
        super().__init__()
        self.view = Overlay()
        self.request, self.answer = sample()
        self.setWindowTitle("MahjongCodex  /  合成牌桌")
        self.resize(690, 420)
        layout = QVBoxLayout(self)
        layout.addWidget(QLabel("离线演示  ·  合成数据     拖动卡片调整位置，切回本窗后点「新决策」。"))
        buttons = QHBoxLayout()
        layout.addLayout(buttons)
        for title, callback in (("新决策", self.start), ("换局 / 清除", self.view.invalidate)):
            button = QPushButton(title)
            button.clicked.connect(callback)
            buttons.addWidget(button)
        for title, callback in (("穿透", self.view.set_through), ("暂停", self.view.set_paused),
                                ("隐藏", self.view.set_hidden)):
            box = QCheckBox(title)
            box.toggled.connect(callback)
            buttons.addWidget(box)
        self.pad = QPushButton("穿透测试区  ·  点击卡片下方按钮")
        self.pad.clicked.connect(lambda: self.pad.setText("测试区收到点击"))
        layout.addWidget(self.pad, 1)

    def follow(self):
        origin = self.screen().geometry().topLeft()
        delta = self.mapToGlobal(QPoint(0, 76)) - origin
        scale = self.devicePixelRatioF()
        self.view.place((origin + delta * scale).toTuple(), 96 * scale, origin.toTuple())

    def moveEvent(self, event):
        self.follow()

    def changeEvent(self, event):
        super().changeEvent(event)
        if event.type() == QEvent.DevicePixelRatioChange:
            self.follow()
        if event.type() == QEvent.ActivationChange and not self.isActiveWindow():
            self.view.invalidate()

    def hideEvent(self, event):
        self.view.invalidate()
        super().hideEvent(event)

    def start(self):
        if self.isActiveWindow():
            self.follow()
            version = self.view.begin(self.request, monotonic() + 30)
            if version is not None:
                self.view.final.emit(Result(version, self.answer, "本地", "balanced", 3200, 0, 8))


if __name__ == "__main__":
    app = QApplication(sys.argv)
    table = Table()
    table.show()
    sys.exit(app.exec())
