"""TASK-705 synthetic inspector lines. No client or source log access."""
import argparse
import json
from hashlib import sha256
from pathlib import Path

FORMATS = ("east_only", "hanchan")
SCORES = [25000] * 4
CASES = ("complete", "fast", "direct_end", "dropped", "seat_change",
         "score_change", "duplicate", "truncated", "open_turn")


def deal(fmt, number):
    """Return four private opening hands, 70 live draws and 14 dead tiles (indicator first)."""
    wall = [f"{n}{s}" for s in "mps" for n in range(1, 10) for _ in range(4)]
    for suit in "mps":
        wall[wall.index("5" + suit)] += "r"
    wall.extend(list("ESWNPFC") * 4)
    # Distinct hands with four isolated honours, no pairs and at least nine simples.
    hands = [s.split() for s in (
        "2m 4m 8m 3p 6p 8p 2s 4s 7s E N P C",
        "3m 6m 8m 2p 4p 7p 3s 6s 8s S W P F",
        "2m 6m 7m 3p 4p 8p 2s 6s 7s E S W C",
        "3m 4m 7m 2p 6p 7p 3s 4s 8s N P F C")]
    if number == 2:
        hands = hands[1:] + hands[:1]
    for hand in hands:
        for tile in hand:
            wall.remove(tile)
    key = lambda pair: sha256(f"{fmt}:{number}:{pair[0]}".encode()).digest()
    wall = [t for _, t in sorted(enumerate(wall), key=key)]
    # Keep the new trigger distinct from the tile suggested for hand discard.
    if number == 2 and wall[3] == hands[0][0]:
        j = next(i for i in range(4, 70) if wall[i] != hands[0][0])
        wall[3], wall[j] = wall[j], wall[3]
    return hands, wall[:70], wall[70:]


def build(fmt, case):
    rows = []
    marks = {}
    now = 1000

    def emit(event, step=60, label=None):
        nonlocal now
        now += step
        rows.append(dict(kind="mjai_event", ts_ms=now, event=event))
        if label:
            marks[label] = len(rows)

    def suggest(draw, cut, drawn, label):
        nonlocal now
        now += 10
        rows.append(dict(kind="bot_reaction", ts_ms=now, actor_id=0,
                         trigger=dict(type="tsumo", actor=0, pai=draw),
                         action=dict(type="dahai", actor=0, pai=cut, tsumogiri=drawn)))
        marks[label] = len(rows)

    emit(dict(type="start_game", id=0))
    for number in (1, 2):
        hands, draws, dead = deal(fmt, number)
        dealer = number - 1
        if number == 2:
            emit(dict(type="start_game", id=int(case == "seat_change")), label="resume")
            if case == "direct_end":
                break
            if case == "duplicate":
                emit(dict(type="start_game", id=0), label="duplicate")
            suggest(draws[3], hands[0][0], False, "early_reply")
        scores = [24000, 26000, 25000, 25000] if number == 2 and case == "score_change" else SCORES
        emit(dict(type="start_kyoku", bakaze="E", kyoku=number, oya=dealer, honba=dealer,
                  kyotaku=0, scores=scores, dora_marker=dead[0],
                  tehais=[hands[0]] + [["?"] * 13 for _ in range(3)]),
             1 if case == "fast" else 5, "opening_" + str(number))
        for i, tile in enumerate(draws):
            actor = (dealer + i) % 4
            fast = number == 2 and i <= 3
            label = "early_trigger" if fast and not actor else None
            emit(dict(type="tsumo", actor=actor, pai="?" if actor else tile),
                 1 if fast else 60, label)
            if number == 1 and i == 0:
                suggest(tile, tile, True, "ordinary_reply")
            if label and case == "open_turn":
                return rows, marks
            emit(dict(type="dahai", actor=actor, pai=tile, tsumogiri=True),
                 1 if fast and actor else 60, "auto_cut" if label else None)
            if label and case == "truncated":
                return rows, marks
        if number == 1 and case == "dropped":
            marks["missing_draw"] = len(rows)-1
            rows.pop(-2)
        emit(dict(type="ryukyoku", reason="exhaustive", deltas=[0]*4, scores=SCORES),
             label="result_" + str(number))
        emit(dict(type="end_kyoku"), label="end_" + str(number))
    emit(dict(type="end_game", scores=SCORES), label="terminal")
    return rows, marks


