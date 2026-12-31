"""Rebuild only the accepted offline demo set. Never overwrite a modified file."""
import hashlib
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(ROOT)] + [str(ROOT / "tests" / f"TASK-{n}") for n in (115, 119, 120)]
import schema
import record_io
import notes


def main():
    source = ROOT / "tests/TASK-117/matches"
    target = ROOT / "scratch/demo-v1"
    expected = json.loads((ROOT / "reports/TASK-121/demo-v1-hashes.json").read_bytes())
    names = {f"demo-{i:02}.json" for i in range(1, 21)}
    if set(expected) != names or {p.name for p in source.glob("*.json")} != names:
        raise ValueError("Unexpected inventory")
    target.mkdir(parents=True, exist_ok=True)
    if any(p.name not in names for p in target.iterdir()):
        raise ValueError("Unexpected output files")
    pending = []
    for name in sorted(names):
        mid = Path(name).stem
        record = record_io.import_record(source, mid)
        schema.validate(record)
        record["annotations"] = notes.annotate(record)
        schema.validate(record)
        data = record_io.dumps(record)
        if hashlib.sha256(data).hexdigest() != expected[name]:
            raise ValueError(f"Baseline mismatch: {name}")
        dest = target / name
        if not dest.exists():
            pending.append(record)
        elif record_io.import_record(target, mid) != record or dest.read_bytes() != data:
            raise ValueError(f"Preserving changed file: {name}")
    for record in pending:
        record_io.export_record(target, record)
    for name in names:
        if hashlib.sha256((target / name).read_bytes()).hexdigest() != expected[name]:
            raise ValueError(name)
    print(f"20 verified, {len(pending)} created: {target}")


if __name__ == "__main__":
    main()
