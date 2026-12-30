"""Single authorized WGC burst. No desktop fallback or input injection."""
import json
import subprocess
from time import sleep

import cv2
import numpy as np

from .package import ROOT, REGION, check, publish, redact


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


def review(frames):
    """Optional on-device human review. Never send the preview to a model."""
    regions = {}
    try:
        while True:
            name = input("Verified region name, blank to review: ").strip()
            if not name:
                break
            check(REGION.fullmatch(name))
            rect = cv2.selectROI("Local Steam client", frames[0].pixels, False, False)
            if min(rect[2:]) > 0:
                regions[name] = list(map(int, rect))
        check(regions)
        cv2.imshow("Only verified public pixels - press Y to approve", redact(frames[0].pixels, regions))
        check(cv2.waitKey(0) == ord("y"))
        return regions
    finally:
        cv2.destroyAllWindows()


def collect(root=ROOT, choose=detect_hand):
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
    args = parser.parse_args()
    print(json.dumps(collect(choose=review if args.review else detect_hand)))
