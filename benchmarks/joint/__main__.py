import argparse
import json

from . import live, offline
from .limit import Failure


def main():
    parser = argparse.ArgumentParser(allow_abbrev=False)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--cpu", action="store_true", help="CPU Akagi, simulated Codex")
    mode.add_argument("--live-task-070", action="store_true", help="one irreversible batch")
    args = parser.parse_args()
    try:
        for row in live() if args.live_task_070 else offline(args.cpu):
            print(json.dumps(row), flush=True)
    except FileExistsError:
        raise SystemExit("ledger_exists") from None
    except (OSError, Failure, ValueError):
        raise SystemExit("environment_or_ledger_failure") from None


if __name__ == "__main__":
    main()
