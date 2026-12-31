"""In-memory review of a frozen client. No access to capture, files or publishing."""
import tkinter as tk
from tkinter import messagebox, ttk

import cv2

from .package import redact

SEATS = ("自己", "下家（右）", "对家", "上家（左）")
STEPS = {
    "hand": "手牌（不含单独摸牌）", "draw": "单独摸牌",
    **{f"river_{i}": "牌河 · " + seat for i, seat in enumerate(SEATS)},
    "center": "中央局况", "dora": "宝牌指示牌",
    **{f"meld_{i}": "副露 · " + seat for i, seat in enumerate(SEATS)},
    **{f"score_{i}": "分数 · " + seat for i, seat in enumerate(SEATS)},
    "buttons": "操作按钮", "timer": "倒计时",
}


def preflight():
    """Fail before reading any frames if the local UI cannot start."""
    try:
        root = tk.Tk()
        try:
            root.withdraw()
            ttk.Button(root, text="审核")
            root.update_idletasks()
        finally:
            root.destroy()
    except tk.TclError as exc:
        raise ReviewCancelled("本机审核界面无法启动，未采集，未消耗标记") from exc


class ReviewCancelled(RuntimeError):
    pass


def rectangle(start, end, display, base):
    """Map both dragged edges to physical client pixels, including reverse drags."""
    edges = []
    for a, b, size, pixels in zip(start, end, display, base):
        lo, hi = sorted(round(max(0, min(n, size)) * pixels / size) for n in (a, b))
        edges.append((lo, hi - lo))
    (x, w), (y, h) = edges
    return [x, y, w, h]


