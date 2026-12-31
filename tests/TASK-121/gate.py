"""Offline TASK-121 gate. Run from a trusted integration checkout."""
import argparse
import copy
import importlib.util
import json
from pathlib import Path
import re
import sys

sys.dont_write_bytecode = True
from bridge import replay, PIN
from checks import compare, FORMATS, inspect, layout, notes, read, require


def load(folder, name):
    spec = importlib.util.spec_from_file_location("demo121_" + name, folder / (name + ".py"))
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    sys.path.insert(0, str(folder))
    try:
        spec.loader.exec_module(module)
    finally:
        sys.path.pop(0)
    return module


def fragments(folder):
    counts = dict.fromkeys(FORMATS, 0)
    seen = set()

    def visit(obj):
        if isinstance(obj, list):
            for item in obj:
                visit(item)
        elif isinstance(obj, dict):
            if (obj.get("partial") is True or obj.get("kind") == "partial") and obj.get("format") in counts:
                events = obj.get("events")
                # TASK-118 prefixes a clip with the seat and round context.
                if (isinstance(events, list) and events
                        and (events[0].get("type") != "start_game" or (
                            events[0] == {"type": "start_game", "id": 0}
                            and len(events) > 2 and events[1].get("type") == "start_kyoku"))
                        and not any(e.get("type") in ("end_game", "end_kyoku") for e in events)
                        and not any(e.get("type") == "start_game" for e in events[1:])):
                    key = (obj["format"], json.dumps(events, sort_keys=True))
                    if key not in seen:
                        counts[obj["format"]] += 1
                        seen.add(key)
            else:
                for item in obj.values():
                    visit(item)

    for file in folder.rglob("*.json"):
        visit(read(file))
    return counts


def failure(exc):
    if type(exc) is ValueError and re.fullmatch("[a-z_]+", str(exc)):
        return str(exc)
    return type(exc).__name__


def body_key(events):
    # Scores and the order of tiles in a starting hand do not distinguish games.
    body = []
    for event in events:
        row = {k: v for k, v in event.items() if k not in ("scores", "deltas")}
        if "tehais" in row:
            row["tehais"] = [sorted(hand) for hand in row["tehais"]]
        if "consumed" in row:
            row["consumed"] = sorted(row["consumed"])
        body.append(row)
    return json.dumps(body, sort_keys=True)


def gate(root):
    errors, matches, modules = [], {}, {}
    report = dict(pin=PIN, errors=errors, matches=matches, full=0, replayed=0, partial={}, random=[])
    folders = {i: root / "tests" / f"TASK-{i}" for i in range(115, 121)}
    for i, folder in folders.items():
        card = root / "tasks" / f"TASK-{i}.md"
        if not card.is_file() or not re.search(r"^状态 DONE\s*$", card.read_text(encoding="utf8"), re.M):
            errors.append(f"{i}:pending")
        if not (root / "reports" / folder.name / "README.md").is_file():
            errors.append(f"{i}:report")
    for i, name in [(115, "schema"), (116, "generate"), (119, "record_io"), (120, "notes")]:
        try:
            modules[i] = load(folders[i], name)
        except Exception as exc:
            errors.append(f"{i}:" + failure(exc))
    try:
        report["partial"] = fragments(folders[118])
        require(min(report["partial"].values()) >= 8, "partial_count")
    except Exception as exc:
        errors.append("118:" + failure(exc))
    if 116 in modules:
        for fmt in FORMATS:
            try:
                generate = modules[116].generate
                sample = generate(121, fmt)
                require(sample == generate(121, fmt) and sample["theme"] == "random" and
                        sample["format"] == fmt, "random")
                require(modules[115].validate(sample) is None, "schema")
                inspect(sample)
                report["random"].append(fmt)
            except Exception as exc:
                errors.append("116:" + fmt + ":" + failure(exc))

    library = folders[117] / "matches"
    ids = [f"demo-{i:02}" for i in range(1, 21)]
    if {f.name for f in library.glob("*.json")} != {mid+".json" for mid in ids}:
        errors.append("117:inventory")
    batch, windows, fingerprints, bodies = [], {}, {}, {}
    for i, mid in enumerate(ids, 1):
        problems = []
        matches[mid] = summary = dict(errors=problems)
        try:
            r = read(library / (mid + ".json"))
            require(r["match_id"] == mid and (r["format"], r["theme"]) == layout(i), "layout")
            summary.update(format=r["format"], theme=r["theme"], events=len(r["events"]))
            windows[mid] = inspect(r)
            batch.append(r)
            summary["hands"] = len(windows[mid])
        except Exception as exc:
            problems.append("117:" + failure(exc))
            continue
        try:
            require(modules[115].validate(copy.deepcopy(r)) is None, "schema")
        except Exception as exc:
            problems.append("115:" + failure(exc))
        try:
            fp = modules[119].fingerprint(copy.deepcopy(r))
            require(bool(fp), "fingerprint")
            body = body_key(r["events"])
            for index, key in ((fingerprints, fp), (bodies, body)):
                if key in index:
                    for duplicate in (mid, index[key]):
                        if "duplicate" not in matches[duplicate]["errors"]:
                            matches[duplicate]["errors"].append("duplicate")
                else:
                    index[key] = mid
        except Exception as exc:
            problems.append("119:" + failure(exc))
        try:
            generated = modules[120].annotate(copy.deepcopy(r))
            notes(r, generated)
            annotated = dict(r, annotations=generated)
            modules[115].validate(annotated)
            summary["notes"] = len(generated)
        except Exception as exc:
            problems.append("120:" + failure(exc))
        else:
            try:
                transport = modules[119]
                require(transport.loads(transport.dumps(copy.deepcopy(annotated))) == annotated,
                        "annotated_roundtrip")
                summary["annotated_roundtrip"] = True
            except Exception as exc:
                problems.append("119:" + failure(exc))

    if batch:
        try:
            source = batch[0]
            swapped, broken = copy.deepcopy(source), copy.deepcopy(source)
            stream = swapped["events"]
            stream[1], stream[2] = stream[2], stream[1]
            del broken["events"][1]["tehais"]
            outputs = replay(batch + [swapped, broken])
            report["negative"] = [x.get("error") for x in outputs[-2:]]
            if any(x.get("error") != "ContractException" or x.get("count") != 1
                   for x in outputs[-2:]):
                errors.append("090:negative")
            for r, result in zip(batch, outputs[:-2], strict=True):
                mid = r["match_id"]
                summary = matches[mid]
                summary["snapshots"] = result["count"]
                if "error" in result:
                    summary["failed_seq"] = result["count"] + 1
                summary["decisions"] = len(result.get("decisions", []))
                try:
                    compare(windows[mid], r["events"], result)
                    report["replayed"] += 1
                    if not summary["errors"]:
                        report["full"] += 1
                except Exception as exc:
                    summary["errors"].append("090:" + failure(exc))
        except Exception as exc:
            errors.append("090:" + failure(exc))
    report["passed"] = not errors and report["full"] == 20
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", required=True, type=Path)
    report = gate(parser.parse_args().root.resolve())
    print(json.dumps(report, indent=2))
    sys.exit(0 if report["passed"] else 1)
