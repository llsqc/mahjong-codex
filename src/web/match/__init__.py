"""Single-stream, offline join of sanitized inspector rows to decision windows."""
from math import isfinite

from src.domain import Reference, match_signature
from src.replay import _tile

__all__ = ["Matcher"]

_CALLS = ("chi", "pon", "daiminkan")
_EARLY = 0.5


def _require(ok):
    if not ok:
        raise ValueError("invalid_match")


def _seat(value):
    _require(type(value) is int and 0 <= value < 4)
    return value


def _time(value):
    _require(type(value) in (int, float) and isfinite(value))
    return value


def _move(raw, seat):
    """Normalize MJAI without accepting extraneous action coordinates."""
    kind = raw["type"]
    if "actor" in raw:
        _require(_seat(raw["actor"]) == seat)
    fields = raw.keys() - {"type", "actor"}
    if kind == "none":
        _require(not fields)
        return dict(kind="pass")
    if kind == "hora":
        _require(fields <= {"target", "pai"})
        target = _seat(raw["target"])
        move = dict(kind="tsumo" if target == seat else "ron", target=target)
        if "pai" in raw:
            move["tile"] = _tile(raw["pai"])
        return move
    if kind in ("dahai", "reach"):
        _require(fields <= {"pai", "tsumogiri"})
        move = dict(kind="discard" if kind == "dahai" else "riichi", tile=_tile(raw["pai"]))
        if kind == "dahai" or "tsumogiri" in raw:
            _require(type(raw["tsumogiri"]) is bool)
            move["tsumogiri"] = raw["tsumogiri"]
        return move
    _require(kind in (*_CALLS, "ankan", "kakan"))
    _require(type(raw["consumed"]) is list)
    move = dict(kind=kind, consumed=tuple(map(_tile, raw["consumed"])))
    if kind != "ankan":
        move["tile"] = _tile(raw["pai"])
    if kind in _CALLS:
        move["target"] = _seat(raw["target"])
    expected = {"consumed"} if kind == "ankan" else {"consumed", "pai"}
    _require(fields == (expected | {"target"} if kind in _CALLS else expected))
    return move


def _trigger(raw):
    actor = _seat(raw["actor"])
    if raw["type"] == "tsumo":
        _require(raw.keys() == {"type", "actor", "pai"})
        move = dict(kind="draw", tile=_tile(raw["pai"]))
    else:
        _require(raw["type"] in ("dahai", "chi", "pon", "ankan", "kakan"))
        move = _move(raw, actor)
    kind = move.pop("kind")
    return actor, kind, tuple(sorted(move.items()))


def _event_key(event):
    kind = "discard" if event.kind == "riichi" else event.kind
    return event.actor, kind, tuple(sorted(event.payload.items()))


def _window(turn, key, now):
    p, snapshot, legal = turn["prefix"], turn["snapshot"], turn["legal"]
    deadline = _time(turn["deadline"])
    _require(now < deadline and snapshot.prefix == p and not p.ended
             and p.pending_reach is None and p.events)
    # Marker-only checkpoints cannot reopen a prior action.
    _require(not p.markers or p.markers[-1].after_events < len(p.events))
    seat = _seat(p.opening.self)
    last, w = p.events[-1], snapshot.window
    _require(snapshot.state.self == seat and (last.match_id, last.hand_id) == (p.match_id, p.hand_id))
    _require(_event_key(last) == key)
    actor, kind, _ = key
    if actor == seat:
        _require(kind in ("draw", "chi", "pon"))
        _require(w.phase == ("draw" if kind == "draw" else "after_call"))
        if kind == "draw":
            _require(last.payload["tile"] == snapshot.state.draw)
    else:
        _require(kind in ("discard", "kakan", "ankan") and w.phase == kind and w.target == actor)
        _require(w.tile in last.payload["consumed"] if kind == "ankan" else w.tile == last.payload["tile"])
    actions = legal.require_complete()
    _require(len({a.id for a in actions}) == len(actions))
    return p, seat, snapshot, actions, deadline


def _reference(window, signature):
    p, seat, snapshot, actions, _ = window
    w = snapshot.window
    if "consumed" in signature:
        signature = dict(signature, consumed=list(signature["consumed"]))
    action = match_signature(signature, actions)
    if w.phase == "after_call":
        _require(action.kind == "discard" and not action.tsumogiri)
    elif w.phase == "draw":
        _require(action.kind in ("discard", "riichi", "ankan", "kakan", "tsumo", "pass"))
        if action.kind == "tsumo" or getattr(action, "tsumogiri", False):
            draw = p.events[-1].payload["tile"]
            _require(getattr(action, "tile", draw) == draw)
    elif action.kind != "pass":
        _require(action.kind == "ron" or (w.phase == "discard" and action.kind in _CALLS))
        _require(action.target == w.target and getattr(action, "tile", w.tile) == w.tile)
        if action.kind == "chi":
            _require(w.target == (seat + 3) % 4)
    return Reference(dict(decision_id=p.decision_id, action_id=action.id, ranked=[action.id]))


