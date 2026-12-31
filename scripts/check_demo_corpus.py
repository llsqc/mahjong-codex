"""Cross-check the complete offline corpus against the pinned C# replay engine."""
from collections import Counter
from pathlib import Path
import json
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(ROOT)] + [str(ROOT / "tests" / f"TASK-{n}") for n in (115, 119, 121)]
import schema
import record_io
from gate import body_key
from bridge import replay, PIN


def main():
    records = []
    seen = set()
    for task in (117, 122, 123, 124, 125):
        library = ROOT / f"tests/TASK-{task}/matches"
        prefix, count = ("demo", 20) if task == 117 else (f"complex-{task}", 4)
        ids = [f"{prefix}-{i:02}" for i in range(1, count + 1)]
        if sorted(p.stem for p in library.glob("*.json")) != ids:
            raise ValueError(f"TASK-{task} inventory")
        batch = []
        for mid in ids:
            record = record_io.import_record(library, mid)
            schema.validate(record)
            key = body_key(record["events"])
            if key in seen or record_io.loads(record_io.dumps(record)) != record:
                raise ValueError(mid)
            seen.add(key)
            batch.append(record)
        if Counter(r["format"] for r in batch) != dict(east_only=count//2, hanchan=count//2):
            raise ValueError(f"TASK-{task} format")
        records.extend(batch)

    rows = []
    for r, out in zip(records, replay(records), strict=True):
        events = r["events"]
        if "error" in out or out["count"] != len(events):
            raise ValueError(r["match_id"])
        windows = set(out["decisions"])
        hands = 0
        for seq, e in enumerate(events, 1):
            if e["type"] == "start_kyoku":
                first = seq
                hands += 1
            elif e["type"] == "end_kyoku" and not any(first < w < seq for w in windows):
                raise ValueError((r["match_id"], seq))
        rows.append(dict(match_id=r["match_id"], format=r["format"], hands=hands,
                         snapshots=out["count"], decisions=len(windows)))
    print(json.dumps(dict(pin=PIN, unique=len(seen), matches=rows), indent=2))


if __name__ == "__main__":
    main()