class Review:
    def __init__(self, root, frames, stable, initial=None):
        self.root, self.frames, self.stable = root, frames, stable
        self.names = list(STEPS)
        self.regions = {}
        self.history = []
        self.result = None
        self.reason = "审核窗口意外结束，未发布"
        self.preview = False
        self.start = self.pending = None
        self.base = frames[0].rect[2:]
        root.title("Steam 本机审核")
        root.protocol("WM_DELETE_WINDOW", lambda: self.close("关闭窗口"))
        root.bind("<Escape>", self.escape)
        self.tip = ttk.Label(root, font=("Microsoft YaHei UI", 12, "bold"))
        self.tip.pack(pady=6)
        ttk.Label(root, text="只选牌桌信息，避开昵称、头像、UID、聊天和通知。不确定就跳过。").pack()
        bar = ttk.Frame(root)
        bar.pack(side="bottom", pady=8)
        self.choice = ttk.Combobox(bar, state="readonly", width=25)
        self.choice.grid(row=0, column=0, columnspan=2, padx=4)
        self.choice.bind("<<ComboboxSelected>>", lambda _: self.step(self.choice.current()))
        self.buttons = {}
        for label, action in [("保存选框", self.save), ("跳过", self.next), ("撤销", self.undo),
                              ("删除此区", self.remove), ("预览", self.show_mask),
                              ("返回修改", self.edit), ("确认发布", self.approve)]:
            button = ttk.Button(bar, text=label, command=action)
            slot = len(self.buttons) + 2
            self.buttons[label] = button
            button.grid(row=slot//5, column=slot%5, padx=3, pady=2)
        w, h = self.base
        scale = min(1, (root.winfo_screenwidth()-80)/w, (root.winfo_screenheight()-240)/h)
        self.display = (max(1, round(w*scale)), max(1, round(h*scale)))
        self.canvas = tk.Canvas(root, width=self.display[0], height=self.display[1],
                                highlightthickness=0, cursor="crosshair")
        self.canvas.pack(pady=5)
        self.canvas.bind("<ButtonPress-1>", self.begin)
        self.canvas.bind("<B1-Motion>", self.drag)
        self.canvas.bind("<ButtonRelease-1>", self.finish)
        for name, rect in (initial or {}).items():
            if stable(frames, name, rect):
                self.regions[name] = rect
        self.step(0)
        if self.regions:
            self.show_mask()

    def render(self):
        image = self.frames[0].pixels
        if self.preview:
            image = redact(image, self.regions)
        scaled = cv2.resize(image, self.display, interpolation=cv2.INTER_AREA)
        # PPM in memory only. No image filenames, clipboard or temporary files.
        self.photo = tk.PhotoImage(master=self.root, data=cv2.imencode(".ppm", scaled)[1].tobytes(),
                                   format="PPM")
        self.canvas.delete("all")
        self.canvas.create_image(0, 0, anchor="nw", image=self.photo)
        self.choice.configure(values=[("✓ " if n in self.regions else "") + STEPS[n]
                                      for n in self.names], state="disabled" if self.preview else "readonly")
        self.choice.current(self.index)
        for name, button in self.buttons.items():
            enabled = self.preview == (name in ("确认发布", "返回修改"))
            if name == "保存选框":
                enabled = enabled and self.pending is not None
            if name == "预览":
                enabled = enabled and bool(self.regions) and self.pending is None
            button.configure(state="normal" if enabled else "disabled")

    def step(self, index):
        self.index = index
        self.start = self.pending = None
        self.render()
        name = self.names[index]
        self.tip.configure(text=f"第 {index+1} 步　拖动鼠标框住{STEPS[name]}。没有就点「跳过」。")
        if name in self.regions:
            x, y, w, h = self.regions[name]
            sx, sy = (a/b for a, b in zip(self.display, self.base))
            self.canvas.create_rectangle(x*sx, y*sy, (x+w)*sx, (y+h)*sy,
                                         outline="#00ff80", width=2, tags="roi")

    def begin(self, event):
        if not self.preview:
            self.start = (event.x, event.y)
            self.pending = None
            self.buttons["预览"].configure(state="disabled")
            self.buttons["保存选框"].configure(state="disabled")

    def drag(self, event):
        if self.start is not None:
            self.canvas.delete("roi")
            self.canvas.create_rectangle(*self.start, event.x, event.y,
                                         outline="#00ffff", width=2, tags="roi")

    def finish(self, event):
        if self.start is None:
            return
        self.drag(event)
        rect = rectangle(self.start, (event.x, event.y), self.display, self.base)
        self.start = None
        if min(rect[2:]) < 2 or not self.stable(self.frames, self.names[self.index], rect):
            self.step(self.index)
            self.tip.configure(text="选框太小、全黑或画面有变化。请重新拖框，或点「跳过」。")
            return
        self.pending = rect
        self.buttons["保存选框"].configure(state="normal")
        self.tip.configure(text="检查蓝框内的内容。正确就点「保存选框」，否则重新拖框。")

    def save(self):
        if self.pending is not None and not self.preview:
            self.history.append((self.index, self.regions.copy()))
            self.regions[self.names[self.index]] = self.pending
            self.next()

    def next(self):
        if self.index+1 == len(self.names) and self.regions:
            self.pending = None
            self.show_mask()
        else:
            self.step((self.index+1) % len(self.names))

    def remove(self):
        name = self.names[self.index]
        if name in self.regions:
            self.history.append((self.index, self.regions.copy()))
            del self.regions[name]
        self.step(self.index)

    def undo(self):
        index = self.index
        if self.pending is None and self.history:
            index, self.regions = self.history.pop()
        self.step(index)

    def show_mask(self):
        if self.regions and self.pending is None:
            self.preview = True
            self.render()
            self.tip.configure(text=f"已选 {len(self.regions)} 区。逐一检查黑底上保留的内容，有隐私请点「返回修改」。")

    def edit(self):
        self.preview = False
        self.step(self.index)

    def approve(self):
        if self.preview and self.regions and messagebox.askyesno(
                "确认本地发布", "确认所有保留区域均无私人信息，并发布到本地共享目录？",
                default="no", parent=self.root):
            self.result = self.regions.copy()
            self.root.quit()

    def escape(self, event):
        if self.preview:
            self.edit()
        elif self.pending is not None or self.start is not None:
            self.step(self.index)
        else:
            self.close("按下 Esc")

    def close(self, reason):
        if messagebox.askyesno("放弃本次审核？", "退出会丢弃本次画面和选框，无法恢复。确定放弃？",
                               default="no", parent=self.root):
            self.reason = reason + "，已确认放弃，未发布"
            self.root.quit()


def run(frames, stable, initial=None):
    root = tk.Tk()
    ui = None
    try:
        ui = Review(root, frames, stable, initial)
        root.mainloop()
        if ui.result is None:
            raise ReviewCancelled(ui.reason)
        return ui.result
    finally:
        if ui is not None:
            ui.frames = ui.photo = None
        root.destroy()
