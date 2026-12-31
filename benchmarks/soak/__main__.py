import argparse
import json

from . import run

parser = argparse.ArgumentParser(description="Offline controller soak, one pair = east + hanchan")
parser.add_argument("--warmup", type=int, default=1)
parser.add_argument("--steady", type=int, default=5)
args = parser.parse_args()
report = run(args.warmup, args.steady)
print(json.dumps(report, indent=2))
raise SystemExit(int(not report["passed"]))
