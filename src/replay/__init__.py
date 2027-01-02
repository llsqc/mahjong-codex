"""Streaming, seat-specific MJAI projection. Only Prefix values go downstream."""
from dataclasses import dataclass, replace
from itertools import islice

from src.domain import Event, State, Tile, event_prefix


@dataclass(frozen=True)
class Marker:
    """Public MJAI metadata inserted after exactly this many domain events."""
    after_events: int
    kind: str
    actor: int | None = None
    tile: str | None = None


@dataclass(frozen=True)
class Prefix:
    match_id: str
    hand_id: str
    source_seq: int
    opening: State
    events: tuple[Event, ...] = ()
    markers: tuple[Marker, ...] = ()
    pending_reach: int | None = None
    ended: bool = False

    @property
    def decision_id(self):
        # One possible checkpoint per source row, including marker-only updates.
        return f"{self.match_id}/{self.hand_id}/{self.source_seq}"


def _require(ok, code):
    if not ok:
        raise ValueError(code)


def _seat(value):
    _require(type(value) is int and 0 <= value < 4, "seat")
    return value


def _tile(value, *, nullable=False):
    if nullable and value in (None, "?"):
        return None
    _require(type(value) is str, "tile")
    if len(value) == 1 and value in "ESWNPFC":
        return f"{'ESWNPFC'.index(value) + 1}z"
    if value in ("5mr", "5pr", "5sr"):
        return "0" + value[1]
    _require(len(value) == 2 and value[1] in "mps" and value[0] != "0", "tile")
    return str(Tile(value))


def _opening(row, seat, match_format):
    hands = row.get("tehais")
    _require(type(hands) is list and len(hands) == 4, "tehais")
    own = hands[seat]
    _require(type(own) is list and len(own) == 13, "opening_hand")
    indicator = _tile(row.get("dora_marker"), nullable=True)
    return State(dict(
        match_format=match_format, round_wind=row.get("bakaze"),
        round_number=row.get("kyoku"), honba=row.get("honba"),
        sticks=row.get("kyotaku"), dealer=row.get("oya"), self=seat,
        scores=row.get("scores", [None] * 4),
        hand=[_tile(t, nullable=True) for t in own], draw=None,
        discards=[[] for _ in range(4)], melds=[[] for _ in range(4)],
        dora_indicators=[indicator],
    ))


def _advance(prefix, row, kind):
    actor = _seat(row.get("actor")) if kind not in ("dora", "ryukyoku", "end_kyoku") else None
    count = len(prefix.events)
    if prefix.pending_reach is not None:
        _require(kind == "dahai" and actor == prefix.pending_reach, "reach_discard")
    if prefix.markers and prefix.markers[-1].kind == "ryukyoku":
        _require(kind == "end_kyoku", "after_draw_game")
    if count and prefix.events[-1].kind in ("ron", "tsumo"):
        multi_ron = prefix.events[-1].kind == "ron" and kind == "hora" and actor != row.get("target")
        _require(kind == "end_kyoku" or multi_ron, "after_win")

    if kind in ("reach", "reach_accepted", "dora", "ryukyoku", "end_kyoku"):
        tile = _tile(row.get("dora_marker")) if kind == "dora" else None
        marker = Marker(count, kind, actor, tile)
        return replace(prefix, markers=prefix.markers + (marker,),
                       pending_reach=actor if kind == "reach" else None,
                       ended=kind == "end_kyoku")

    if kind == "tsumo":  # MJAI tsumo is a draw, not a self-drawn win.
        tile = _tile(row.get("pai"), nullable=True) if actor == prefix.opening.self else None
        move, payload = "draw", dict(tile=tile)
    elif kind == "dahai":
        move = "riichi" if prefix.pending_reach is not None else "discard"
        payload = dict(tile=_tile(row.get("pai")), tsumogiri=row.get("tsumogiri"))
    elif kind in ("chi", "pon", "daiminkan", "ankan", "kakan"):
        consumed = row.get("consumed")
        _require(type(consumed) is list, "consumed")
        move, payload = kind, dict(consumed=[_tile(t) for t in consumed])
        if kind != "ankan":
            payload["tile"] = _tile(row.get("pai"))
        if kind in ("chi", "pon", "daiminkan"):
            payload["target"] = row.get("target")
    elif kind == "hora":
        target = _seat(row.get("target"))
        move = "tsumo" if target == actor else "ron"
        payload = dict(target=target)
        if row.get("pai") not in (None, "?"):
            payload["tile"] = _tile(row["pai"])
    else:
        raise ValueError("unsupported_mjai")

    event = Event(dict(match_id=prefix.match_id, hand_id=prefix.hand_id, seq=count,
                       actor=actor, kind=move, payload=payload))
    events = event_prefix((*prefix.events, event), prefix.opening.self)
    return replace(prefix, events=events, pending_reach=None)


class Replay:
    """One match. Append one decoded MJAI object at a time, in source order."""

    def __init__(self, match_id, self_seat, match_format="unknown"):
        _require(type(match_id) is str and match_id.strip() and "/" not in match_id, "match_id")
        _require(match_format in ("unknown", "east_only", "hanchan"), "format")
        self._match = match_id
        self._seat = _seat(self_seat)
        self._format = match_format
        self.reset()

    def reset(self):
        self._last = None
        self._hand = 0
        self._current = None
        self._finished = False

    def append(self, row) -> Prefix | None:
        _require(type(row) is dict and type(row.get("type")) is str, "mjai_object")
        _require(not self._finished, "after_game")
        expected = 0 if self._last is None else self._last + 1
        seq = row.get("seq", expected)
        _require(type(seq) is int and seq >= 0 and
                 (self._last is None or seq == expected), "source_order")
        kind = row["type"]
        current = self._current
        if kind == "start_game":
            _require(self._last is None, "duplicate_game")
        elif kind == "end_game":
            _require(current is not None and current.ended, "unfinished_hand")
            self._finished = True
            current = None
        elif kind == "start_kyoku":
            _require(current is None or current.ended, "unfinished_hand")
            opening = _opening(row, self._seat, self._format)
            self._hand += 1
            current = Prefix(self._match, str(self._hand), seq, opening)
        else:
            _require(current is not None and not current.ended, "outside_hand")
            current = _advance(replace(current, source_seq=seq), row, kind)
        self._last, self._current = seq, current
        return current

    def play(self, rows, *, limit=None):
        """Reset and yield after each in-hand row. Limit counts all source rows."""
        _require(limit is None or (type(limit) is int and limit >= 0), "limit")
        self.reset()
        for row in islice(rows, limit):
            prefix = self.append(row)
            if prefix is not None:
                yield prefix
