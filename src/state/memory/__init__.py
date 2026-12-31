"""Consume one TASK-008 Prefix per source row. New match requires a new instance."""
from collections import Counter

from src.domain import Action, State, event_prefix
from src.replay import Prefix
from .strategy import Strategy, Summary, summarize

__all__ = ["StrategyMemory", "Strategy", "Summary"]


def _require(ok):
    if not ok:
        raise ValueError("memory_prefix")


def _event(state, event, previous):
    actor, kind = event.actor, event.kind
    own = actor == state.self
    data = state.to_dict()
    payload = event.to_dict()["payload"]
    hand = data["hand"]
    tile = payload.get("tile")
    groups = data["melds"][actor]
    if kind == "draw":
        if own:
            _require(tile is not None)
            hand.append(tile)
            data["draw"] = tile
        return State(data)

    if own:
        state.validate_action(Action(dict(payload, kind=kind, id="observed")))
    if kind == "pass":
        return state
    if kind in ("discard", "riichi"):
        if own:
            hand.remove(tile)
            data["draw"] = None
        data["discards"][actor].append(payload)
        if kind == "riichi":
            _require(not state.riichi[actor])
            data["riichi"][actor] = True
    else:
        if own:
            data["draw"] = None
            for code in ([tile] if kind == "kakan" else payload["consumed"]):
                hand.remove(code)
        if kind == "kakan":
            for group in groups:
                if (group["kind"] == "pon" and
                        Counter(group["consumed"] + [group["tile"]]) == Counter(payload["consumed"])):
                    payload["target"] = group["target"]
                    groups.remove(group)
                    break
            else:
                raise ValueError("missing_pon")
        elif kind != "ankan":
            target = payload["target"]
            last = next((e for e in reversed(previous) if e.kind != "pass"), None)
            _require(last and last.kind in ("discard", "riichi") and last.actor == target
                     and last.payload["tile"] == tile)
            data["discards"][target][-1]["called_by"] = actor
        groups.append(dict(payload, kind=kind))
    return State(data)


class StrategyMemory:
    """Single stream, no advice input. On rejection pause until correct row or rebuild."""

    def __init__(self, match_id: str):
        self._match = match_id
        self._prefix = None
        self._state = None
        self._summary = None
        self._finished = False
        self._boundary = None

    def close(self):
        self._prefix = self._state = self._summary = None
        self._boundary = None
        self._finished = True

    def update(self, prefix: Prefix) -> Summary | None:
        _require(not self._finished and isinstance(prefix, Prefix)
                 and prefix.match_id == self._match
                 and type(prefix.source_seq) is int and prefix.source_seq >= 0)
        old = self._prefix
        if old:
            _require(prefix.source_seq == old.source_seq + 1
                     and prefix.opening.self == old.opening.self)
        if old is None:
            number = 1
            if self._boundary:
                number, seq, seat = self._boundary
                _require(prefix.source_seq == seq and prefix.opening.self == seat)
            _require(prefix.hand_id == str(number) and not prefix.events and not prefix.markers
                     and not prefix.ended and prefix.pending_reach is None)
            opening = prefix.opening
            _require(None not in opening.hand and len(opening.hand) == 13
                     and not any(opening.discards) and not any(opening.melds))
            state = State(dict(opening.to_dict(), riichi=[False] * 4))
            previous = None
        else:
            _require(prefix.hand_id == old.hand_id and prefix.opening == old.opening)
            previous = self._summary
            state = self._advance(prefix, old)
        result = summarize(prefix, state, previous) if state is not None else None
        if prefix.ended:
            # Keep only the next expected cursor, never the finished hand.
            self._boundary = int(prefix.hand_id) + 1, prefix.source_seq + 1, prefix.opening.self
            self._prefix = self._state = self._summary = None
        else:
            self._boundary = None
            self._prefix, self._state, self._summary = prefix, state, result
        return result

    def _advance(self, p, old):
        state = self._state
        if p.events != old.events:
            _require(p.events and p.events[:-1] == old.events and p.markers == old.markers
                     and not p.ended and p.pending_reach is None)
            event = event_prefix(p.events, p.opening.self)[-1]
            _require((event.match_id, event.hand_id, event.seq) ==
                     (p.match_id, p.hand_id, len(old.events)))
            _require(old.pending_reach == (event.actor if event.kind == "riichi" else None))
            if event.kind in ("tsumo", "ron"):
                return None
            _require(state is not None)
            if event.actor != state.self and event.kind != "pass":
                _require(len(state.hand) % 3 == 1)
            return _event(state, event, old.events)

        _require(p.markers and p.markers[:-1] == old.markers and old.pending_reach is None)
        marker = p.markers[-1]
        _require(marker.after_events == len(p.events)
                 and p.ended == (marker.kind == "end_kyoku")
                 and p.pending_reach == (marker.actor if marker.kind == "reach" else None))
        if marker.kind in ("ryukyoku", "end_kyoku"):
            return None
        _require(state is not None)
        if marker.kind == "dora":
            return State(dict(state.to_dict(), dora_indicators=[*state.dora_indicators, marker.tile]))
        _require(marker.kind in ("reach", "reach_accepted") and marker.actor in range(4))
        if marker.kind == "reach_accepted":
            _require(state.riichi[marker.actor])
        return state
