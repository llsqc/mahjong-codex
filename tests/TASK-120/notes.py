"""Offline v1 sidecar. One tracker and at most one pending review per call."""
import re

from src.mahjong.shanten import calculate
from src.web.state import Tracker


def _tile(code):
    n, suit = code
    if suit == "z":
        return "东南西北白发中"[int(n) - 1]
    rank = "赤五" if n == "0" else "〇一二三四五六七八九"[int(n)]
    return rank + {"m": "万", "p": "筒", "s": "索"}[suit]


def _discard(tile, drawn):
    return ("摸切" if drawn else "手切") + _tile(tile)


def _unknown(seq):
    return dict(seq=seq, kind="decision", akagi=None, codex=None, actual=None,
                text="模拟复盘 · unknown，缺少完整合法动作证据")


def _decision(seq, turn):
    note = _unknown(seq)
    legal = turn["legal"]
    if not legal or not legal.complete:
        return note
    state = turn["snapshot"].state
    choices = {}
    for action in legal.actions:
        if action.kind != "discard":
            continue
        hand = list(state.hand)
        hand.remove(action.tile)
        distance = calculate(hand, state.melds[0]).minimum
        label = _discard(action.tile, action.tsumogiri)
        choices[label] = (distance, action.tile)
    if not choices:
        return note

    # Independent, deterministic display policies. Neither sees a replay suffix.
    reference = next((name for name in choices if name.startswith("摸切")), min(choices))
    ranked = sorted(choices, key=lambda name: (
        choices[name][0], choices[name][1].startswith("0"),
        not choices[name][1].endswith("z"), choices[name][1], name))
    best = ranked[0]
    reason = "一致" if best == reference else "分歧"
    alternative = ranked[1] if len(ranked) > 1 else "无其他舍牌"
    policy = "优先摸切" if state.draw else "按动作名称排序"
    note.update(akagi=reference, codex=best, text=(
        f"模拟{reason} · Akagi {policy}（舍后{choices[reference][0]}向听），"
        f"Codex 优先低向听（舍后{choices[best][0]}向听），同值先留赤再打字牌，"
        f"其余按牌码和动作排序。备选{alternative}"))
    return note


def _played(move):
    p = move.payload
    if move.kind in ("discard", "riichi"):
        return ("立直" if move.kind == "riichi" else "") + _discard(p["tile"], p["tsumogiri"])
    if move.kind == "tsumo":
        return "自摸和了"
    if move.kind == "ankan":
        return "暗杠" + "、".join(map(_tile, p["consumed"]))
    if move.kind == "kakan":
        return "加杠" + _tile(p["tile"])
    return None


def annotate(record):
    """Return fresh annotations for a synthetic v1 record or its visible prefix."""
    if (not isinstance(record, dict) or not isinstance(record.get("match_id"), str)
            or type(record.get("schema_version")) is not int or record["schema_version"] != 1
            or record.get("synthetic") is not True
            or not re.fullmatch("[a-z0-9-]{1,64}", record.get("match_id", ""))
            or record.get("format") not in ("east_only", "hanchan")):
        raise ValueError("synthetic_v1_required")
    events = record.get("events")
    if (not isinstance(events, list) or not events or events[0] != {"type": "start_game", "id": 0}
            or type(events[0]["id"]) is not int):
        raise ValueError("seat_zero_required")

    tracker = Tracker(record["match_id"], record["format"])
    notes = []
    pending = None
    for seq, event in enumerate(events, 1):
        if not isinstance(event, dict):
            raise ValueError("event_required")
        kind = event.get("type")
        own = type(event.get("actor")) is int and event["actor"] == 0
        trigger = own and kind in ("tsumo", "chi", "pon")
        # Internal Replay numbers from zero unless given explicit source positions.
        row = dict(kind="mjai_event", epoch=1, seq=seq, live=True,
                   data=dict(kind="mjai_event", event=dict(event, seq=seq)))
        try:
            turn = tracker.feed(row)
        except ValueError:
            # Never resynchronize by searching ahead for a matching tile.
            if trigger:
                notes.append(_unknown(seq))
            else:
                notes.append(dict(seq=seq, kind="fault", text="模拟复盘 · 事件失步，停止关联"))
            break

        if kind == "start_kyoku":
            opening = turn["prefix"].opening
            wind = {"E": "东", "S": "南", "W": "西", "N": "北"}[opening.round_wind]
            notes.append(dict(seq=seq, kind="highlight", text=(
                f"模拟复盘 · {wind}{opening.round_number}局{opening.honba}本场，"
                f"本人开局{opening.scores[0]:,}点")))
        if pending is not None and kind not in ("reach", "dora"):
            if own and kind in ("dahai", "ankan", "kakan", "hora"):
                pending["actual"] = _played(turn["prefix"].events[-1])
            pending = None
        if trigger:
            pending = _decision(seq, turn)
            notes.append(pending)
    # TASK-117 exercises loss of the final winning draw on a disposable copy.
    # Add the replay-only marker after the complete stream, never to a prefix.
    if (record.get("theme") == "special" and len(events) >= 4
            and [e.get("type") for e in events[-4:]] ==
                ["tsumo", "hora", "end_kyoku", "end_game"]
            and events[-4].get("actor") == events[-3].get("actor") == events[-3].get("target") == 0
            and notes and notes[-1].get("actual") == "自摸和了"
            and notes[-1]["seq"] == len(events) - 3):
        notes.append(dict(seq=notes[-1]["seq"], kind="fault",
                          text="模拟恢复演练 · 副本缺失本次摸牌时停止回放，从完整牌谱重新载入"))
    return notes
