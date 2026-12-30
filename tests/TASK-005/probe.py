"""Interactive Windows smoke test. Only the process's synthetic window is read."""
import os
from time import perf_counter, sleep
import tkinter as tk

from src.capture.windows import WindowSource, windows, physical


def run(root):
    root.title("TASK-005 RGB")
    root.configure(bg="#ffffff")
    tk.Frame(root, bg="#123456").place(relx=.125, rely=.15, relwidth=.5, relheight=.5)
    root.geometry("320x200+50+50")
    root.attributes("-topmost", True)

    def settle():
        root.update()
        sleep(.25)
        root.update()

    settle()
    target, = [item for item in windows()
               if item.pid == os.getpid() and item.caption == root.title()]
    src = WindowSource(target, region=(40, 30, 160, 100), base=(320, 200))

    def check(label, expected="", size=(160, 100)):
        settle()
        start = perf_counter()
        f = src.read()
        elapsed = (perf_counter()-start)*1000
        print(label, f.reason or "ok", f.rect[2:], f.dpi, round(elapsed, 2), flush=True)
        if expected:
            return f.reason == expected and f.pixels is None
        return (f.valid and f.rect[2:] == size and
                (f.pixels == (86, 52, 18)).all())

    checks = [check("first"), check("repeat")]
    cover = tk.Toplevel(root)
    cover.geometry("120x90+125+125")
    cover.attributes("-topmost", True)
    cover.lift()
    checks.append(check("covered", "occluded"))
    cover.destroy()
    checks.append(check("uncovered"))
    root.iconify()
    checks.append(check("minimized", "minimized"))
    root.deiconify()
    root.geometry("480x300+100+100")
    checks.append(check("restore", size=(240, 150)))
    root.destroy()
    checks.append(check("destroy", "lost"))
    src.close()
    assert all(checks), checks


with physical():
    run(tk.Tk())
