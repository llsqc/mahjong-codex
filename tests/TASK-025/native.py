"""Run in a fresh interpreter on an invisible private desktop. Never switch desktops."""
import ctypes as c
from ctypes.wintypes import HWND, POINT, RECT
import os
from pathlib import Path
import sys
import threading
import unittest

user = c.WinDLL("user32", use_last_error=True)
user.CreateDesktopW.restype = c.c_void_p
desktop = user.CreateDesktopW("Overlay025_" + str(os.getpid()), None, None, 0, 0x1ff, None)
if not desktop or not user.SetThreadDesktop(c.c_void_p(desktop)):
    raise c.WinError(c.get_last_error())

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from PySide6.QtCore import QPoint, Qt
from PySide6.QtTest import QTest
from PySide6.QtWidgets import QApplication, QWidget

from src.domain import Answer
from src.overlay import Result
from src.overlay.__main__ import Table

app = QApplication([])
user.WindowFromPoint.restype = user.GetFocus.restype = user.GetActiveWindow.restype = HWND


def bounds(widget):
    rect = RECT()
    if not user.GetWindowRect(HWND(widget.winId()), c.byref(rect)):
        raise c.WinError()
    return rect


class Desktop(unittest.TestCase):
    def setUp(self):
        self.table = Table()
        self.view = self.table.view
        self.table.move(50, 50)
        self.table.show()
        user.SetActiveWindow(HWND(self.table.winId()))
        self.table.pad.setFocus()
        QTest.qWait(30)
        self.assertTrue(self.table.isActiveWindow())

    def tearDown(self):
        self.table.close()
        self.view.close()
        app.processEvents()

    def clear(self):
        self.assertFalse(self.view.isVisible())
        self.assertTrue(all(not line.text() for line in self.view.lines.values()))

    def test_native(self):
        view = self.view
        focus = user.GetFocus()
        self.assertTrue(focus)
        self.table.start()
        QTest.qWait(50)
        self.assertTrue(view.isVisible())
        self.assertIn("本地", view.lines["source"].text())
        self.assertIn("半庄战 · 东四局", view.lines["context"].text())
        self.assertIn("进张 8", view.lines["stats"].text())
        handle = HWND(view.winId())
        self.assertTrue(user.GetWindowLongW(handle, -20) & 8)  # WS_EX_TOPMOST
        self.assertEqual(user.SendMessageW(handle, 0x21, self.table.winId(), 1), 3)
        self.assertEqual(user.GetFocus(), focus)
        self.assertEqual(user.GetActiveWindow(), self.table.winId())
        rect = bounds(view)
        scale = view.devicePixelRatioF()
        print("DPR", scale, "width", rect.right - rect.left, "height", rect.bottom - rect.top)
        self.assertAlmostEqual(rect.right - rect.left, scale * 390, delta=1)
        point = POINT(rect.left + 60, rect.top + 60)
        self.assertEqual(user.WindowFromPoint(point), view.winId())
        view.set_through(True)
        QTest.qWait(20)
        self.assertEqual(user.WindowFromPoint(point), self.table.winId())
        view.set_through(False)
        QTest.qWait(20)
        self.assertEqual(user.WindowFromPoint(point), view.winId())
        self.assertEqual(user.GetFocus(), focus)
        self.assertEqual(user.GetActiveWindow(), self.table.winId())
        other = QWidget()
        other.show()
        user.SetActiveWindow(HWND(other.winId()))
        app.processEvents()
        self.clear()
        user.SetActiveWindow(HWND(self.table.winId()))
        app.processEvents()
        self.table.start()
        self.assertIsNotNone(view.request)
        user.SetActiveWindow(HWND(other.winId()))
        app.processEvents()
        self.clear()
        other.close()

    def test_drag_and_move(self):
        self.table.start()
        QTest.qWait(30)
        view = self.view
        start = view.pos()
        QTest.mousePress(view, Qt.LeftButton, pos=QPoint(20, 20))
        QTest.mouseMove(view, QPoint(60, 40))
        QTest.mouseRelease(view, Qt.LeftButton, pos=QPoint(20, 20))
        self.assertEqual(view.pos(), start + QPoint(40, 20))
        self.table.move(self.table.pos() + QPoint(30, 30))
        app.processEvents()
        self.assertEqual(view.pos(), start + QPoint(70, 50))
        for dpi in (96, 144):
            view.place((-1920 + 2 * dpi, dpi), dpi, (-1920, 0))
            self.assertEqual(view.pos(), QPoint(-1728, 96) + view.offset)

    def test_early_through_and_timeout(self):
        view = self.view
        view.set_through(True)
        self.table.start()
        QTest.qWait(40)
        self.assertTrue(view.isVisible())
        rect = bounds(view)
        point = POINT(rect.left + 60, rect.top + 60)
        self.assertEqual(user.WindowFromPoint(point), self.table.winId())
        view.set_paused(True)
        self.clear()
        view.set_paused(False)
        ticket = view.begin(self.table.request, view.clock() + 0.25)
        view.final.emit(Result(ticket, self.table.answer, "Akagi", None, 30))
        QTest.qWait(40)
        self.assertIn("Akagi", view.lines["source"].text())
        self.assertIn("未应用", view.lines["stats"].text())
        self.assertEqual(user.WindowFromPoint(point), self.table.winId())
        QTest.qWait(250)
        self.clear()

    def test_lifecycle(self):
        view = self.view
        now = [1.0]
        view.clock = lambda: now[0]
        version = view.begin(self.table.request, 5)
        def send(v, answer=self.table.answer, source="Codex"):
            item = Result(v, answer, source, "safe", 850)
            worker = threading.Thread(target=view.final.emit, args=(item,))
            worker.start()
            worker.join()

        send(version)
        latest = view.begin(self.table.request, 5)
        for field, value in (("decision_id", "sample/2/8"), ("action_id", "x"), ("fact_ids", ["x"])):
            send(latest, Answer(dict(self.table.answer.to_dict(), **{field: value})))
        app.processEvents()
        self.clear()
        send(latest)
        send(latest, source="Akagi")
        app.processEvents()
        self.assertIn("Codex", view.lines["source"].text())
        self.assertIn("九万", view.lines["action"].text())
        self.assertEqual(view.lines["reason"].text(), self.table.answer.reason)
        self.assertEqual(view.lines["reason"].textFormat(), Qt.PlainText)
        now[0] = 5
        view.expire()
        self.clear()
        for toggle in (view.set_hidden, view.set_paused):
            ticket = view.begin(self.table.request, 9)
            send(ticket)
            toggle(True)
            self.assertIsNone(view.begin(self.table.request, 9))
            toggle(False)
            app.processEvents()
            self.clear()
        send(view.begin(self.table.request, 9))
        now[0] = 10
        app.processEvents()
        self.clear()


unittest.main(verbosity=2)
