"""Single authorized WGC burst. No desktop fallback or input injection."""
import json
import subprocess
from time import sleep

import cv2
import numpy as np

from .package import ROOT, check, publish, redact, validate


def select_window():
    from src.capture.windows import windows

    # Check all processes, including minimized instances. Return no path or caption.
    script = r"""
    $g = @(Get-Process -Name Jantama_MahjongSoul -ErrorAction SilentlyContinue)
    if ($g.Count -ne 1 -or !$g[0].MainWindowHandle -or
        $g[0].Path -notmatch '\\steamapps\\common\\[^\\]+\\Jantama_MahjongSoul\.exe$') {exit 1}
    Write-Output $g[0].Id
    Write-Output $g[0].MainWindowHandle.ToInt64()
    """
    result = subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", script],
                            capture_output=True, timeout=8, creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode:
        raise RuntimeError("steam_selection")
    pid, hwnd = map(int, result.stdout.split())
    candidates = [w for w in windows() if w.pid == pid]
    if len(candidates) != 1 or candidates[0].hwnd != hwnd:
        raise RuntimeError("ambiguous_or_hidden")
    return candidates[0]


def detect_hand(frames):
    """Keep only isolated, uniform bright tile faces in owned capture buffers."""
    h, w = frames[0].pixels.shape[:2]
    check(w >= 640 and h >= 360)
    mask = cv2.inRange(frames[0].pixels[h * 4 // 5:], (155, 165, 165), (255, 255, 255))
    contours, _ = cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    faces = sorted(cv2.boundingRect(c) for c in contours
                   if cv2.contourArea(c) > w * h * .001)
    check(len(faces) in (13, 14))
    x, y, width, height = faces[0]
    check(.035*w <= width <= .07*w and 1.14*width < height < 1.85*width)
    pitch = (faces[12][0] - x) / 12
    check(width <= pitch < width*1.12)
    for i, (left, top, a, b) in enumerate(faces):
        check(abs(top-y) <= 2 and abs(width-a) <= 2 and abs(height-b) <= 2)
        check(abs(left-x-i*pitch) <= 2 if i < 13 else .1*pitch < left-x-i*pitch < pitch)
        face = mask[top:top+b, left:left+a]
        check(np.mean(face > 0) > .55 and all(np.mean(edge > 0) > .8 for edge in
              (face[3], face[-4], face[:, 3], face[:, -4])))
    regions = {"hand": [x, y + h*4//5, faces[12][0]+faces[12][2]-x, height]}
    if len(faces) == 14:
        left, top, a, b = faces[-1]
        regions["draw"] = [left, top + h*4//5, a, b]
    # Remove all pixels outside the detected tile faces, including gaps.
    for frame in frames:
        clean = np.zeros_like(frame.pixels)
        for left, top, a, b in faces:
            top += h*4//5
            clean[top:top+b, left:left+a] = frame.pixels[top:top+b, left:left+a]
        frame.pixels[:] = clean
    return regions


def stable_region(frames, name, rect):
    """Reject a changing or empty crop before asking for final approval."""
    validate(list(frames[0].rect[2:]), frames[0].dpi, {name: rect})
    x, y, w, h = rect
    crops = [frame.pixels[y:y+h, x:x+w] for frame in frames]
    return crops[0].any() and all(np.array_equal(crops[0], c) for c in crops[1:])


KEYS = dict(zip("hdc0123mnbvsqrtauf",
                "hand draw center river_0 river_1 river_2 river_3 meld_0 meld_1 meld_2 "
                "meld_3 score_0 score_1 score_2 score_3 dora buttons timer".split()))


def review(frames):
    """Local keyboard-only menu, with mouse selection on a frozen client."""
    regions = {}
    title = "Local Steam review"
    status = "Choose a key, drag a safe rectangle, press Enter. C cancels the drag."
    try:
        while True:
            menu = np.zeros((340, 840, 3), np.uint8)
            for i, (key, name) in enumerate(KEYS.items()):
                color = (80, 230, 80) if name in regions else (230, 230, 230)
                cv2.putText(menu, f"{key}  {name}", (20 + 265*(i//6), 30+36*(i%6)),
                            cv2.FONT_HERSHEY_SIMPLEX, .65, color, 1, cv2.LINE_AA)
            for i, line in enumerate((status, "Repeat key to replace. Backspace undoes last selection.",
                                      "Enter previews mask. ESC aborts. No private pixels allowed.")):
                cv2.putText(menu, line, (15, 245+35*i), cv2.FONT_HERSHEY_SIMPLEX,
                            .56, (255, 255, 255), 1, cv2.LINE_AA)
            cv2.imshow(title, menu)
            key = cv2.waitKey(0)
            check(key >= 0 and key != 27)
            if key == 8 and regions:
                regions.popitem()
            elif key in (10, 13) and regions:
                preview = "Check every crop - lowercase y publishes, any other key edits"
                cv2.imshow(preview, redact(frames[0].pixels, regions))
                approve = cv2.waitKey(0)
                cv2.destroyWindow(preview)
                if approve == ord("y"):
                    return regions
            elif chr(key & 255) in KEYS:
                name = KEYS[chr(key & 255)]
                window = "Select " + name
                rect = list(map(int, cv2.selectROI(window, frames[0].pixels, False, False)))
                cv2.destroyWindow(window)
                if min(rect[2:]) > 0:
                    if stable_region(frames, name, rect):
                        regions.pop(name, None)
                        regions[name] = rect
                        status = name + " selected"
                    else:
                        status = name + " changed or empty. Select a smaller stable area."
    finally:
        cv2.destroyAllWindows()


def collect(root=ROOT, choose=review):
    from src.capture.windows import WindowSource

    marker = root / "CAPTURE_READY"
    if not marker.is_file() or marker.is_symlink():
        raise RuntimeError("not_ready")
    target = select_window()
    source = WindowSource(target)
    frames = []
    try:
        for i in range(3):
            if i:
                sleep(.15)
            check(marker.is_file() and not marker.is_symlink())
            frame = source.read()
            if not frame.valid:
                raise RuntimeError(frame.reason)
            if frames:
                check((frame.rect, frame.dpi) == (frames[0].rect, frames[0].dpi))
            frames.append(frame)
        check(select_window() == target)
    finally:
        source.close()
        if frames:
            marker.unlink()
    return publish(root, frames, choose(frames))


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser()
    parser.add_argument("--review", action="store_true", help="local human selection and approval")
    parser.add_argument("--hand-only", action="store_true", help="explicit single-region mode")
    args = parser.parse_args()
    print(json.dumps(collect(choose=detect_hand if args.hand_only and not args.review else review)))
