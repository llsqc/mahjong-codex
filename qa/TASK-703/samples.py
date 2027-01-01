"""TASK-703 deterministic, synthetic inspector rows. Never reads a source log."""
from pathlib import Path
import argparse
import hashlib
import json
from verify import verify, negative_tests

FORMATS = ("east_only", "hanchan")
CASES = ("chi", "pon", "daiminkan", "ankan", "kakan", "reach", "pass", "ron",
         "tsumo", "nine", "unknown", "four_winds", "rob_added", "rob_closed", "furiten")
START = "1m 2m 3m 4p 5p 6p 2s 3s P P P E E"
FILL = "1m 2m 4m 8m 3p 6p 2s 6s 8s W E"


def move(kind, actor=0, **fields):
    return dict(type=kind, actor=actor, **fields)


def build(fmt, case, stamp):
    rows, checks = [], []

    def add(row):
        rows.append(dict(ts_ms=stamp + 100 * len(rows), **row))
        return len(rows)

    def emit(event):
        return add(dict(kind="mjai_event", event=event))

    def draw(a, tile="?"):
        emit(move("tsumo", a, pai=tile))

    def cut(a, tile, drawn=True):
        emit(move("dahai", a, pai=tile, tsumogiri=drawn))

    def other(a, tile):
        draw(a)
        cut(a, tile)

    def focus(op, action, *, suggestion=None, evidence="observed", **extra):
        trigger = len(rows)
        suggested = action if suggestion is None else suggestion
        reaction = None
        if suggested is not None:
            reaction = add(dict(kind="bot_reaction", actor_id=0, trigger=rows[-1]["event"],
                                action=suggested))
        actual = emit(action) if action is not None else None
        checks.append(dict(operation=op, trigger=trigger, reaction=reaction, actual=actual,
                           suggested=suggested, played=action, evidence=evidence, **extra))

    def discard(tile, drawn=True, **kw):
        focus("discard", move("dahai", pai=tile, tsumogiri=drawn), **kw)

    def supplement():
        emit(dict(type="dora", dora_marker="8p"))
        draw(0, "9m")
        discard("9m")

    def wait_hand():
        other(1, "C")
        other(2, "F")
        other(3, "S")

    dealer = {"ankan": 0, "reach": 0, "nine": 0, "unknown": 0, "four_winds": 0,
              "rob_added": 1, "furiten": 1}.get(case, 3)
    hand = {
        "chi": "2m 3m 5mr 6m 8m 3p 6p 2s 6s 8s W E P",
        "pon": FILL + " 5pr 5p",
        "pass": FILL + " 5pr 5p",
        "kakan": FILL + " 5p 5p",
        "daiminkan": FILL.replace(" E", "") + " 5pr 5p 5p",
        "ankan": "5m 5m 5m 1m 2m 8m 3p 6p 2s 6s 8s W E",
        "reach": "1m 2m 3m 4p 5p 6p 2s 3s 7p 7p 7p E E",
        "nine": "1m 9m 1p 9p 1s 9s E S 2m 3m 4p 6s 7s",
        "unknown": "1m 9m 1p 9p 1s 9s E S 2m 3m 4p 6s 7s",
        "four_winds": "1m 2m 4m 8m 3p 6p 2s 6s 8s P P E E",
        "rob_added": START[:-1] + "W",
        "rob_closed": "9m 1p 9p 1s 9s E S W N P F C E",
    }.get(case, START).split()
    emit(dict(type="start_game", id=0))
    emit(dict(type="start_kyoku", bakaze="E" if fmt == "east_only" else "S",
              kyoku=dealer+1, oya=dealer, honba=0, kyotaku=0, scores=[25000]*4,
              dora_marker="9p", tehais=[hand] + [["?"]*13 for _ in range(3)]))
    if case == "chi":
        other(3, "4m")
        focus("chi", move("chi", target=3, pai="4m", consumed=["3m", "5mr"]),
              chi_options=[["2m", "3m"], ["3m", "5mr"], ["5mr", "6m"]])
        discard("W", False)
    elif case in ("pon", "kakan", "daiminkan", "pass"):
        other(3, "5p")
        pon = move("pon", target=3, pai="5p", consumed=["5pr", "5p"])
        if case == "pass":
            focus("pass", None, suggestion=dict(type="none"), evidence="unknown",
                  available="pon")
            draw(0, "9m")
            discard("9m")
        elif case == "daiminkan":
            focus(case, move(case, target=3, pai="5p", consumed=["5pr", "5p", "5p"]))
            supplement()
        else:
            if case == "kakan":
                pon["consumed"] = ["5p", "5p"]
            focus("pon", pon, suggestion=dict(type="none") if case == "pon" else pon)
            discard("W", False)
            if case == "kakan":
                wait_hand()
                draw(0, "5pr")
                focus(case, move(case, pai="5pr", consumed=["5p"]*3))
                supplement()
    elif case == "ankan":
        draw(0, "5mr")
        focus(case, move(case, consumed=["5m"]*3 + ["5mr"]))
        supplement()
    elif case == "reach":
        draw(0, "N")
        focus("reach", move("reach"), waits=["1s", "4s"], declaration_discard=len(rows)+3)
        cut(0, "N")
        emit(move("reach_accepted"))
        wait_hand()
        draw(0, "9m")
        discard("9m", forced=True)
    elif case == "ron":
        other(3, "4s")
        focus("ron", move("hora", target=3, pai="4s"))
    elif case == "tsumo":
        other(3, "9s")
        draw(0, "9m")
        discard("9m")
        wait_hand()
        draw(0, "4s")
        focus("tsumo", move("hora", target=0, pai="4s"))
    elif case in ("nine", "unknown"):
        draw(0, "N")
        result = dict(type="ryukyoku")
        if case == "nine":
            result["reason"] = "kyushukyuhai"
        focus("nine_candidate", None, suggestion=dict(type="ryukyoku"), evidence="diagnostic",
              terminal_reason=result.get("reason"), distinct=9)
        emit(result)
    elif case == "four_winds":
        draw(0, "W")
        discard("W")
        for seat in (1, 2, 3):
            other(seat, "W")
        emit(dict(type="ryukyoku", reason="sufonrenta"))
    elif case == "rob_added":
        other(1, "4s")
        emit(move("pon", 2, target=1, pai="4s", consumed=["4s"]*2))
        cut(2, "C", False)
        other(3, "N")
        draw(0, "E")
        discard("W", False)
        other(1, "F")
        draw(2)
        emit(move("kakan", 2, pai="4s", consumed=["4s"]*3))
        focus("ron", move("hora", target=2, pai="4s"), rob="kakan")
    elif case == "rob_closed":
        draw(3)
        emit(move("ankan", 3, consumed=["1m"]*4))
        focus("ron", move("hora", target=3, pai="1m"), rob="ankan", shape="kokushi")
    elif case == "furiten":
        other(1, "4s")
        focus("pass", None, suggestion=dict(type="none"), evidence="unknown", available="ron")
        other(2, "1s")
        focus("temporary_furiten", None, evidence="diagnostic", forbidden="ron")
        other(3, "9m")
        draw(0, "9s")
        discard("9s")
        other(1, "4s")
        focus("ron", move("hora", target=1, pai="4s"))
    if rows[-1]["event"]["type"] == "dahai":
        # Opponent's concealed tiles and result value stay unknown.
        draw(1)
        emit(move("hora", 1, target=1))
    terminal = rows[-1]["event"]
    emit(dict(type="end_kyoku"))
    emit(dict(type="end_game"))
    return rows, dict(case=case, format=fmt, file=f"{fmt}/{case}.jsonl", checks=checks,
                      terminal=terminal, lines=len(rows))


