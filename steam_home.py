"""Home validation only. No live access unless explicitly requested and confirmed."""
import argparse
import json
from pathlib import Path
import subprocess
import sys
import time

BASE = Path(__file__).resolve().parent


def check():
    from src.vision.hand import package
    from src.vision.table import probe
    from src.vision.hud import verify
    from src.vision.steam_root import ROOT
    from src.vision.hand.review import preflight
    if sys.platform != "win32" or sys.version_info[:2] != (3, 13) or sys.maxsize <= 2**32:
        raise SystemExit("Use Windows x64 CPython 3.13 with Tcl/Tk")
    if not (ROOT == package.ROOT == probe.ROOT == verify.ROOT == BASE/"scratch/calibration/steam-v1"):
        raise SystemExit("Calibration roots differ")
    for n in ("005", "011", "012", "013"):
        print("Offline TASK-"+n, flush=True)
        subprocess.run([sys.executable, "-B", "-m", "unittest", "discover",
                        "-s", "tests/TASK-"+n, "-q"], cwd=BASE, check=True)
    preflight()
    print("Offline checks passed. No game frames captured.")


def capture():
    from src.vision.hand.capture import collect
    from src.vision.steam_root import ROOT
    if not sys.stdin.isatty() or input("仅限本人已就绪的 Steam 牌谱或练习桌。确认采集一组三帧请输入 STEAM：") != "STEAM":
        raise SystemExit("Cancelled")
    if ROOT.resolve() != ROOT:
        raise SystemExit("Refusing redirected calibration directory")
    ROOT.mkdir(parents=True, exist_ok=True)
    marker = ROOT/"CAPTURE_READY"
    marker.touch(exist_ok=False)
    try:
        print("5 秒内切回雀魂并保持牌桌静止。", flush=True)
        time.sleep(5)
        print(json.dumps(collect(ROOT)))
    finally:
        marker.unlink(missing_ok=True)


def inspect():
    from src.vision.hand.package import read_batch
    from src.vision.table.probe import inspect_pack
    from src.vision.hud.verify import verify, Templates
    from src.vision.steam_root import ROOT
    if not (ROOT/"current.json").is_file():
        raise SystemExit("BLOCKED: no local current.json")
    data, images = read_batch()
    batch = data["calibration_id"]
    print(json.dumps(dict(batch=batch, base=data["base"], dpi=data["dpi"],
                          count=len(images), regions=sorted(data["regions"]))))
    print(json.dumps(inspect_pack(ROOT, expected_id=batch)))
    print(json.dumps(verify(ROOT, Templates(), batch)))
    print("Geometry only. Recognition accuracy still requires labels and independent holdout.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("check", "capture", "inspect"))
    args = parser.parse_args()
    {"check": check, "capture": capture, "inspect": inspect}[args.mode]()
