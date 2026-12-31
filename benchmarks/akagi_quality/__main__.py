"""Explicit local one-shot worker only. No Codex calls."""
import argparse
import json
import time
from collections import Counter
from functools import partial
from math import ceil
from pathlib import Path

from src import akagi
from src.domain import Reference
from .cases import FORMATS, enumerate_sample, label, missing, samples


def measure(sample, decide, clock):
    p = sample.prefix
    row = dict(source=sample.source, format=p.opening.match_format, id=p.decision_id,
               preferred=sample.preferred)
    legal = enumerate_sample(sample)
    if not legal.complete:
        return dict(row, status="incomplete", reasons=legal.reasons)
    actions = {a.id: a for a in legal.require_complete()}
    if not set(sample.preferred) <= {label(a) for a in actions.values()}:
        raise ValueError("illegal benchmark label")
    start = clock()
    try:
        ref = decide(p, p.decision_id, legal)
    except akagi.AdapterError as exc:
        row.update(status=exc.code)
    else:
        row.update(status="invalid")
        if (isinstance(ref, Reference) and ref.decision_id == p.decision_id
                and set(ref.ranked) <= actions.keys() and ref.action_id in actions):
            action = actions[ref.action_id]
            row.update(status="mapped", choice=label(action), action_id=action.id)
            if sample.preferred:
                row.update(hit=row["choice"] in sample.preferred)
    row.update(ms=round((clock() - start) * 1000, 3))
    return row


def summary(rows):
    counts = Counter(r["status"] for r in rows)
    times = sorted(r["ms"] for r in rows if "ms" in r)
    labeled = [r for r in rows if r.get("preferred") and "ms" in r]
    return dict(total=len(rows), missing=counts["missing_prefix"], unmatched=counts["unmatched"],
                incomplete=counts["incomplete"], evaluated=len(times), mapped=counts["mapped"],
                unsupported=counts["unsupported"], timeout=counts["timeout"], statuses=dict(counts),
                labeled=len(labeled), labeled_mapped=sum("hit" in r for r in labeled),
                hits=sum(r.get("hit", False) for r in labeled),
                cold_ms={f"p{q}": times[ceil(q * len(times) / 100) - 1] for q in (50, 95, 100)}
                if times else None)


def run(decide, clock=time.perf_counter):
    rows = list(missing())
    ids = {r["id"] for r in rows}
    for sample in samples():
        key = sample.prefix.decision_id
        if key in ids:
            raise ValueError("duplicate decision")
        ids.add(key)
        rows.append(measure(sample, decide, clock))
    return dict(overall=summary(rows),
                formats={fmt: summary([r for r in rows if r["format"] == fmt]) for fmt in FORMATS},
                sources={src: summary([r for r in rows if r["source"] == src])
                         for src in ("053", "044", "063", "065")}, rows=rows)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--worker", required=True, type=Path)
    args = parser.parse_args()
    if args.worker.name.lower() != "akagi-worker.exe" or not args.worker.is_file():
        parser.error("provide trusted local TASK-021 worker")
    report = run(partial(akagi.decide, worker=args.worker.resolve(), timeout_ms=5000))
    print(json.dumps(dict(mode="021-cpu", timeout_ms=5000, **report), indent=2))
    return int(not report["overall"]["mapped"])


if __name__ == "__main__":
    raise SystemExit(main())
