"""Explicit, bounded practice-table observation. Never discover sessions."""
import argparse
from getpass import getpass
import json
from pathlib import Path
from time import monotonic, sleep

from . import assemble


def summary(flow, tail, client, shown):
    counts = tail.counts.copy()
    samples = counts["samples"]
    total = counts.pop("sum_ms", 0)
    turns = [turn for review in flow.reviews for turn in review.report()["turns"]]
    played = [t for t in turns if t["player"] and t["akagi"]]
    return dict(counts, mean_ms=round(total / samples, 1) if samples else None,
                windows=len(turns), matched=sum(t["akagi"] is not None for t in turns),
                cancelled=sum(bool(t["cancelled"]) for t in turns),
                compared=len(played), agreed=sum(t["player"] == t["akagi"] for t in played),
                mock_requests=len(client.requests), mock_shown=shown)


def observe(path, fmt, seconds):
    if not path.is_absolute():
        raise ValueError("absolute")
    flow, tail, client = assemble(path, fmt)
    shown = 0
    try:
        end = monotonic() + seconds
        while monotonic() < end:
            shown += len(flow.poll())
            if tail.counts["reset"]:
                break
            sleep(.05)
    except KeyboardInterrupt:
        pass
    finally:
        flow.close()
    return summary(flow, tail, client, shown)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--practice-ready", action="store_true", required=True)
    parser.add_argument("--format", required=True, choices=("east_only", "hanchan"))
    parser.add_argument("--seconds", type=int, default=120)
    args = parser.parse_args()
    if not 1 <= args.seconds <= 1800:
        parser.error("duration must be 1..1800 seconds")
    try:
        path = Path(getpass("Selected practice inspector.jsonl (absolute path): "))
        result = observe(path, args.format, args.seconds)
    except (OSError, EOFError, ValueError):
        parser.exit(2, "Input unavailable or invalid.\n")
    print(json.dumps(result, sort_keys=True))
    return int(bool(result.get("reset")))


if __name__ == "__main__":
    raise SystemExit(main())
