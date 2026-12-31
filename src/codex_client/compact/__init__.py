"""Opt-in offline codec for TASK-022 input text. No transport or session state."""
import json

from src.domain import Request
from src.domain.core import array, check, fields, invalid_number, unique
from ..client import _params

_ACTION = ("id", "kind", "tile", "tsumogiri", "target", "consumed")
_FACT = ("text", "precision", "actor", "action_id")


def _dump(data):
    return json.dumps(data, ensure_ascii=False, allow_nan=False, separators=(",", ":"))


def serialize(request: Request, legal_actions, *, compact=False) -> str:
    """Supply independently enumerated actions and trusted visible facts only."""
    check(type(request) is Request, "request")
    request.validate_complete(legal_actions)
    original = _params(request, "offline")["input"][0]["text"]
    if not compact:
        return original

    data = json.loads(original)
    actions = data["actions"]
    columns = list(dict.fromkeys(k for a in actions for k in a))
    # Preserve even the original JSON member order. Mixed layouts can use v1.
    if any(list(a) != [k for k in columns if k in a] for a in actions):
        return original
    data["actions"] = dict(columns=columns, rows=[[a.get(k) for k in columns] for a in actions])
    # Keep legacy untyped strings distinct from structured rows, including nulls.
    structured = [f for f in data["facts"].values() if isinstance(f, dict)]
    fact_columns = list(structured[0]) if structured else list(_FACT)
    if any(list(f) != fact_columns for f in structured):
        return original
    data["facts"] = dict(columns=fact_columns, rows={
        key: value if isinstance(value, str) else [value[k] for k in fact_columns]
        for key, value in data["facts"].items()
    })
    candidate = _dump({"compact": 1, "request": data})
    return candidate if len(candidate.encode()) < len(original.encode()) else original


def _expand(envelope):
    fields(envelope, "compact request")
    check(type(envelope["compact"]) is int and envelope["compact"] == 1, "compact_version")
    data = envelope["request"]
    check(type(data) is dict and "actions" in data and "facts" in data, "request")
    actions, facts = data["actions"], data["facts"]
    fields(actions, "columns rows")
    fields(facts, "columns rows")
    columns = array(actions["columns"])
    check(all(k in _ACTION for k in columns) and len(set(columns)) == len(columns),
          "action_columns")
    fact_columns = array(facts["columns"], len(_FACT))
    check(all(k in fact_columns for k in _FACT) and type(facts["rows"]) is dict, "fact_columns")
    # No v1 action field admits explicit null. Only actions use null padding.
    data["actions"] = [
        {k: v for k, v in zip(columns, array(row, len(columns))) if v is not None}
        for row in array(actions["rows"])
    ]
    data["facts"] = {
        key: row if isinstance(row, str) else dict(zip(fact_columns, array(row, len(_FACT))))
        for key, row in facts["rows"].items()
    }
    return data


def restore(text: str, legal_actions) -> Request:
    """Decode either form offline. Recheck the full legal set, including unranked IDs."""
    data = json.loads(text, object_pairs_hook=unique, parse_constant=invalid_number)
    check(type(data) is dict, "request")
    if "compact" in data:
        data = _expand(data)
    # TASK-022 always emits a normalized style. Reject changes before v1 defaults it.
    check(data.get("play_style") in ("safe", "balanced", "high_value"), "play_style")
    request = Request(data)
    request.validate_complete(legal_actions)
    return request


def verify(text: str, expected: Request, legal_actions) -> Request:
    """Bind to the source round and compare every v1 value, including numeric types."""
    result = restore(text, legal_actions)
    check(_params(result, "offline") == _params(expected, "offline"), "round_trip_mismatch")
    return result