def encode(obj):
    return (json.dumps(obj, sort_keys=True, separators=(",", ":")) + "\n").encode()


def expected(rows, marks, case):
    bad = dict(dropped="missing_draw", seat_change="resume", score_change="opening_2",
               duplicate="duplicate").get(case)
    status = "reject" if bad else "unfinished" if case in ("truncated", "open_turn") else "complete"
    result = dict(status=status, formal_saves=int(status == "complete"),
                  failure_line=marks.get(bad), lines=marks)
    if not bad:
        direct = case == "direct_end"
        result.update(between_hands_resume_line=None if direct else marks["opening_2"],
                      recoveries=None if direct else 1, early_matches=0 if direct else 1,
                      self_discards=sum(r.get("event", {}).get("type") == "dahai" and
                                        r["event"]["actor"] == 0 for r in rows),
                      completed_hands=sum(r.get("event", {}).get("type") == "end_kyoku" for r in rows))
        if not direct:
            result["suggested"] = rows[marks["early_reply"]-1]["action"]
            result["played"] = rows[marks["auto_cut"]-1]["event"] if "auto_cut" in marks else None
            result["open_turn"] = case == "open_turn"
    if "early_reply" in marks:
        def stamp(label):
            return rows[marks[label]-1]["ts_ms"]
        result.update(lead_to_open_ms=stamp("opening_2")-stamp("early_reply"),
                      lead_to_draw_ms=stamp("early_trigger")-stamp("early_reply"))
        if "auto_cut" in marks:
            result["auto_ms"] = stamp("auto_cut")-stamp("early_trigger")
    return result


def inventory(path, names):
    entries = list(path.iterdir())
    if {p.name for p in entries} != set(names) or any(
            p.is_symlink() or p.is_junction() for p in entries):
        raise ValueError("invalid inventory")


def read(path, expected):
    if not path.is_file() or path.stat().st_nlink != 1 or path.stat().st_size != len(expected):
        raise ValueError("invalid file")
    data = path.read_bytes()
    if data != expected:
        raise ValueError("unexpected content")
    return data


def run(root, generate):
    from verify import verify, negatives

    scratch = Path.cwd() / "scratch"
    if (not root.drive or root.drive.startswith(chr(92)) or root == scratch or
            not root.is_relative_to(scratch) or ".." in root.parts or
            any(p.is_symlink() or p.is_junction() for p in (root, *root.parents))):
        raise ValueError("use a local directory under scratch")
    if generate:
        root.mkdir(parents=True, exist_ok=False)
    else:
        inventory(root, (*FORMATS, "manifest.json"))
    cases = []
    rejected = 0
    for fmt in FORMATS:
        folder = root / fmt
        if generate:
            folder.mkdir()
        else:
            inventory(folder, [case + ".jsonl" for case in CASES])
        deals = [deal(fmt, n) for n in (1, 2)]
        for case in CASES:
            rows, marks = build(fmt, case)
            data = b"".join(map(encode, rows))
            file = folder / (case + ".jsonl")
            if generate:
                file.write_bytes(data)
            rows = [json.loads(line) for line in read(file, data).splitlines()]
            verify(rows, case, marks, deals)
            if case == "complete":
                full = data
                rejected += negatives(rows, marks, deals)
            if case in ("open_turn", "truncated") and not (len(data) < len(full) and full.startswith(data)):
                raise ValueError("not resumable")
            cases.append(dict(format=fmt, case=case, file=file.relative_to(root).as_posix(),
                              lines=len(rows), sha256=sha256(data).hexdigest(),
                              expected=expected(rows, marks, case)))
    data = encode(dict(schema=1, synthetic=True, cases=cases))
    file = root / "manifest.json"
    if generate:
        file.write_bytes(data)
    read(file, data)
    print("PASS formats=2 cases=%d lines=%d rejected=%d manifest=%s" % (
        len(cases), sum(c["lines"] for c in cases), rejected, sha256(data).hexdigest()))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=["generate", "check"])
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    try:
        run(args.directory.absolute(), args.command == "generate")
    except (ValueError, KeyError, IndexError, TypeError, OSError) as exc:
        parser.exit(1, f"FAIL invalid fixture or path ({type(exc).__name__})\n")
