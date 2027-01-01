"""Independent checks for the fixed TASK-703 patterns, not a product rules engine."""
from collections import Counter
from copy import deepcopy
from itertools import combinations

HONORS = set("ESWNPFC")
TILES = HONORS | {str(n)+s for s in "mps" for n in range(1, 10)}
YAO = HONORS | {n+s for s in "mps" for n in "19"}
RED = {"5mr", "5pr", "5sr"}


def need(ok, message):
    if not ok:
        raise ValueError(message)


def base(t):
    need(t in TILES or t in RED, "tile")
    return t[:2]


def chi(group):
    tiles = sorted(map(base, group))
    if len(tiles) != 3 or tiles[0] in HONORS:
        return False
    n, suit = tiles[0]
    return tiles == [str(int(n)+i)+suit for i in range(3)]


def sets(tiles):
    if not tiles:
        return True
    t = min(tiles)
    options = [[t]*3]
    if t not in HONORS and int(t[0]) <= 7:
        options.append([str(int(t[0])+i)+t[1] for i in range(3)])
    for group in options:
        rest = list(tiles)
        for v in group:
            if v not in rest:
                break
            rest.remove(v)
        else:
            if sets(rest):
                return True
    return False


def win(hand):
    values = list(map(base, hand))
    if len(values) == 14 and set(values) == YAO:
        return True
    for v, count in Counter(values).items():
        if count >= 2:
            rest = values.copy()
            rest.remove(v)
            rest.remove(v)
            if sets(rest):
                return True
    return False


