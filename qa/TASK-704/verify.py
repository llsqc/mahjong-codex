"""Independent prefix scan. Physical line numbers and frozen event indices are one-based."""
from copy import deepcopy


def need(ok):
    if not ok:
        raise ValueError("invalid replay evidence")


def inspect(rows, source, case):
    need(source[0] == {"type":"start_game", "id":0} and source[-1]["type"] == "end_game")
    hands = sum(e["type"] == "start_kyoku" for e in source)
    plan = [(2, 4), (hands//2+1, 4), (hands, 4), (hands, 8)]
    expected_status, expected_count = {
        "clean": ("complete", 0), "reconnect": ("complete", 4),
        "truncated": ("unfinished", 4), "mid_replay": ("muted", 3),
        "divergent": ("prefix_mismatch", 2), "seat_change": ("seat_mismatch", 2)
    }[case]
    unique = hand = opening = draws = fresh = plays = recovered = 0
    segments = []
    status = "unfinished"
    replay = pending = tail = None
    for n, row in enumerate(rows, 1):
        need(status in ("unfinished", "muted"))
        need(type(row["ts_ms"]) == int and row["ts_ms"] == n*100)
        if pending is not None or tail is not None:
            seq = pending if pending is not None else tail
            trigger = source[seq-1]
            need(row == dict(kind="bot_reaction", ts_ms=n*100, actor_id=0, trigger=trigger,
                             action={"type":"dahai", "pai":trigger["pai"], "actor":0, "tsumogiri":True}))
            if replay is not None or tail is not None:
                segment["ignore_lines"].append(n)
                if tail is not None:
                    segment["late_line"] = n
                    tail = None
                    status = "unfinished"
            else:
                fresh += 1
                if segments and segment.get("fresh_trigger_line") == n-1:
                    segment["fresh_reply_line"] = n
            pending = None
            continue

        need(set(row) == {"ts_ms","event","kind"} and row["kind"] == "mjai_event")
        e = row["event"]
        kind = e["type"]
        if unique and kind == "start_game":
            need(replay is None and recovered < 4 and (hand, draws+1) == plan[recovered])
            need(source[unique-1]["type"] == "dahai" and source[unique-1]["actor"] == 3)
            segment = dict(hand=hand, start_line=n, source_first=opening, source_last=unique,
                           ignore_lines=[], outcome="incomplete")
            segments.append(segment)
            if e != source[0]:
                need(e == {"type":"start_game","id":1})
                status = segment["outcome"] = "seat_mismatch"
                segment["error_line"] = n
                continue
            replay = opening
            last_draw = None
            status = "muted"
            continue

        if replay is not None:
            original = source[replay-1]
            if e != original:
                need(replay == unique and e == dict(original, tsumogiri=not original["tsumogiri"]))
                status = segment["outcome"] = "prefix_mismatch"
                segment["error_line"] = n
                continue
            if kind == "tsumo" and e["actor"] == 0:
                pending = last_draw = replay
            segment["through_line"] = n
            segment["through_seq"] = replay
            if replay == unique:
                need(last_draw is not None and len(segment["ignore_lines"]) == draws)
                recovered += 1
                segment["outcome"] = "recovered"
                replay, tail = None, last_draw
            else:
                replay += 1
            continue

        need(unique < len(source) and source[unique] == e)
        unique += 1
        if segments and n == segment.get("late_line", -2)+1:
            need(kind == "tsumo" and e["actor"] == 0)
            segment.update(fresh_trigger_line=n, fresh_trigger_seq=unique)
        if kind == "start_kyoku":
            hand += 1
            opening, draws = unique, 0
            need(e["tehais"][1:] == [["?"]*13]*3)
        if kind == "tsumo":
            if e["actor"] == 0:
                draws += 1
                pending = unique
            else:
                need(e["pai"] == "?")
        if kind == "dahai" and e["actor"] == 0:
            plays += 1
        if kind == "end_game":
            status = "complete"
    need(pending is None and tail is None and (status, recovered) == (expected_status, expected_count))
    need(all("fresh_reply_line" in item for item in segments if item["outcome"] == "recovered"))
    if status == "complete":
        need(unique == len(source) and hand == hands)
    elif status == "unfinished":
        need(unique == segment["fresh_trigger_seq"]+1 and source[unique-1]["type"] == "dahai")
    elif status == "muted":
        need(len(segments) == 4 and segment["through_seq"] == unique-4)
    else:
        need(segment["error_line"] == len(rows) and len(segments) == 3)
    ignored = sum(len(s["ignore_lines"]) for s in segments)
    need(len(rows) == unique + fresh + sum(
        s.get("error_line", s.get("late_line", s.get("through_line")))-s["start_line"]+1 for s in segments))
    return dict(status=status, recoveries=recovered, hands=hand, source_events=unique,
                self_discards=plays, fresh_reactions=fresh, historical_reactions=ignored,
                formal_saves=int(status == "complete"), failure_line=len(rows) if status.endswith("mismatch") else None,
                segments=segments)


def mutations(rows, source, result):
    seg = result["segments"][1]
    start = seg["start_line"]-1
    history = seg["ignore_lines"][0]-1
    late = seg["late_line"]-1
    fresh = seg["fresh_reply_line"]-1
    tests = [
        lambda a: a[0]["event"].update(id=1),
        lambda a: a[start]["event"].update(id=1),
        lambda a: a[start+1]["event"].update(honba=77),
        lambda a: a[start+2].update(event=source[0]),
        lambda a: a[start+3]["event"].update(pai="C" if a[start+3]["event"].get("pai") != "C" else "P"),
        lambda a: a[history].update(actor_id=2),
        lambda a: a[history].update(trigger=source[0]),
        lambda a: a[late].update(action={"type":"none"}),
        lambda a: a[fresh].update(trigger=source[0]),
        lambda a: a[fresh].update(ts_ms=0),
        lambda a: a.pop(late),
        lambda a: a.pop(history),
        lambda a: a.pop(start+1),
        lambda a: a.pop(-1),
        lambda a: a.append(deepcopy(a[-1]))
    ]
    for change in tests:
        bad = deepcopy(rows)
        change(bad)
        # Keep time valid when removing or adding a line, to test content and boundaries.
        if len(bad) != len(rows):
            for n, row in enumerate(bad, 1):
                row["ts_ms"] = 100*n
        try:
            inspect(bad, source, "reconnect")
        except ValueError:
            continue
        raise ValueError("mutation not rejected")
    return len(tests)
