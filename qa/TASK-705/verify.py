"""Independent physical-line checks for the fixed, all-tsumogiri two-hand profile."""
from collections import Counter
from copy import deepcopy


def need(ok):
    if not ok:
        raise ValueError("fixture invariant")


def wall(hands, live, dead):
    need(len(hands) == 4 and len(live) == 70 and len(dead) == 14)
    inventory = Counter(sum(hands, []) + live + dead)
    need(Counter(t[:2] for t in inventory.elements()) == Counter({
        **{f"{n}{s}": 4 for s in "mps" for n in range(1, 10)},
        **{t: 4 for t in "ESWNPFC"}}))
    for suit in "mps":
        need(inventory["5"+suit+"r"] == 1 and inventory["5"+suit] == 3)
    for hand in hands:
        # Every discard is a draw discard. Four distinct isolated honours cannot
        # become sets/a pair with one draw; thirteen distinct tiles exclude pairs,
        # and nine simples exclude thirteen orphans and first-turn nine terminals.
        need(len(hand) == len(set(hand)) == 13)
        need(sum(t in set("ESWNPFC") for t in hand) == 4)
        need(sum(t[0] in "2345678" for t in hand) == 9)


def verify(rows, case, marks, deals):
    points = [25000]*4
    start = dict(type="start_game", id=0)
    end = dict(type="end_game", scores=points)
    failures = {"dropped": 142, "seat_change": 146, "score_change": 148, "duplicate": 147}
    rejected = failures.get(case)
    expected = {"complete": 291, "fast": 291, "direct_end": 147, "truncated": 156,
                "open_turn": 155, "duplicate": 292, "dropped": 290}
    need(len(rows) == expected.get(case, 291))
    prev = -1
    for r in rows:
        need(type(r["ts_ms"]) is int and r["ts_ms"] > prev)
        prev = r["ts_ms"]
        need(r["kind"] in ("mjai_event", "bot_reaction"))
        keys = {"event"} if r["kind"] == "mjai_event" else {"actor_id", "trigger", "action"}
        need(set(r) == keys | {"kind", "ts_ms"})

    # Fault cases differ from the nominal flow at exactly one known boundary.
    # Normalize only that fault, then check all the remaining actions.
    fixed = [None] + deepcopy(rows)
    if case == "dropped":
        need(fixed[142]["event"]["type"] == "dahai")
        fixed.insert(142, dict(event=dict(type="tsumo", actor=1, pai="?")))
    if case == "seat_change":
        need(fixed[146]["event"] == dict(type="start_game", id=1))
        fixed[146]["event"] = start
    if case == "score_change":
        need(fixed[148]["event"]["scores"] == [24000, 26000, 25000, 25000])
        fixed[148]["event"]["scores"] = points
    if case == "duplicate":
        need(fixed.pop(147)["event"] == start)

    def event(n, e):
        need(fixed[n].get("event") == e)

    def advice(n, trigger, tile, drawn):
        reply = fixed[n]
        need(reply["actor_id"] == 0 and reply["trigger"] == trigger)
        need(reply["action"] == dict(type="dahai", actor=0, pai=tile, tsumogiri=drawn))

    event(1, start)
    event(146, start)
    n = 2
    for dealer, (hands, live, dead) in enumerate(deals):
        wall(hands, live, dead)
        if dealer == 1:
            if case == "direct_end":
                event(147, end)
                break
            n = 148
            lead = fixed[n]["ts_ms"] - fixed[147]["ts_ms"]
            delay = fixed[155]["ts_ms"] - fixed[147]["ts_ms"]
            need((lead, delay) == ((1, 8) if case == "fast" else (5, 12)))
        event(n, dict(type="start_kyoku", bakaze="E", kyoku=dealer+1, oya=dealer,
                      honba=dealer, kyotaku=0, scores=points, dora_marker=dead[0],
                      tehais=[hands[0]] + [["?"]*13]*3))
        n += 1
        for i, t in enumerate(live):
            a = (dealer+i) % 4
            trigger = dict(type="tsumo", actor=a, pai="?" if a else t)
            event(n, trigger)
            n += 1
            if (dealer, i) == (0, 0):
                advice(n, trigger, t, True)
                n += 1
            if (dealer, i) == (1, 3):
                need(n == 156 and hands[0][0] != t)
                advice(147, trigger, hands[0][0], False)
                if case == "open_turn":
                    break
                need(0 < fixed[n]["ts_ms"] - fixed[n-1]["ts_ms"] <= 100)
            event(n, dict(type="dahai", actor=a, pai=t, tsumogiri=True))
            n += 1
            if case == "truncated" and dealer == 1 and i == 3:
                break
        else:
            event(n, dict(type="ryukyoku", reason="exhaustive", scores=points, deltas=[0]*4))
            event(n+1, dict(type="end_kyoku"))
            if dealer == 1:
                event(n+2, end)

    # Cross-check the manifest's one-based coordinates on the unmodified file.
    targets = {"opening_1": 2, "ordinary_reply": 4, "result_1": 144, "end_1": 145, "resume": 146}
    if case == "direct_end":
        targets["terminal"] = 147
    else:
        targets.update(early_reply=147, opening_2=148, early_trigger=155)
        if case != "open_turn":
            targets["auto_cut"] = 156
        if case not in ("open_turn", "truncated"):
            targets.update(result_2=289, end_2=290, terminal=291)
    if case == "dropped":
        targets = {k:v-int(v>=142) for k,v in targets.items()}
        targets["missing_draw"] = rejected
    if case == "duplicate":
        targets = {k:v+int(v>=147) for k,v in targets.items()}
        targets["duplicate"] = rejected
    need(marks == targets)


def negatives(rows, marks, deals):
    changes = [
        (3, "event", "actor", 3), (4, "action", "tsumogiri", False),
        (6, "event", "pai", "E"), (142, "event", "actor", 2),
        (144, "event", "deltas", [1000,-1000,0,0]), (146, "event", "id", 1),
        (147, "trigger", "actor", 1), (147, "action", "pai", "N"),
        (148, "event", "scores", [24900,25100,25000,25000]),
        (148, "event", "honba", 0), (148, "event", "kyotaku", 1),
        (148, "event", "oya", 2), (148, "event", "kyoku", 3),
        (155, "event", "pai", "?"), (156, "event", "tsumogiri", False),
        (291, "event", "scores", [0]*4)]
    for n, part, field, value in changes:
        bad = deepcopy(rows)
        bad[n-1][part][field] = value
        try:
            verify(bad, "complete", marks, deals)
        except ValueError:
            continue
        raise ValueError("missed negative")
    return len(changes)
