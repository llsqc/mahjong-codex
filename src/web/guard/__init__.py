"""Serial admission gate for one ordered Tail stream. No I/O or wall clock."""

from hashlib import sha256
import json
import math

__all__ = ["Guard"]

_MAX_AGE = 5.0
_MAX_RECORDS = 100_000


def _result(op, reason, allow=False):
    return {"op": op, "allow": allow, "reason": reason}


def _seconds(value):
    try:
        return type(value) in (int, float) and math.isfinite(value) and value >= 0
    except OverflowError:
        return False


def _identify(kind, data):
    """Validate the envelope only. Tracker and Matcher own MJAI semantics."""
    if not isinstance(data, dict) or data.get("kind") != kind:
        raise ValueError
    stamp = data.get("ts_ms")
    if type(stamp) is not int or stamp < 0:
        raise ValueError
    if kind == "mjai_event":
        event = data.get("event")
        if not isinstance(event, dict) or not isinstance(event.get("type"), str) or not event["type"]:
            raise ValueError
        name = event["type"]
        if name == "start_game":
            seat = event.get("id")
            if type(seat) is not int or seat not in range(4):
                raise ValueError
        identity = (kind, stamp, event)
    elif kind == "bot_reaction":
        actor = data.get("actor_id")
        if type(actor) is not int or actor not in range(4):
            raise ValueError
        if not all(isinstance(data.get(k), dict) for k in ("trigger", "action")):
            raise ValueError
        name = None
        identity = (kind, stamp, actor, data["trigger"], data["action"])
    else:
        raise ValueError
    encoded = json.dumps(identity, sort_keys=True, allow_nan=False, separators=(",", ":"))
    return name, sha256(encoded.encode("ascii")).digest()


class Guard:
    """Use reset() for a new stream. Tail reset rows preserve replay evidence."""

    def __init__(self):
        self.reset()

    def reset(self):
        self._epoch = self._seq = 0
        self._now = self._seen = 0
        self._live = False
        self._phase = "waiting"
        self._generation = 1
        self._records = {}

    def desync(self):
        """Retire the game, retaining stream position, time and replay evidence."""
        self._generation += 1
        self._phase = "waiting"

    def _invalidate(self, reason):
        self.desync()
        return _result("reset", reason)

    def feed(self, row, *, now):
        clock_ok = _seconds(now) and now >= self._now
        if clock_ok:
            self._now = now
        if not isinstance(row, dict):
            return self._invalidate("invalid")
        epoch, seq = row.get("epoch"), row.get("seq")
        if any(type(n) is not int or n < 1 for n in (epoch, seq)):
            return self._invalidate("invalid")
        if not clock_ok and (epoch, seq) <= (self._epoch, self._seq):
            return self._invalidate("clock")
        if epoch < self._epoch:
            return _result("drop", "old_epoch")

        kind = row.get("kind")
        changed = epoch > self._epoch
        missing_reset = changed and self._epoch != 0 and kind != "reset"
        if changed:
            self._epoch, self._seq = epoch, 0
            self._live = False
        if seq <= self._seq:
            return _result("drop", "old_seq")
        gap = seq != self._seq + 1
        self._seq = seq
        if not clock_ok:
            return self._invalidate("clock")
        if gap or missing_reset:
            return self._invalidate("gap")
        seen, live = row.get("seen"), row.get("live")
        if not _seconds(seen) or not self._seen <= seen <= now or type(live) is not bool:
            return self._invalidate("invalid_time")
        self._seen = seen
        if kind == "reset":
            return self._invalidate("source_reset")
        if self._live and not live:
            return self._invalidate("history_after_live")
        self._live = live

        try:
            name, key = _identify(kind, row.get("data"))
        except (ValueError, TypeError, RecursionError, OverflowError):
            return self._invalidate("invalid")
        previous = self._records.get(key)
        if previous == self._generation:
            return _result("drop", "duplicate")
        if previous is None and len(self._records) >= _MAX_RECORDS:
            return self._invalidate("capacity")
        # Retain only fingerprints. A replay in a new epoch can rebuild state,
        # but cannot create a fresh decision even when Tail marks it live.
        # An ignored mid-game row must still be applied if a complete
        # prefix subsequently arrives. Zero means observed, never applied.
        if self._phase == "waiting" and name != "start_game":
            self._records.setdefault(key, 0)
            return _result("drop", "unsynced")
        self._records[key] = self._generation

        if name == "start_game":
            if self._phase != "waiting":
                return self._invalidate("unexpected_start")
            self._phase = "game"
        elif name == "end_game":
            self._phase = "waiting"
        elif name == "start_kyoku":
            if self._phase != "game":
                return self._invalidate("unexpected_hand")
            self._phase = "hand"
        elif name == "end_kyoku":
            self._phase = "game"
        elif self._phase != "hand":
            if kind == "bot_reaction":
                return _result("drop", "no_hand")
            return self._invalidate("missing_hand")
        else:
            if not live:
                return _result("apply", "history")
            if previous is not None:
                return _result("apply", "replay")
            if now >= seen + _MAX_AGE:
                return _result("apply", "expired")
            return _result("apply", "live", True)
        return _result("apply", "boundary")