class Matcher:
    """One active checkpoint. Early replies survive only until the next event."""

    def __init__(self):
        self.reset()

    def reset(self):
        self._epoch = self._seq = 0
        self._now = float("-inf")
        self._seen = set()
        self._ids = set()
        self._resolved = {}
        self.cancel()

    def cancel(self):
        """Drop in-flight joins, but keep the evidence for completed draws."""
        self._active = None
        self._early = {}

    def _resolve(self, key, window, signature, draw_ms, reply_ms):
        ref = _reference(window, signature)
        p = window[0]
        if key[1] == "draw":
            self._resolved[key] = (p.events[-1], max(draw_ms, reply_ms))
        return ref

    def feed(self, row, *, turn, now):
        try:
            epoch, seq = row["epoch"], row["seq"]
            _require(type(epoch) is int and type(seq) is int and epoch >= self._epoch and epoch > 0)
            if epoch != self._epoch or row["kind"] == "reset":
                self.reset()
                self._epoch = epoch
            _require(seq > self._seq and _time(row["seen"]) <= _time(now) and now >= self._now)
            if seq != self._seq + 1:
                self._active = None
                self._early.clear()
            self._seq, self._now = seq, now
            self._early = {k: v for k, v in self._early.items() if v[0] > now}
            if row["kind"] == "mjai_event":
                return self._event(row, turn, now)
            if row["kind"] == "bot_reaction" and row["live"] is True:
                return self._reply(row, turn, now)
        except (KeyError, AttributeError, IndexError, TypeError, ValueError, OverflowError):
            self._active = None
            self._early.clear()
        return None

    def _event(self, row, turn, now):
        early, self._early = self._early, {}
        self._active = None
        event = row["data"]["event"]
        if event["type"] in ("start_game", "start_kyoku", "end_game", "end_kyoku"):
            self._seen.clear()
            self._ids.clear()
            self._resolved.clear()
            return None
        key = _trigger(event)
        repeated = key in self._seen
        self._seen.add(key)
        if turn is None or row["live"] is not True:
            return None
        window = _window(turn, key, now)
        p, seat, *_ = window
        draw_ms = row["data"]["ts_ms"]
        _require(type(draw_ms) is int and draw_ms >= 0)
        previous = next((e for e in reversed(p.events[:-1]) if _event_key(e) == key), None)
        if repeated or previous is not None:
            # Only reopen a self draw if its most recent identical predecessor
            # was answered in this hand. Unresolved old requests are ambiguous.
            _require(key[1] == "draw" and previous is not None and key in self._resolved)
            answered, through_ms = self._resolved[key]
            _require(previous == answered and draw_ms > through_ms)
            _require(any(e.actor == seat and e.kind == "discard" and e.seq > previous.seq
                         for e in p.events[:-1]))
        _require(p.decision_id not in self._ids)
        self._ids.add(p.decision_id)
        pending = early.get((key, seat))
        if pending is not None:
            _, signature, reply_ms = pending
            if previous is None or reply_ms >= draw_ms:
                _require(signature is not None)
                return self._resolve(key, window, signature, draw_ms, reply_ms)
        self._active = key, window, draw_ms, previous is not None
        return None

    def _reply(self, row, turn, now):
        data = row["data"]
        key, seat = _trigger(data["trigger"]), _seat(data["actor_id"])
        reply_ms = data["ts_ms"]
        _require(type(reply_ms) is int and reply_ms >= 0)
        if turn is None:
            self._active = None
        if self._active is not None:
            current, window, draw_ms, repeated = self._active
            _require(_window(turn, current, now) == window)
            if current == key and seat == window[1]:
                if repeated and reply_ms < draw_ms:
                    return None
                self._active = None
                return self._resolve(key, window, _move(data["action"], seat), draw_ms, reply_ms)
        elif turn is not None:
            # Stale turn after cancellation or a previously consumed window.
            return None
        if (key not in self._seen or key in self._resolved) and now < row["seen"] + _EARLY:
            # Bound both residence and cardinality. Conflicts poison this key.
            _require(len(self._early) < 32)
            signature = _move(data["action"], seat)
            expires, prior, stamp = self._early.get((key, seat), (row["seen"] + _EARLY, signature, reply_ms))
            self._early[key, seat] = expires, signature if prior == signature else None, min(stamp, reply_ms)
        return None
