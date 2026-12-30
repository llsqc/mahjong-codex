"""Windows 10 1903+ WGC prototype. No monitor capture path."""
import ctypes as c
from ctypes import wintypes as w
from contextlib import contextmanager
from dataclasses import dataclass, field
from threading import Event

from . import Sample, Source, table_rect

user = c.WinDLL("user32", use_last_error=True)
dwm = c.WinDLL("dwmapi")
CALLBACK = c.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)


def api(lib, name, result, *args):
    fn = getattr(lib, name)
    fn.argtypes, fn.restype = args, result
    return fn


enum = api(user, "EnumWindows", w.BOOL, CALLBACK, w.LPARAM)
visible = api(user, "IsWindowVisible", w.BOOL, w.HWND)
iconic = api(user, "IsIconic", w.BOOL, w.HWND)
owner = api(user, "GetWindowThreadProcessId", w.DWORD, w.HWND, c.POINTER(w.DWORD))
title = api(user, "GetWindowTextW", c.c_int, w.HWND, w.LPWSTR, c.c_int)
get_rect = api(user, "GetWindowRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
client_rect = api(user, "GetClientRect", w.BOOL, w.HWND, c.POINTER(w.RECT))
screen = api(user, "ClientToScreen", w.BOOL, w.HWND, c.POINTER(w.POINT))
dpi = api(user, "GetDpiForWindow", w.UINT, w.HWND)
set_context = api(user, "SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)
attribute = api(dwm, "DwmGetWindowAttribute", c.c_long, w.HWND, w.DWORD,
                c.c_void_p, w.DWORD)


@contextmanager
def physical():
    old = set_context(-4)  # PER_MONITOR_AWARE_V2, thread only
    if not old:
        raise OSError("dpi")
    try:
        yield
    finally:
        set_context(old)


@dataclass(frozen=True)
class Window:
    hwnd: int
    pid: int
    tid: int
    caption: str = field(repr=False)


def identify(hwnd):
    pid = w.DWORD()
    tid = owner(hwnd, c.byref(pid))
    buf = c.create_unicode_buffer(32768)
    title(hwnd, buf, len(buf))
    return Window(hwnd, pid.value, tid, buf.value)


def z_order():
    handles = []

    @CALLBACK
    def collect(hwnd, _):
        hidden = w.DWORD()
        if visible(hwnd) and not iconic(hwnd):
            attribute(hwnd, 14, c.byref(hidden), c.sizeof(hidden))  # CLOAKED
            if not hidden.value:
                handles.append(hwnd)
        return True

    if not enum(collect, 0):
        raise OSError("enum")
    return handles


def windows():
    return [item for hwnd in z_order() if (item := identify(hwnd)).caption and item.pid]


def bounds(hwnd, extended=False):
    r = w.RECT()
    if extended:
        if attribute(hwnd, 9, c.byref(r), c.sizeof(r)):  # EXTENDED_FRAME_BOUNDS
            return None
    elif not get_rect(hwnd, r):
        return None
    return r.left, r.top, r.right-r.left, r.bottom-r.top


def overlaps(a, b):
    x, y, w1, h1 = a
    l, t, w2, h2 = b
    return x < l+w2 and l < x+w1 and y < t+h2 and t < y+h1


class Unavailable(Exception):
    pass


class WindowSource(Source):
    def __init__(self, target: Window, *, region=None, base=None, timeout=1.0):
        super().__init__(region, base)
        if not target.hwnd or not target.pid or not target.tid or not target.caption:
            raise ValueError("selection")
        self.target = target
        self.timeout = timeout
        self.failure = None

    def _inspect(self):
        h = self.target.hwnd
        current = identify(h)
        if not current.pid:
            raise Unavailable("lost")
        if current != self.target:
            raise Unavailable("identity")
        if iconic(h):
            raise Unavailable("minimized")
        r, p = w.RECT(), w.POINT()
        if not client_rect(h, r) or not screen(h, p):
            raise Unavailable("geometry")
        client = p.x, p.y, r.right, r.bottom
        try:
            table = table_rect(client, self.region, self.base)
        except ValueError:
            raise Unavailable("region") from None
        for other in z_order():
            if other == h:
                break
            area = bounds(other, True) or bounds(other)
            if area is None or overlaps(table, area):
                raise Unavailable("occluded")
        else:
            raise Unavailable("hidden")
        return client, dpi(h), bounds(h, True), bounds(h)

    def _capture(self, before):
        from windows_capture import WindowsCapture
        client, scale, extended, outer = before
        table = table_rect(client, self.region, self.base)
        ready = Event()
        result = []
        capture = WindowsCapture(window_hwnd=self.target.hwnd, cursor_capture=False)

        @capture.event
        def on_frame_arrived(frame, control):
            if not ready.is_set():
                # The mapped buffer belongs to WGC. Retain only table pixels.
                matches = {b for b in (extended, outer, client)
                           if b and b[2:] == (frame.width, frame.height)}
                if len(matches) == 1:
                    left, top, width, height = matches.pop()
                    x, y, rw, rh = table
                    i, j = x-left, y-top
                    if 0 <= i <= width-rw and 0 <= j <= height-rh:
                        crop = frame.frame_buffer[j:j+rh, i:i+rw, :3].copy()
                        result.append(Sample(crop, table, client, scale))
                if not result:
                    result.append(Sample(reason="geometry"))
                ready.set()

        @capture.event
        def on_closed():
            ready.set()

        control = capture.start_free_threaded()
        try:
            if not ready.wait(self.timeout):
                raise Unavailable("timeout")
            if not result:
                raise Unavailable("lost")
            return result[0]
        finally:
            control.stop()

    def _sample(self):
        if self.failure:
            return Sample(reason=self.failure)
        try:
            with physical():
                before = self._inspect()
                sample = self._capture(before)
                if before != self._inspect():
                    raise Unavailable("changed")
                return sample
        except Unavailable as exc:
            if str(exc) in ("identity", "lost"):
                self.failure = str(exc)
            return Sample(reason=str(exc))
        except ImportError:
            return Sample(reason="unsupported")
        except (OSError, RuntimeError, ValueError):
            return Sample(reason="unavailable")