def verify(rows, spec):
    need(len(rows) == spec["lines"], "line count")
    events = {}
    for n, row in enumerate(rows, 1):
        need(type(row["ts_ms"]) is int and row["ts_ms"] >= 0 and
             (n == 1 or row["ts_ms"] > rows[n-2]["ts_ms"]), "time")
        if row["kind"] == "mjai_event":
            need(set(row) == {"kind", "ts_ms", "event"}, "event fields")
            events[n] = row["event"]
        else:
            need(row["kind"] == "bot_reaction" and row["actor_id"] == 0 and
                 set(row) == {"kind", "ts_ms", "actor_id", "action", "trigger"} and
                 row["trigger"] == events.get(n-1) and row["action"].get("actor", 0) == 0, "reaction")
    need(events[1] == dict(type="start_game", id=0) and
         events[len(rows)-1] == dict(type="end_kyoku") and
         events[len(rows)] == dict(type="end_game") and
         events[len(rows)-2] == spec["terminal"], "boundaries")
    opening = events[2]
    turn = opening["oya"]
    need(opening["type"] == "start_kyoku" and turn in range(4) and opening["kyoku"] == turn+1 and
         opening["bakaze"] == {"east_only": "E", "hanchan": "S"}[spec["format"]] and
         opening["scores"] == [25000]*4 and opening["honba"] == opening["kyotaku"] == 0, "opening")
    hand = opening["tehais"][0].copy()
    need(len(hand) == 13 and opening["tehais"][1:] == [["?"]*13]*3, "concealed")
    physical = [*hand, opening["dora_marker"]]
    phase, drawn = "opening", None
    calls, pons, rivers = [0]*4, {}, []
    reached = locked = passed = False
    checks = {x["trigger"]: x for x in spec["checks"]}
    need(len(checks) == len(spec["checks"]) and checks.keys() <= events.keys(), "check index")
    reactions = set()
    for n, e in list(events.items())[2:-2]:
        a, t, v = e.get("actor"), e["type"], e.get("pai")
        need(not reached or t == "reach_accepted", "missing reach confirmation")
        need(phase != "declared" or t == "dahai", "missing declaration discard")
        need(a in range(4) if t not in ("ryukyoku", "dora") else a is None, "actor")
        if t == "tsumo":
            need((phase == "river" and a == (turn+1) % 4) or
                 (phase in ("opening", "replacement") and a == turn), "turn")
            if a == 0:
                hand.append(v)
                physical.append(v)
                passed = False
            else:
                need(v == "?", "hidden draw")
            phase, turn, drawn = "draw", a, v
        elif t == "reach":
            need(a == turn == 0 and phase == "draw" and not calls[0] and not locked, "reach")
            phase = "declared"
        elif t == "reach_accepted":
            need(a == turn == 0 and phase == "river" and reached, "acceptance")
            locked, reached = True, False
        elif t == "dahai":
            need(a == turn and phase in ("draw", "call", "declared") and
                 type(e["tsumogiri"]) is bool, "discard phase")
            if phase == "call":
                need(not e["tsumogiri"] and base(v) != base(incoming), "kuikae")
            if a == 0:
                if e["tsumogiri"]:
                    need(v == drawn, "drawn discard")
                else:
                    need(not locked and hand.count(v) > int(drawn == v), "hand discard")
                hand.remove(v)
                if phase == "declared":
                    waits = sorted(tile for tile in TILES if win(hand+[tile]))
                    need(waits == reach_waits and waits, "tenpai")
                    reached = True
            else:
                physical.append(v)
            phase, incoming, drawn = "river", v, None
            rivers.append((a, v))
        elif t in ("chi", "pon", "daiminkan", "kakan", "ankan"):
            used = e["consumed"]
            need(len(used) == dict(chi=2, pon=2, daiminkan=3, kakan=3, ankan=4)[t], "meld length")
            group = used + ([] if t == "ankan" else [v])
            need(chi(group) if t == "chi" else len(set(map(base, group))) == 1, "meld shape")
            if t in ("chi", "pon", "daiminkan"):
                need(phase == "river" and e["target"] == turn != a and incoming == v, "call target")
                need(t != "chi" or a == (turn+1) % 4, "chi seat")
                if t == "pon":
                    pons[a, base(v)] = sorted(group)
            else:
                need(phase == "draw" and a == turn, "kan turn")
            if t == "kakan":
                need(pons.pop((a, base(v)), None) == sorted(used), "prior pon")
                used = [v]
            else:
                calls[a] += 1
            if a == 0:
                for tile in used:
                    hand.remove(tile)
            else:
                physical.extend(used)
            phase = "call" if t in ("chi", "pon") else "kan"
            turn, drawn, incoming = a, None, v or used[0]
        elif t == "dora":
            need(phase == "kan", "kan indicator")
            physical.append(e["dora_marker"])
            phase = "replacement"
        elif t == "hora":
            need(e["target"] == turn and n == len(rows)-2, "win target")
            if a == turn:
                need(phase == "draw" and (a != 0 or (v == drawn and win(hand))), "tsumo")
            else:
                need(phase in ("kan", "river") and a == 0 and not passed and
                     v == incoming and win(hand+[v]), "ron")
                if phase == "kan" and previous == "ankan":
                    need(set(map(base, hand+[v])) == YAO, "kokushi")
            if a == 0:
                need(hand.count("P") == 3 or set(map(base, hand+[v])) == YAO, "known yaku")
            phase = "end"
        elif t == "ryukyoku":
            need(n == len(rows)-2, "draw end")
            if e.get("reason") == "sufonrenta":
                need(rivers == [(i, "W") for i in range(4)] and not any(calls), "four winds")
            else:
                need(e.get("reason") in (None, "kyushukyuhai") and phase == "draw" and
                     not rivers and not any(calls) and len(set(map(base, hand)) & YAO) >= 9, "nine")
            phase = "end"
        else:
            raise ValueError("unexpected event")
        previous = t
        if phase != "end":
            need(len(hand) + 3*calls[0] == 13 + int(turn == 0 and phase in ("draw", "declared", "call")),
                 "effective hand")
        if n not in checks:
            continue
        x = checks[n]
        op = x["operation"]
        if x["reaction"] is not None:
            need(x["reaction"] == n+1 and rows[n]["kind"] == "bot_reaction" and
                 rows[n]["action"] == x["suggested"], "suggestion")
            reactions.add(n+1)
        else:
            need(x["suggested"] is None, "absent suggestion")
        if x["evidence"] == "observed":
            actual = n+1+int(x["reaction"] is not None)
            played = events[actual]
            need(x["actual"] == actual and x["played"] == played and played["actor"] == 0, "actual")
            need(played["type"] == {"ron":"hora", "tsumo":"hora", "discard":"dahai"}.get(op, op),
                 "operation")
            need(x["suggested"] == played or (op == "pon" and x["suggested"] == {"type":"none"}),
                 "advice mismatch")
            if op == "chi":
                options = [list(c) for c in combinations(hand, 2) if chi([v, *c])]
                need(options == x["chi_options"] and len(options) == 3, "chi options")
            elif op == "reach":
                need(x["declaration_discard"] == actual+1 and
                     events[actual+1] == dict(type="dahai", actor=0, pai="N", tsumogiri=True),
                     "declaration reference")
                reach_waits = x["waits"]
            elif op == "discard":
                need(x.get("forced", False) == locked, "locked")
            elif op == "ron":
                need(t == x.get("rob", "dahai") and a != 0, "winning trigger")
            elif op == "tsumo":
                need(t == "tsumo" and a == 0, "winning draw")
        else:
            need(x["actual"] is None and x["played"] is None, "invented choice")
            if op == "pass":
                need(x["evidence"] == "unknown" and x["suggested"] == {"type":"none"}
                     and t == "dahai" and a != 0, "pass evidence")
                if x["available"] == "pon":
                    need(sum(base(z) == base(v) for z in hand) >= 2, "pon opportunity")
                else:
                    need(x["available"] == "ron" and win(hand+[v]), "ron opportunity")
                    passed = True
            elif op == "temporary_furiten":
                need(passed and win(hand+[v]) and x["forbidden"] == "ron", "furiten")
            else:
                need(op == "nine_candidate" and x["evidence"] == "diagnostic" and
                     len(set(map(base, hand)) & YAO) == x["distinct"] == 9 and
                     spec["terminal"].get("reason") == x["terminal_reason"], "candidate")
    need(phase == "end" and not reached, "incomplete hand")
    need(reactions == set(range(1, len(rows)+1))-events.keys(), "unreferenced advice")
    need(max(Counter(map(base, physical)).values()) <= 4, "fifth copy")
    for suit in "mps":
        need(physical.count("5"+suit+"r") <= 1 and physical.count("5"+suit) <= 3, "red five")


