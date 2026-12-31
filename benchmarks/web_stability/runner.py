"""Synthetic-only, single-owner soak of the production web path."""
import ctypes
import json
import os
import threading
from collections import Counter
from math import ceil
from pathlib import Path
from tempfile import TemporaryDirectory
from time import monotonic, sleep

from src.decision.pipeline import MockCodex
from src.web.flow import Flow
from src.web.guard import Guard
from src.web.match import Matcher
from src.web.state import Tracker
from src.web.tail import Tail

FAULTS = ("missing", "order", "disconnect", "rotation", "rollback", "replay")


def game(stamp):
    hand = "1m 2m 4m 5mr 8m 3p 4p 6p 9p 6s 7s P P".split()
    draw = dict(type="tsumo", actor=0, pai="9m")
    events = [dict(type="start_game", id=0),
              dict(type="start_kyoku", bakaze="E", kyoku=1, honba=0,
                   kyotaku=0, oya=0, scores=[25000]*4, dora_marker="2p",
                   tehais=[hand] + [["?"]*13]*3),
              draw, dict(type="dahai", actor=0, pai="9m", tsumogiri=True),
              dict(type="ryukyoku"), dict(type="end_kyoku"), dict(type="end_game")]
    rows = [dict(kind="mjai_event", ts_ms=stamp+i*2, event=e)
            for i, e in enumerate(events)]
    rows.insert(3, dict(kind="bot_reaction", ts_ms=stamp+5, actor_id=0,
                        trigger=draw, action=events[3]))
    return rows


def handles():
    if os.name == "nt":
        kernel = ctypes.windll.kernel32
        count = ctypes.c_ulong()
        if not kernel.GetProcessHandleCount(ctypes.c_void_p(-1), ctypes.byref(count)):
            raise OSError("handle count")
        return count.value
    return len(os.listdir("/proc/self/fd")) if Path("/proc/self/fd").exists() else None


def distribution(seconds):
    values = sorted(seconds)
    return dict(n=len(values), **{
        name: round(values[ceil(len(values)*q)-1]*1000, 3) if values else None
        for name, q in (("p50", .5), ("p95", .95), ("p99", .99), ("max", 1))})


class Meter(Tail):
    def __init__(self, path):
        self.reads = []
        self.pending = self.peak = self.total = 0
        self.resets = Counter()
        super().__init__(path)

    def poll(self, *, now):
        start = monotonic()
        rows = super().poll(now=now)
        if rows:
            self.read_end = monotonic()
            self.reads.append(self.read_end-start)
        for row in rows:
            if row["kind"] == "reset":
                self.resets[row["data"]["reason"]] += 1
            else:
                self.pending -= 1
                self.total += 1
        return rows


class Probe(Guard):
    def __init__(self):
        self.reasons = Counter()
        self.losses = 0
        super().__init__()

    def desync(self):
        self.losses += 1
        super().desync()

    def feed(self, row, *, now):
        result = super().feed(row, now=now)
        self.reasons[result["reason"]] += 1
        return result


class Client(MockCodex):
    def __init__(self):
        super().__init__("normal")
        self.release = threading.Event()
        self.release.set()
        self.entered = threading.Event()
        self.done = threading.Event()
        self.cancelled = 0

    def decide(self, request, legal, **options):
        self.entered.set()
        if not self.release.wait(6):
            raise TimeoutError("mock release")
        self.cancelled += int(options["cancel"].is_set())
        result = super().decide(request, legal, **options)
        self.done.set()
        return result


