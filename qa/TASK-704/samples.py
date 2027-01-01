"""Generate synthetic inspector lines from two pinned demo-v1 games. No application imports."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
from verify import inspect, mutations

GAMES = {"east_only": "demo-01", "hanchan": "demo-06"}
CASES = ("clean", "reconnect", "truncated", "divergent", "seat_change", "mid_replay")


def encode(value):
    return (json.dumps(value, separators=(",", ":"), sort_keys=True) + "\n").encode()


def local(path):
    if not path.drive or path.drive.startswith("\\") or ".." in path.parts or any(
            p.is_symlink() or p.is_junction() for p in (path, *path.parents)):
        raise ValueError("isolated local path required")


def read(path, limit):
    local(path)
    if not path.is_file() or path.stat().st_nlink != 1 or not 0 < path.stat().st_size <= limit:
        raise ValueError("unexpected file")
    return path.read_bytes()


def frozen(fmt):
    name = GAMES[fmt] + ".json"
    pins = json.loads(read(Path.cwd() / "reports/TASK-121/demo-v1-hashes.json", 8192))
    raw = read(Path.cwd().parent.parent / "scratch/demo-v1" / name, 100000)
    if sha256(raw).hexdigest() != pins[name]:
        raise ValueError("frozen sample changed")
    record = json.loads(raw)
    if record["synthetic"] is not True or record["format"] != fmt or record["match_id"] != GAMES[fmt]:
        raise ValueError("not a synthetic game")
    return record["events"], pins[name]


def build(events, case):
    starts = [i for i, e in enumerate(events) if e["type"] == "start_kyoku"]
    points = {}
    for hand, draw in [(1, 4), (len(starts)//2, 4), (len(starts)-1, 4), (len(starts)-1, 8)]:
        start = starts[hand]
        end = starts[hand+1] if hand+1 < len(starts) else len(events)
        own = [i for i in range(start, end) if events[i]["type"] == "tsumo" and events[i]["actor"] == 0]
        points[own[draw-1]] = start

    rows = []

    def emit(event):
        rows.append(dict(kind="mjai_event", ts_ms=100*(len(rows)+1), event=event))

    def reply(trigger):
        # Synthetic advice always suggests discarding the current draw, never a future action.
        rows.append(dict(kind="bot_reaction", ts_ms=100*(len(rows)+1), actor_id=0,
                         trigger=trigger, action=dict(type="dahai", actor=0,
                                                    pai=trigger["pai"], tsumogiri=True)))

    def append(event):
        emit(event)
        if event["type"] == "tsumo" and event["actor"] == 0:
            reply(event)

    count = 0
    for i, event in enumerate(events):
        if case != "clean" and i in points:
            count += 1
            if count == 3 and case == "seat_change":
                emit(dict(type="start_game", id=1))
                return rows
            emit(events[0])
            last = None
            for j in range(points[i], i):
                old = events[j]
                if count == 3 and case == "divergent" and j == i-1:
                    emit(dict(old, tsumogiri=not old["tsumogiri"]))
                    return rows
                append(old)
                if old["type"] == "tsumo" and old["actor"] == 0:
                    last = old
                if case == "mid_replay" and count == 4 and j == i-5:
                    return rows
            # A second historical reply after catch-up, before a new decision opens.
            reply(last)
        append(event)
        if case == "truncated" and i == max(points)+1:
            return rows
    return rows


def inventory(folder, expected):
    entries = list(folder.iterdir())
    if {p.name for p in entries} != set(expected):
        raise ValueError("unexpected output inventory")
    for p in entries:
        local(p)


def run(root, generate):
    local(root)
    if not root.is_relative_to(Path.cwd() / "scratch") or root == Path.cwd() / "scratch":
        raise ValueError("select a new subdirectory of scratch")
    if generate:
        root.mkdir(parents=True, exist_ok=False)
    else:
        inventory(root, [*GAMES, "manifest.json"])
    manifest = dict(schema=1, synthetic=True, cases=[])
    rejected = 0
    for fmt, match in GAMES.items():
        source, pin = frozen(fmt)
        folder = root / fmt
        if generate:
            folder.mkdir()
        else:
            inventory(folder, [c+".jsonl" for c in CASES])
        full = None
        for case in CASES:
            expected = b"".join(map(encode, build(source, case)))
            path = folder / (case+".jsonl")
            if generate:
                path.write_bytes(expected)
            raw = read(path, 2 << 20)
            rows = [json.loads(line) for line in raw.splitlines()]
            result = inspect(rows, source, case)
            if raw != expected:
                raise ValueError("non-canonical stream")
            manifest["cases"].append(dict(case=case, format=fmt, match_id=match, source_sha256=pin,
                file=path.relative_to(root).as_posix(), sha256=sha256(raw).hexdigest(), lines=len(rows),
                expected=result))
            if case == "reconnect":
                full = raw
                rejected += mutations(rows, source, result)
            elif case in ("truncated", "mid_replay"):
                if not full.startswith(raw) or len(raw) == len(full):
                    raise ValueError("cannot continue checkpoint from reconnect suffix")
    data = encode(manifest)
    target = root / "manifest.json"
    if generate:
        target.write_bytes(data)
    if read(target, 1 << 20) != data:
        raise ValueError("manifest mismatch")
    print("PASS formats=2 cases=%d lines=%d rejected=%d manifest=%s" % (
        len(manifest["cases"]), sum(x["lines"] for x in manifest["cases"]), rejected, sha256(data).hexdigest()))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=["generate", "check"])
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    try:
        run(args.directory.absolute(), args.command == "generate")
    except (OSError, ValueError, KeyError, TypeError, IndexError, AttributeError) as error:
        parser.exit(1, f"FAIL invalid fixture or path ({type(error).__name__})\n")