def negative_tests(cases):
    def event(rows, kind):
        return next(r["event"] for r in rows if r.get("event", {}).get("type") == kind)

    def reaction(rows):
        return next(r for r in rows if r["kind"] == "bot_reaction")

    def edit(kind, **kw):
        return lambda rows, spec: event(rows, kind).update(kw)

    tests = [
        ("chi", edit("chi", target=1)),
        ("chi", lambda r, s: s["checks"][0]["chi_options"].pop()),
        ("reach", lambda r, s: s["checks"][0].update(declaration_discard=4)),
        ("reach", lambda r, s: s["checks"][1].update(forced=False)),
        ("rob_added", lambda r, s: s["checks"][-1].update(rob="ankan")),
        ("tsumo", lambda r, s: event(r, "start_kyoku").update(bakaze="N")),
        ("pon", edit("pon", consumed=["5pr"]*2)),
        ("daiminkan", edit("daiminkan", consumed=["5p"]*2)),
        ("ankan", edit("ankan", consumed=["5m"]*4)),
        ("kakan", edit("kakan", consumed=["5pr", "5p", "5p"])),
        ("reach", edit("reach_accepted", actor=1)),
        ("pass", lambda r, s: s["checks"][0].update(played={"type":"none"})),
        ("ron", edit("hora", target=2)),
        ("tsumo", lambda r, s: event(r, "start_kyoku")["tehais"][0].__setitem__(0, "W")),
        ("nine", lambda r, s: event(r, "start_kyoku")["tehais"][0].__setitem__(0, "2m")),
        ("unknown", lambda r, s: s["checks"][0].update(terminal_reason="kyushukyuhai")),
        ("four_winds", lambda r, s: r[-4]["event"].update(pai="S")),
        ("rob_added", edit("kakan", actor=3)),
        ("rob_closed", edit("ankan", consumed=["1m"]*3 + ["9m"])),
        ("furiten", lambda r, s: s["checks"][1].update(forbidden="pon")),
        ("pon", lambda r, s: reaction(r).update(trigger={"type":"none"})),
        ("chi", lambda r, s: s["checks"][0].update(actual=4)),
        ("pass", lambda r, s: r[2].update(ts_ms=r[1]["ts_ms"])),
        ("daiminkan", edit("start_kyoku", dora_marker="5p")),
        ("pon", edit("start_kyoku", dora_marker="5pr")),
        ("reach", lambda r, s: event(r, "start_kyoku")["tehais"][0].__setitem__(0, "W")),
        ("chi", lambda r, s: event(r, "start_kyoku")["tehais"][1].__setitem__(0, "W")),
    ]
    for case, mutate in tests:
        rows, spec = deepcopy(cases[case])
        mutate(rows, spec)
        try:
            verify(rows, spec)
        except ValueError:
            continue
        raise ValueError("undetected mutation " + case)
    return len(tests)