class Run:
    def __init__(self, directory, fmt, burst):
        self.path = Path(directory)/"logs"/"synthetic"/"inspector.jsonl"
        self.path.parent.mkdir(parents=True)
        self.path.touch()
        self.client, self.guard = Client(), Probe()
        self.offset = 0
        self.latencies = []
        self.after_read = []
        self.started = 0
        self.seen = set()
        self.stale = self.duplicates = 0
        self.burst = burst
        self.target_stamp = self.expected = None
        self.path.write_bytes(self.encode(game(0)))
        self.tail = Meter(self.path)
        self.tail.pending = self.tail.peak = 8

        class ObservedTracker(Tracker):
            def feed(tracker, row):
                state = super().feed(row)
                if row["data"]["ts_ms"] == self.target_stamp and state["snapshot"]:
                    self.expected = state["prefix"].decision_id
                    self.read_end = self.tail.read_end
                return state

        self.flow = Flow(tail=self.tail, guard=self.guard, tracker_factory=ObservedTracker,
                         matcher=Matcher(), client=self.client, match_format=fmt,
                         clock=lambda: monotonic()+self.offset)

    @staticmethod
    def encode(rows):
        return "".join(json.dumps(row)+"\n" for row in rows).encode()

    def append(self, rows):
        with self.path.open("ab") as stream:
            stream.write(self.encode(rows))
        self.tail.pending += len(rows)
        self.tail.peak = max(self.tail.peak, self.tail.pending)

    def tick(self):
        for item in self.flow.poll():
            key = item.decision_id
            self.duplicates += int(key in self.seen)
            self.seen.add(key)
            self.current = key
            if key != self.expected or monotonic()-self.started >= 5:
                self.stale += 1
            else:
                shown = monotonic()
                self.latencies.append(shown-self.started)
                self.after_read.append(shown-self.read_end)
                self.expected = None
        if self.tail.pending:
            raise AssertionError(("undrained rows", self.tail.pending, self.tail.resets))

    def until(self, condition):
        limit = monotonic()+6
        while not condition():
            self.tick()
            if monotonic() >= limit:
                raise AssertionError(("poll timeout", self.guard.reasons, self.tail.resets))
            sleep(.005)

    def fault(self, name, rows):
        losses = self.guard.losses
        if name in ("missing", "order"):
            # Omit the opening, or deliver discard before draw.
            self.append([rows[i] for i in ([0, 2, 3] if name == "missing" else [0, 1, 4, 2, 3])])
            self.tick()
        elif name == "replay":
            duplicates = self.guard.reasons["duplicate"]
            for _ in range(self.burst):
                self.append(rows)
            self.tick()
            if self.guard.reasons["duplicate"]-duplicates != len(rows)*self.burst:
                raise AssertionError("replay admitted")
            return
        else:
            client = self.client
            client.entered.clear()
            client.done.clear()
            client.release.clear()
            self.append(rows[:4])
            self.until(client.entered.is_set)
            if name == "rollback":
                self.offset = -10
                self.tick()
                self.offset = 0
            else:
                if name == "disconnect":
                    self.path.unlink()
                    self.tick()
                    self.path.touch()
                else:
                    replacement = self.path.with_suffix(".new")
                    replacement.write_bytes(b"")
                    replacement.replace(self.path)
                self.tick()
            client.release.set()
            if not client.done.wait(2):
                raise AssertionError("missing late reply")
            self.tick()
            # Replay the same prefix across desync, then end the rebuilt game.
            self.append(rows)
            self.tick()
        if self.guard.losses <= losses:
            raise AssertionError(("fault missed", name))

    def exercise(self, cycles, pause):
        self.tick()
        previous = game(0)
        for i in range(cycles):
            fault = FAULTS[i % len(FAULTS)]
            stamp = 100*i+100
            self.fault(fault, previous if fault == "replay" else game(stamp))
            previous = game(stamp+50)
            self.target_stamp = stamp+54
            self.append(previous[:4])
            self.started = monotonic()
            self.until(lambda: len(self.latencies) > i)
            if self.client.requests[-1].decision_id != self.current:
                raise AssertionError("unexpected decision")
            self.target_stamp = None
            self.append(previous[4:])
            self.tick()
            sleep(pause)
        self.tick()


def run(fmt, cycles=6, burst=16, pause=.1):
    if not 1 <= cycles <= 3000 or not 1 <= burst <= 128 or not .01 <= pause <= 10:
        raise ValueError("load bounds")
    start = monotonic()
    before = set(threading.enumerate())
    base = handles()
    with TemporaryDirectory(dir=Path(__file__).parent) as directory:
        r = Run(directory, fmt, burst)
        try:
            r.exercise(cycles, pause)
        finally:
            r.client.release.set()
            r.flow.close()
    # A joined Windows worker may still be tearing down its native thread.
    immediate = handles()
    sleep(.2)
    end = handles()
    faults = Counter(FAULTS[i % len(FAULTS)] for i in range(cycles))
    late = sum(faults[k] for k in ("disconnect", "rotation", "rollback"))
    result = dict(format=fmt, cycles=cycles, burst=burst, pause=pause, faults=faults, rows=r.tail.total,
                  peak_unread=r.tail.peak, remaining=r.tail.pending, resets=r.tail.resets,
                  guard=r.guard.reasons, read_ms=distribution(r.tail.reads),
                  decision_ms=distribution(r.after_read), total_ms=distribution(r.latencies),
                  requests=len(r.client.requests),
                  cancelled=r.client.cancelled, stale=r.stale, duplicates=r.duplicates,
                  threads_left=len(set(threading.enumerate())-before),
                  handles_before=base, handles_immediate=immediate, handles_after=end, seconds=round(monotonic()-start, 3))
    if (r.stale or r.duplicates or result["threads_left"] or r.client.cancelled != late
            or r.guard.reasons["replay"] != 2*late
            or result["requests"] != cycles+late or r.tail.resets != Counter(
                unreadable=faults["disconnect"], replaced=faults["rotation"])):
        raise AssertionError(result)
    return result
