"""Run both synthetic formats against a user-selected local 021 worker."""
import argparse
import json
from contextlib import nullcontext

from src.mahjong.search import SearchPool
from . import CASES, FORMATS, cpu_reference, run_case


def main(argv=None):
    parser = argparse.ArgumentParser(description="Synthetic CPU Akagi + simulated Codex only")
    parser.add_argument("--akagi-worker", required=True)
    parser.add_argument("--search", action="store_true")
    args = parser.parse_args(argv)
    try:
        reference = cpu_reference(args.akagi_worker)
    except (ValueError, OSError):
        parser.error("expected local akagi-worker executable")
    passed = True
    with SearchPool() if args.search else nullcontext() as pool:
        for i, fmt in enumerate(FORMATS):
            for j, case in enumerate(CASES):
                row = run_case(fmt, case, reference, pool=pool, version=i*len(CASES)+j)
                row["akagi"] = "missing_injected" if case == "missing" else "021_cpu"
                print(json.dumps(row, ensure_ascii=False))
                passed &= row["ok"]
    return 0 if passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
