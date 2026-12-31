"""Single-owner web coordinator. All input and inference boundaries are injected."""
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass, field
from math import isfinite
from threading import Event

from src.decision.unified import Session
from src.domain import Action, Reference


@dataclass
class _Slot:
    turn: dict
    ready: Event = field(default_factory=Event)
    reference: Reference | None = None


class Flow:
    """Poll on one thread, including idle ticks. The injected client stays caller-owned."""

    def __init__(self, *, tail, guard, tracker_factory, matcher, client, match_format, clock):
        if match_format not in ("east_only", "hanchan"):
            raise ValueError("match_format")
        self._tail, self._guard, self._factory = tail, guard, tracker_factory
        self._matcher, self._client = matcher, client
        self._format, self._clock = match_format, clock
        # Changing matches must not join a previous client's worker inside poll().
        self._pool = ThreadPoolExecutor(2)
        self._session = self._tracker = self._epoch = None
        self._slot = self._run = self._played = None
        self._last = float("-inf")
        self._closed = False
        self._reviews = []

    @property
    def reviews(self):
        """072 ReviewLogs in match order, available after close."""
        return tuple(self._reviews)

    def _provide(self, prefix, legal, *, deadline, cancel):
        # Only a worker waits. Capture once so replacement cannot redirect a waiter.
        slot = self._slot
        if (slot is None or slot.turn["prefix"] != prefix or cancel.is_set()
                or legal.actions != slot.turn["legal"].actions):
            return None
        if (slot.ready.wait(max(0, deadline - self._clock()))
                and not cancel.is_set() and self._clock() < deadline):
            return slot.reference
        return None

    def _cancel(self):
        if self._slot is not None:
            self._session.cancel()
            self._slot.ready.set()
            self._slot = self._run = None
            self._matcher.reset()

    def _retire(self):
        if self._slot is None:
            self._matcher.reset()
        else:
            self._cancel()
        if self._session is not None:
            self._session.close()
        self._session = self._tracker = self._epoch = self._played = None

    def _advance(self, row, allow):
        event = row["data"]["event"]
        if event["type"] == "start_game":
            self._retire()
            match = f"web-{len(self._reviews) + 1}"
            self._tracker = self._factory(match, self._format)
            self._session = Session(match, self._provide, self._client,
                                    executor=self._pool, clock=self._session_clock)
            self._reviews.append(self._session.review)
            self._epoch = row["epoch"]
        if self._tracker is None:
            return
        self._cancel()
        state = self._tracker.feed(row)
        prefix, snap, legal = state["prefix"], state["snapshot"], state["legal"]
        if prefix is not None:
            self._session.update(prefix)
            self._record_play(prefix)
        if (not allow or prefix is None or snap is None or legal is None
                or not legal.complete or len(legal.actions) < 2):
            return
        if (prefix != snap.prefix or snap.state.match_format != self._format
                or not getattr(snap.state, "history_complete", False)):
            raise ValueError("unsynchronized")
        started = row["seen"]
        # 072 reserves 1.5 seconds before the hard presentation deadline.
        end = started + 5
        cutoff = end - 1.5
        if self._now() >= cutoff:
            return
        self._slot = _Slot(dict(prefix=prefix, snapshot=snap, legal=legal, deadline=cutoff))
        self._run = self._session.submit(snap, started=started, deadline=end)
        if self._run.ticket.legal.actions != legal.actions:
            raise ValueError("legal_mismatch")
        self._played = (prefix, legal.actions)

    def _record_play(self, prefix):
        if self._played is None:
            return
        old, actions = self._played
        if old.hand_id == prefix.hand_id and old.events == prefix.events and not prefix.ended:
            return  # reach marker may precede the actual discard
        self._played = None
        if old.hand_id != prefix.hand_id or len(prefix.events) != len(old.events) + 1:
            return
        event = prefix.events[-1]
        if event.actor != old.opening.self or event.kind not in {a.kind for a in actions}:
            return
        move = Action(dict(event.payload, kind=event.kind, id="played"))
        if any(a.signature() == move.signature() for a in actions):
            self._session.played(old.decision_id, move)

    def _feed(self, row):
        now = self._now()
        verdict = self._guard.feed(row, now=now)
        if verdict["op"] == "drop":
            return
        if verdict["op"] != "apply" or row["kind"] == "reset":
            self._retire()
            return
        if self._epoch != row["epoch"] and self._session is not None:
            self._retire()
        allow = (verdict["allow"] is True and row["live"] is True
                 and 0 <= now - row["seen"] < 5)
        if row["kind"] == "mjai_event":
            self._advance(row, allow)
        if self._session is None:
            return
        now = self._now()
        slot = self._slot
        turn = slot.turn if allow and slot and now < slot.turn["deadline"] else None
        ref = self._matcher.feed(row, turn=turn, now=now)
        if row["kind"] == "bot_reaction" and (not allow or (slot and turn is None)):
            # Historical and expired reactions cannot seed a future trigger.
            self._matcher.reset()
        elif (turn and not slot.ready.is_set() and isinstance(ref, Reference)
              and ref.decision_id == turn["prefix"].decision_id
              and self._now() < turn["deadline"]):
            slot.reference = ref
            slot.ready.set()
        if row["kind"] == "mjai_event" and row["data"]["event"]["type"] == "end_game":
            self._retire()

    def _session_clock(self):
        # Preserve nonnegative stage durations while retiring a broken clock.
        now = self._clock()
        return max(self._last, now) if isfinite(now) else self._last

    def _now(self):
        now = self._clock()
        if not isfinite(now) or now < self._last:
            raise ValueError("clock")
        self._last = now
        return now

    def poll(self):
        if self._closed:
            return []
        try:
            rows = self._tail.poll(now=self._now())
        except (OSError, ValueError):
            self._retire()
            self._guard.desync()
            return []
        for row in rows:
            try:
                self._feed(row)
            except ValueError:
                self._retire()
                self._guard.desync()
        # Drain the entire batch before authorizing a request or delivery.
        if self._run is None:
            return []
        try:
            self._now()
        except ValueError:
            self._retire()
            self._guard.desync()
            return []
        result = self._session.poll(self._run)
        if self._run.ticket.result is not None:
            if self._run.ticket.reference is None:
                self._matcher.reset()
            self._slot.ready.set()
            self._slot = self._run = None
        return [result] if result and result.action is not None else []

    def close(self):
        if not self._closed:
            self._closed = True
            try:
                self._retire()
                self._guard.reset()
            finally:
                self._pool.shutdown(wait=True)
                self._tail.close()
