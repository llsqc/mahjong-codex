"""Recompute the successful-run evidence from per-pair checkpoints."""
import argparse
import json
from collections import Counter
from pathlib import Path


def require(condition, field):
    if not condition:
        raise ValueError("invalid or incomplete journal: " + field)


def audit(path: Path, minimum=1800):
    with path.open(encoding="utf8") as stream:
        rows = [json.loads(line) for line in stream]
    require(len(rows) >= 4, "length")
    header, warm, *pairs, final = rows
    require(header["event"] == "start" and header["clock"] == "monotonic_ns", "start")
    require(final["event"] == "end" and final["passed"], "end")
    target = header["target_s"]
    require(0 <= minimum <= target <= 7200, "duration")
    require(final["pairs"] == len(pairs) <= header["cap"], "pairs")
    hands = {"east_only": 5, "hanchan": 9}
    totals = {fmt: Counter() for fmt in hands}
    start = pairs[0]["begin_ns"]
    previous = warm["begin_ns"]
    gaps = []
    samples = []
    for index, row in enumerate([warm, *pairs]):
        label = f"pair {index}"
        require(row["event"] == ("pair" if index else "warmup") and row["index"] == index, label)
        begin, end = row["begin_ns"], row["end_ns"]
        require(previous <= begin < end, label + " ordering")
        gaps.append(begin - previous)
        previous = end
        elapsed = end - start if index else 0
        require(row["elapsed_ns"] == elapsed, label + " clock")
        require(not row["errors"] and row["extra_threads"] == 0, label + " errors")
        require(row["bytes"] > 0 and row["formats"].keys() == hands.keys(), label)
        if index:
            samples.append(row["bytes"])
        for fmt, n in hands.items():
            c = row["formats"][fmt]
            expected = dict(matches=1, closed=1, planned=3*n, records=3*n, normal=n,
                            cancel=n, switch=n-1, close=1, late_replies=2*n,
                            metric_success=n, metric_cancelled=2*n, cache_hits=1,
                            failed=0, remaining_threads=0, retained_entries=0,
                            retained_jobs=0, expired_display=0, stale_outputs=0)
            require(all(c.get(k) == v for k, v in expected.items()), label + " " + fmt)
            require(c["populated_entries"] > 0, label + " cache")
            if index:
                total = totals[fmt]
                peak = max(total["threads_peak_sample"], c["threads_peak_sample"])
                total.update(c)
                total["threads_peak_sample"] = peak
    require(elapsed == final["elapsed_ns"] and elapsed >= target * 10**9, "elapsed")
    require(final["reached"] and final["long_passed"] == (target >= 1800), "threshold")
    require(final["formats"] == totals and not final["errors"], "totals")
    require(final["trend_bytes"] == dict(first=samples[0], last=samples[-1],
            low=min(samples), high=max(samples), delta=samples[-1]-samples[0]), "memory")
    return dict(pairs=len(pairs), seconds=elapsed/1e9, max_gap_ms=max(gaps)/1e6,
                warmup_s=(warm["end_ns"]-warm["begin_ns"])/1e9, warmup_bytes=warm["bytes"],
                trend_bytes=final["trend_bytes"], formats=totals)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("journal", type=Path)
    parser.add_argument("--minimum", type=int, default=1800)
    args = parser.parse_args()
    print(json.dumps(audit(args.journal, args.minimum), indent=2))