def encode(obj):
    return (json.dumps(obj, ensure_ascii=False, separators=(",", ":")) + "\n").encode()


def corpus():
    for i, fmt in enumerate(FORMATS):
        for j, case in enumerate(CASES):
            rows, spec = build(fmt, case, 100000 * (i * len(CASES) + j + 1))
            data = b"".join(map(encode, rows))
            spec["sha256"] = hashlib.sha256(data).hexdigest()
            yield rows, spec, data


def generate(root):
    root.mkdir(parents=True, exist_ok=False)
    cases = []
    for rows, spec, data in corpus():
        verify(rows, spec)
        file = root / spec["file"]
        file.parent.mkdir(exist_ok=True)
        file.write_bytes(data)
        cases.append(spec)
    (root / "manifest.json").write_bytes(encode(dict(schema=1, synthetic=True, cases=cases)))


def check(root):
    expected = list(corpus())
    def inventory(folder, names):
        files = list(folder.iterdir())
        if {p.name for p in files} != names or any(p.is_symlink() or p.is_junction() for p in files):
            raise ValueError("unexpected sample inventory")
    inventory(root, {"manifest.json", *FORMATS})
    for fmt in FORMATS:
        inventory(root / fmt, {name + ".jsonl" for name in CASES})
    manifest = dict(schema=1, synthetic=True, cases=[spec for _, spec, _ in expected])
    if (root / "manifest.json").read_bytes() != encode(manifest):
        raise ValueError("manifest mismatch")
    totals = [0, 0, 0]
    for _, spec, data in expected:
        raw = (root / spec["file"]).read_bytes()
        rows = [json.loads(line) for line in raw.splitlines()]
        verify(rows, spec)
        if raw != data:
            raise ValueError("fixture mismatch " + spec["file"])
        totals[0] += len(rows)
        totals[1] += sum(r["kind"] == "bot_reaction" for r in rows)
        totals[2] += len(spec["checks"])
    failures = sum(negative_tests({s["case"]: (r, s) for r, s, _ in expected if s["format"] == fmt})
                   for fmt in FORMATS)
    print(f"PASS formats=2 cases={len(expected)} rows={totals[0]} reactions={totals[1]} "
          f"checks={totals[2]} rejected={failures}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=["generate", "check"])
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    path = args.directory.absolute()
    if not path.is_relative_to(Path.cwd() / "scratch") or ".." in path.parts or any(
            p.is_symlink() or p.is_junction() for p in (path, *path.parents)):
        parser.error("use an isolated local directory under scratch")
    if args.command == "generate":
        generate(args.directory)
    check(args.directory)
