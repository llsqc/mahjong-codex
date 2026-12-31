"""Explicit, synthetic-only suites. Never discover tests at repository level."""
import argparse
from contextlib import redirect_stderr, redirect_stdout
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
BASE = {
    "042": ("offline", 17), "046": ("melds", 9), "049": ("recovery", 13),
    "053": ("quality", 9), "055": ("endgame", 8), "056": ("special", 8),
    "058": ("search", 7), "059": ("reviewlog", 14),
}
DIGEST = "61adf7daaf483fc64452464ab527f70de5352f5f211067dd8ab0d29b18b105f3"


def quality():
    from benchmarks.quality import __main__ as bench

    result = bench.run()
    actual = json.dumps(result, sort_keys=True, separators=(",", ":"))
    frozen = (ROOT / "reports/TASK-053/baseline.json").read_text("utf8").strip()
    matched = actual == frozen and hashlib.sha256(frozen.encode()).hexdigest() == DIGEST
    groups = {}
    for name in ("all", "east_only", "hanchan", "attack", "defense", "comeback",
                 "hold", "ending", "control"):
        counts = result["summary"][name]
        total = int(counts["total"])
        groups[name] = {
            key: {"count": int(counts[key]), "rate": round(int(counts[key]) / total, 6)}
            for key in ("complete", "legal", "goal", "accurate", "missing", "errors")
        }
        groups[name]["total"] = total
    return dict(ok=matched, groups=groups)


def review():
    from src.replay.reviewlog.__main__ import synthetic

    data = synthetic().report()
    counts = {key: int(data[key]) for key in ("total", "late_count", "missing_codex")}
    rates = {key: [int(data["rates"][key][field]) for field in ("count", "denominator")]
             for key in ("player_changed", "disagree", "fallback", "timeout", "cancelled")}
    ok = counts == dict(total=42, late_count=4, missing_codex=42) and rates == {
        "player_changed": [14, 40], "disagree": [0, 0], "fallback": [2, 42],
        "timeout": [2, 42], "cancelled": [2, 42]}
    return dict(ok=ok, rates=rates, **counts)


def extra(value):
    if not re.fullmatch(r"06[0-3]:test_[a-zA-Z0-9_]+\.py", value):
        raise argparse.ArgumentTypeError("expected 060..063:test_name.py")
    return tuple(value.split(":"))


def suite(number, filename, minimum):
    directory = ROOT / "tests" / ("TASK-" + number)
    path = directory / filename
    if not path.is_file() or path.resolve() != path:
        return dict(ok=False, status="missing_or_link")
    # Capture diagnostics locally. Never include arbitrary unittest messages in JSON.
    try:
        run = subprocess.run(
            [sys.executable, "-B", "-m", "unittest", str(path.relative_to(ROOT))],
            cwd=ROOT, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
            stderr=subprocess.PIPE, timeout=180, check=False)
    except subprocess.TimeoutExpired:
        return dict(ok=False, status="timeout")
    match = re.search(rb"^Ran (\d+) tests? in .*?\r?\n", run.stderr, re.M)
    ran = int(match[1]) if match else 0
    ok = run.returncode == 0 and ran >= minimum and run.stderr.rstrip().endswith(b"\nOK")
    return dict(ok=ok, ran=ran)


def checked(fn, *args):
    try:
        with redirect_stdout(None), redirect_stderr(None):
            return fn(*args)
    except Exception:
        return dict(ok=False, status="error")


def main(argv=None):
    parser = argparse.ArgumentParser(allow_abbrev=False)
    parser.add_argument("--include", action="append", type=extra, default=[],
                        help="one reviewed mock-only file, e.g. 060:test_example.py")
    args = parser.parse_args(argv)
    report = dict(scope="synthetic_mock_only", quality=checked(quality), review=checked(review))
    suites = {n: checked(suite, n, f"test_{name}.py", size)
              for n, (name, size) in BASE.items()}
    for index, (number, filename) in enumerate(sorted(set(args.include)), 1):
        suites[f"{number}.{index}"] = checked(suite, number, filename, 1)
    ok = report["quality"]["ok"] and report["review"]["ok"] and all(
        entry["ok"] for entry in suites.values())
    print(json.dumps(dict(report, suites=suites, ok=ok), sort_keys=True, indent=2))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
