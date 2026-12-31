"""Strict JSON and field projection for the two inspector record types."""
import json
import math
import re


def _require(condition):
    if not condition:
        raise ValueError("invalid")


def _unique(pairs):
    result = {}
    for key, value in pairs:
        _require(key not in result)
        result[key] = value
    return result


def _finite(text):
    value = float(text)
    _require(math.isfinite(value))
    return value


def _int(value, low=0, high=2**63 - 1):
    _require(type(value) is int and low <= value <= high)
    return value


def _seat(value):
    return _int(value, 0, 3)


def _tile(value):
    _require(isinstance(value, str) and re.fullmatch(r"[1-9][mps]|5[mps]r|[ESWNPFC]", value))
    return value


def _tiles(values, count):
    _require(isinstance(values, list) and len(values) == count)
    return [_tile(value) for value in values]


def _scores(values):
    _require(isinstance(values, list) and len(values) == 4)
    return [_int(value, -2**31, 2**31 - 1) for value in values]


_MELDS = {"chi": 2, "pon": 2, "daiminkan": 3, "kakan": 3, "ankan": 4}
_ACTIONS = {"none", "dahai", "reach", "hora", "ryukyoku", *_MELDS}


def _mjai(obj, seat):
    _require(isinstance(obj, dict))
    kind = obj["type"]
    out = {"type": kind}
    if kind == "start_game":
        if "names" in obj:
            _require(isinstance(obj["names"], list) and len(obj["names"]) == 4)
        out["id"] = _seat(obj["id"])
    elif kind == "start_kyoku":
        _require(obj["bakaze"] in ("E", "S", "W", "N"))
        hands = obj["tehais"]
        _require(isinstance(hands, list) and len(hands) == 4)
        out.update(bakaze=obj["bakaze"], kyoku=_int(obj["kyoku"], 1, 4),
                   oya=_seat(obj["oya"]), honba=_int(obj["honba"]),
                   kyotaku=_int(obj["kyotaku"]), scores=_scores(obj["scores"]),
                   dora_marker=_tile(obj["dora_marker"]),
                   tehais=[_tiles(hand, 13) if i == seat else ["?"] * 13
                           for i, hand in enumerate(hands)])
    elif kind == "dora":
        out["dora_marker"] = _tile(obj["dora_marker"])
    elif kind in ("tsumo", "dahai", "reach", "reach_accepted", "hora", *_MELDS):
        actor = out["actor"] = _seat(obj["actor"])
        if kind == "tsumo":
            out["pai"] = _tile(obj["pai"]) if actor == seat else "?"
        if kind == "dahai":
            _require(type(obj["tsumogiri"]) is bool)
            out.update(pai=_tile(obj["pai"]), tsumogiri=obj["tsumogiri"])
        if kind in _MELDS:
            out["consumed"] = _tiles(obj["consumed"], _MELDS[kind])
            if kind != "ankan":
                out["pai"] = _tile(obj["pai"])
        if kind in ("chi", "pon", "daiminkan", "hora"):
            out["target"] = _seat(obj["target"])
    else:
        _require(kind in ("end_kyoku", "end_game", "none", "ryukyoku"))
    if kind in ("hora", "ryukyoku", "reach_accepted", "end_game"):
        for key in ("scores", "deltas"):
            if key in obj and obj[key] is not None:
                out[key] = _scores(obj[key])
    return out


def project(line, seat):
    obj = json.loads(line.decode("utf-8"), object_pairs_hook=_unique,
                     parse_constant=_finite, parse_float=_finite)
    _require(isinstance(obj, dict) and isinstance(obj["kind"], str))
    kind = obj["kind"]
    if kind not in ("mjai_event", "bot_reaction"):
        return None, seat
    data = dict(kind=kind, ts_ms=_int(obj["ts_ms"]))
    if kind == "mjai_event":
        event = data["event"] = _mjai(obj["event"], seat)
        if event["type"] == "start_game":
            seat = event["id"]
        elif event["type"] == "end_game":
            seat = None
    else:
        actor = _seat(obj["actor_id"])
        action = _mjai(obj["action"], seat)
        _require(action["type"] in _ACTIONS)
        # A proposed discard or call can reveal tiles that were never played.
        if seat != actor or action.get("actor", actor) != actor:
            return None, seat
        data.update(actor_id=actor, trigger=_mjai(obj["trigger"], seat), action=action)
        if "reaction_ms" in obj and obj["reaction_ms"] is not None:
            duration = obj["reaction_ms"]
            _require(type(duration) in (int, float) and 0 <= duration <= 2**63 - 1)
            data["reaction_ms"] = duration
    return data, seat
