"""Chrome ROI-only integration probe. Never acquire a desktop DC."""
import argparse
from statistics import median
from time import perf_counter, sleep

import numpy as np

from src.capture import Sample
from src.capture.windows import (WindowSource, Unavailable, api, bounds, c, identify,
                                 screen, user, visible, w)

gdi = c.WinDLL("gdi32")
H, I = w.HANDLE, c.c_int
get_dc = api(user, "GetDC", H, H)
release = api(user, "ReleaseDC", I, H, H)
compatible = api(gdi, "CreateCompatibleDC", H, H)
delete_dc = api(gdi, "DeleteDC", I, H)
delete_obj = api(gdi, "DeleteObject", I, H)
select = api(gdi, "SelectObject", H, H, H)
dib = api(gdi, "CreateDIBSection", H, H, c.c_void_p, I, c.POINTER(c.c_void_p), H, I)
blit = api(gdi, "BitBlt", I, H, I, I, I, I, H, I, I, w.DWORD)
is_child = api(user, "IsChild", I, H, H)
class_name = api(user, "GetClassNameW", I, H, w.LPWSTR, I)


def read_region(hwnd, x, y, width, height):
    if not hwnd:
        raise Unavailable("selection")
    dc = get_dc(hwnd)
    if not dc:
        raise Unavailable("dc")
    mem = bitmap = old = None
    try:
        mem = compatible(dc)
        ptr = c.c_void_p()
        header = (I * 10)(40, width, -height, (32 << 16) | 1)
        bitmap = dib(dc, header, 0, c.byref(ptr), None, 0)
        if not mem or not bitmap or not ptr.value:
            raise Unavailable("bitmap")
        old = select(mem, bitmap)
        if not old or not blit(mem, 0, 0, width, height, dc, x, y, 0x00CC0020):
            raise Unavailable("blit")
        gdi.GdiFlush()
        data = (c.c_ubyte * (width * height * 4)).from_address(ptr.value)
        return np.ctypeslib.as_array(data).reshape(height, width, 4)[:, :, :3].copy()
    finally:
        if old:
            select(mem, old)
        if bitmap:
            delete_obj(bitmap)
        if mem:
            delete_dc(mem)
        release(hwnd, dc)


class WebProbe(WindowSource):
    def __init__(self, target, child, size, mode):
        super().__init__(target)
        self.child = child
        self.size = size
        self.mode = mode
        if mode == "fullscreen":
            width, height = size
            self.region = ((width-960)//2, (height-540)//2, 960, 540)
            self.base = size

    def _inspect(self):
        client, dpi, extended, outer = super()._inspect()
        name = c.create_unicode_buffer(128)
        class_name(self.child, name, len(name))
        if (not is_child(self.target.hwnd, self.child) or not visible(self.child)
                or name.value != "Chrome_RenderWidgetHostHWND"):
            raise Unavailable("renderer")
        box = bounds(self.child)
        origin = w.POINT()
        if (not box or box[2:] != self.size or not screen(self.child, origin)
                or (origin.x, origin.y) != box[:2]):
            raise Unavailable("geometry")
        if self.mode == "fullscreen" and not (box == client == extended == outer):
            raise Unavailable("fullscreen_required")
        x, y, width, height = box
        left, top, cw, ch = client
        rx, ry = x + (width-960)//2, y + (height-540)//2
        if not (960 <= width and 540 <= height and left <= rx and top <= ry
                and rx + 960 <= left + cw and ry + 540 <= top + ch):
            raise Unavailable("geometry")
        return client, dpi, extended, outer, box

    def _capture(self, before):
        client, dpi, _, _, (x, y, width, height) = before
        a, b = (width-960)//2, (height-540)//2
        rect = x+a, y+b, 960, 540
        if self.mode == "fullscreen":
            return super()._capture(before[:4])
        if self.mode == "child":
            pixels = read_region(self.child, a, b, 960, 540)
        else:
            pixels = read_region(self.target.hwnd, rect[0]-client[0],
                                 rect[1]-client[1], 960, 540)
        return Sample(pixels, rect, rect, dpi)


def run(source, seconds):
    end = perf_counter() + seconds
    times = []
    last = None
    while perf_counter() < end:
        start = perf_counter()
        f = source.read()
        ms = (perf_counter()-start)*1000
        state = f.reason or "ok"
        if state != last:
            print(f.seq, state, f.dpi, f.rect[2:], round(ms, 2), f.pixels is None)
            last = state
        if f.valid:
            if f.pixels.shape != (540, 960, 3) or f.pixels.min() == f.pixels.max():
                raise SystemExit("invalid content")
            times.append(ms)
        elif state not in ("occluded", "minimized", "changed"):
            raise SystemExit(state)
        sleep(.25)
    print("total", f.seq, "valid", len(times))
    if len(times) > 1:
        warm = sorted(times[1:])
        print("first/median/p95", *(round(v, 2) for v in
              (times[0], median(warm), warm[(95*len(warm)-1)//100])))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    for key in ("pid", "hwnd", "child", "width", "height", "seconds"):
        parser.add_argument(key, type=int)
    parser.add_argument("mode", choices=("child", "client", "fullscreen"))
    args = parser.parse_args()
    target = identify(args.hwnd)
    if target.pid != args.pid or "雀魂" not in target.caption or args.seconds <= 0:
        parser.error("verify target")
    probe = WebProbe(target, args.child, (args.width, args.height), args.mode)
    try:
        run(probe, args.seconds)
    finally:
        probe.close()
