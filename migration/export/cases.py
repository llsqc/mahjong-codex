"""TASK-080. Synthetic inputs only, no clock, client, or file-backed event source."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FORMATS = ("east_only", "hanchan")
RULES = dict(profile="web", kuikae="strict", riichi_kan="waits",
             riichi_min_remaining=4, riichi_min_score=1000)

SCORES = [28000, 23000, 27000, 22000]


def board(hand, fmt="east_only", **changes):
    return dict(dict(match_format=fmt, round_wind="E", round_number=1, honba=0,
                     sticks=0, self=0, dealer=0, scores=SCORES, hand=hand.split(),
                     draw=None, discards=[[], [], [], []], melds=[[], [], [], []],
                     dora_indicators=["2p"], remaining=69, rule_profile="web",
                     riichi=[False]*4, history_complete=True), **changes)


def local(state, phase, buttons="", passed="clear", **fields):
    return dict(state=state, rules=RULES, passed=passed,
                window=dict(phase=phase, buttons=buttons.split(), **fields))


def core_cases():
    fixture = json.loads((ROOT / "contracts/example.json").read_text(encoding="utf8"))
    yield "domain", "legacy", fixture
    for name, changes in [("unknown", {"state": dict(fixture["state"], match_format="unknown")}),
                          ("bad_id", {"decision_id": "bad"})]:
        yield "domain", name, dict(fixture, **changes)
    room = dict(target=30000, extra_rounds=4, bust="negative", repeat_win=True,
                repeat_draw="tenpai", repeat_abort=True, win_stop=True, draw_stop=False,
                sudden_death=True, hard_cap=True, final_pot="leader", tie_order=[2, 3, 0, 1])
    for fmt in (*FORMATS, "unknown"):
        table = dict(fixture["state"], match_format=fmt, scores=[30000, 25000, 25000, 20000])
        yield "rules", "east_four_"+fmt, dict(state=table, rules=room, outcome=dict(kind="win", winner=0))
    for name, hand in [
        ("regular_red", "1m 2m 3m 4m 5m 6m 3p 4p 0p 6s 7s 5z 5z"),
        ("pairs", "1m 1m 0m 5m 2p 2p 9p 9p 4s 4s 8s 8s 7z 7z"),
        ("orphans", "1m 9m 1p 9p 1s 9s 1z 2z 3z 4z 5z 6z 7z"),
        ("fifth_copy", "0m 5m 5m 5m 5m 1p 2p 3p 4p 5p 6p 7p 8p"),
    ]:
        yield "shanten", name, dict(hand=hand.split())
    wait = "1m 2m 3m 4m 5m 6m 3p 4p 5p 6s 7s 5z 5z"
    yield "ukeire", "red_quota", dict(state=board(wait, discards=[["0m"], [], [], []]),
                                       reds=[1, 1, 1])
    pon = dict(kind="pon", target=1, tile="1m", consumed=["1m"]*2)
    opened = board("4m 5m 6m 3p 4p 5p 6s 7s 5z 5z", melds=[[pon], [], [], []],
                   discards=[[], [dict(tile="1m", tsumogiri=True, called_by=0)], ["1m"], []])
    yield "ukeire", "called_once", dict(state=opened, reds=[1, 1, 1])
    calls = board("3m 4m 5m 0m 5m 6m 7m 1s 1s 2s 2s 4z 5z", discards=[[], [], [], ["5m"]])
    for name, buttons in [("calls_red", "chi pon daiminkan pass"), ("missing_buttons", "pon pass")]:
        yield "actions", name, local(calls, "discard", buttons, target=3, tile="5m")
    ready = "1m 2m 3m 1p 2p 3p 1s 2s 3s 7z 7z 4m 5m"
    yield "actions", "win", local(board(ready+" 6m", draw="6m"), "draw", "tsumo riichi")
    for passed in ("clear", "temporary"):
        state = board(ready, discards=[[], ["6m"], [], []])
        yield "actions", passed, local(state, "discard", "ron pass" if passed == "clear" else "",
                                       passed, target=1, tile="6m")
    for fmt in FORMATS:
        for name, win, tsumo in [("ron_red", "1m", False), ("tsumo", "1m", True),
                                 ("no_yaku", "2m", False)]:
            hand = "1m 2m 3m 4m 0m 6m 2p 3p 4p 5p 5p 6s 7s 8s".split()
            if not tsumo:
                hand.remove(win)
            state = board(" ".join(hand), fmt, self=1, draw=win if tsumo else None,
                          honba=2, dora_indicators=["4m"])
            action = dict(id="w", kind="tsumo" if tsumo else "ron", target=1 if tsumo else 3, tile=win)
            yield "score", name+"_"+fmt, dict(state=state, action=action)
    request = {k: v for k, v in fixture.items() if k != "answer"}
    fact = "舍牌后向听数为0，改善牌中未见8张（含他家暗手等）。"
    request["facts"] = {"ukeire.a": dict(actor=0, action_id="a", precision="exact", text=fact)}
    answer = dict(fixture["answer"], fact_ids=["ukeire.a"], reason=fact)
    for name, change in [("accepted", {}), ("illegal", dict(action_id="x")),
                         ("stale", dict(decision_id="sample/1/7")), ("missing_fact", dict(fact_ids=["x"]))]:
        yield "verify", name, dict(request=request, answer=dict(answer, **change))


DRAW = dict(type="tsumo", actor=0, pai="5pr")
DROP = dict(type="dahai", actor=0, pai="5pr", tsumogiri=True)
REPLY = dict(actor_id=0, trigger=DRAW, action=DROP)


def opening(fmt, seat=0):
    hands = [["?"]*13 for _ in range(4)]
    hands[seat] = "1m 2m 4m 5mr 8m 3p 4p 6p 9p 6s 7s P P".split()
    return [dict(type="start_game", id=seat),
            dict(type="start_kyoku", bakaze="E" if fmt == "east_only" else "S",
                 kyoku=1, honba=0, kyotaku=0, oya=0, scores=SCORES, dora_marker="2p", tehais=hands)]


def stream(fmt, events):
    rows = []
    for seq, event in enumerate(events, 1):
        if "trigger" in event:
            data = dict(kind="bot_reaction", ts_ms=seq*100, **event)
        else:
            data = dict(kind="mjai_event", ts_ms=seq*100, event=event)
        rows.append(dict(kind=data["kind"], epoch=1, seq=seq, live=True, seen=10, data=data))
    return dict(match_id="synthetic", match_format=fmt, rows=rows, now=[10]*len(rows), ttl=5)


def web_cases():
    cycle = [DROP]
    for actor, tile in enumerate(("3s", "4s", "C"), 1):
        cycle.extend([dict(type="tsumo", actor=actor, pai="?"),
                      dict(type="dahai", actor=actor, pai=tile, tsumogiri=True)])
    for fmt in FORMATS:
        start = opening(fmt)
        for fault in ("normal", "missing", "cancel", "timeout", "expired"):
            events = start + [DRAW] + ([] if fault == "missing" else [REPLY])
            yield "decision", fault+"_"+fmt, dict(stream(fmt, events), mock=fault,
                                                  deadline=10 if fault == "expired" else 16)
        yield "state", fmt, stream(fmt, start + [DRAW] + cycle + [DRAW])
        for name, first in [("repeated", [REPLY]), ("unresolved", [])]:
            case = stream(fmt, start + [DRAW] + first + cycle + [DRAW, REPLY, REPLY])
            case["rows"][-2]["data"]["ts_ms"] = 450
            yield "match", name+"_"+fmt, case
        # Independent structured table observation at the first decision after pon.
        events = opening(fmt, 1) + [dict(type="tsumo", actor=0, pai="?"),
                  dict(type="dahai", actor=0, pai="P", tsumogiri=True),
                  dict(type="pon", actor=1, target=0, pai="P", consumed=["P", "P"])]
        meld = dict(kind="pon", target=0, tile="5z", consumed=["5z", "5z"])
        observed = board("1m 2m 4m 0m 8m 3p 4p 6p 9p 6s 7s", fmt, self=1,
                         round_wind="E" if fmt == "east_only" else "S",
                         discards=[[dict(tile="5z", tsumogiri=True, called_by=1)], [], [], []],
                         melds=[[], [meld], [], []])
        yield "sources", "pon_"+fmt, dict(AkagiLog=stream(fmt, events),
                                           SteamVision=local(observed, "after_call"))
    fmt = FORMATS[0]
    start = opening(fmt)
    yield "state", "wrong_actor", stream(fmt, start + [dict(DRAW, actor=2), DRAW])
    yield "match", "early", stream(fmt, start + [REPLY, DRAW, REPLY])
    yield "match", "illegal", stream(fmt, start + [DRAW, dict(REPLY, action=dict(DROP, pai="9s"))])
    for module in ("match", "guard"):
        case = stream(fmt, start + [DRAW, REPLY])
        case["now"][-1] = 15
        yield module, "expired", case
    case = stream(fmt, start + [DRAW, DROP])
    for row in case["rows"][2:]:
        row["seq"] += 1
    yield "guard", "gap", case
    case = stream(fmt, start + [DRAW, DRAW])
    for row in case["rows"][:3]:
        row["live"] = False
    case["rows"][3]["data"]["ts_ms"] = 300
    yield "guard", "history_duplicate", case
    case = stream(fmt, (start + [DRAW])*2)
    case["rows"].insert(3, dict(kind="reset", epoch=2, seq=1, seen=10, live=True,
                                data=dict(reason="rotation")))
    case["now"].append(10)
    for i, row in enumerate(case["rows"][4:], 2):
        row.update(epoch=2, seq=i)
        row["data"]["ts_ms"] = (i-1)*100
    yield "guard", "rotation_replay", case
