import argparse
import json
from pathlib import Path

from . import run

parser = argparse.ArgumentParser(description="Offline endurance: warm up, then alternate east and hanchan")
parser.add_argument("journal", type=Path, help="new JSONL file (never overwritten)")
parser.add_argument("--seconds", type=int, default=0, help="0: one pair, 1800: half hour, max 7200")
args = parser.parse_args()
try:
    summary = run(args.journal, args.seconds)
except (ValueError, OSError) as exc:
    parser.error(str(exc))
print(json.dumps(summary))
raise SystemExit(int(not summary["passed"]))
