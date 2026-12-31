"""Tail-shaped synthetic rows and independent per-arrival expectations."""
from dataclasses import dataclass

from src.web.scenarios import discard, draw, opening

FORMATS = ("east_only", "hanchan")
HAND = "4m 5mr 5m 6m 7m 1p 3p 7p 9s 2s 4s E S"
FIRST = "web-1/1/2"
SECOND = "web-1/1/10"
FRESH = "web-2/1/2"


@dataclass(frozen=True)
class Step:
    row: dict
    now: float
    reason: str
    show: str | None = None


@dataclass(frozen=True)
class Case:
    fmt: str
    name: str
    steps: tuple[Step, ...]
    triggers: tuple[int, ...]  # one-based arrival numbers, independent of Tail seq
    recovery: int


class Script:
    def __init__(self, fmt):
        self.fmt = fmt
        self.steps = []
        self.triggers = []
        self.epoch = 1
        self.seq = 0
        self.now = 1
        self.start()

    def put(self, data, reason, show=None, *, fault=False, live=True, seen=None):
        self.seq += 1
        row = dict(kind=data["kind"], epoch=self.epoch, seq=self.seq,
                   seen=self.now if seen is None else seen, live=live, data=data)
        self.steps.append(Step(row, self.now, reason, show))
        if fault:
            self.triggers.append(len(self.steps))

    def event(self, event, stamp, reason="live", **opts):
        self.put(dict(kind="mjai_event", ts_ms=stamp, event=event), reason, **opts)

    def start(self, base=0, **opts):
        for i, event in enumerate(opening(self.fmt, HAND, 0)):
            self.event(event, base + i, "boundary", **opts)

    def tile(self, stamp=10, **opts):
        self.event(draw(0, "8m"), stamp, **opts)

    def reply(self, stamp=11, show=None, reason="live", **opts):
        self.put(dict(kind="bot_reaction", ts_ms=stamp, actor_id=0,
                      trigger=draw(0, "8m"), action=discard(0, "8m")),
                 reason, show, **opts)

    def lap(self, answered=True):
        self.tile()
        if answered:
            self.reply(show=FIRST)
        self.event(discard(0, "8m"), 12)
        for actor in range(1, 4):
            self.event(draw(actor), 12 + actor * 2)
            self.event(discard(actor, f"{actor}s"), 13 + actor * 2)

    def rotate(self):
        self.epoch += 1
        self.seq = 0
        self.put(dict(kind="reset", reason="replaced"), "source_reset", fault=True)

    def fresh(self, base=100, decision=FRESH):
        self.start(base)
        self.tile(base + 10)
        self.reply(base + 11, decision)

    def case(self, name, recovery=None):
        return Case(self.fmt, name, tuple(self.steps), tuple(self.triggers),
                    recovery if recovery is not None else len(self.steps))


def library(fmt):
    s = Script(fmt)
    s.lap()
    s.reply(11, reason="duplicate", fault=True)
    s.tile(20)
    s.reply(19, fault=True)
    s.reply(20, SECOND)
    s.reply(21)  # distinct stamp, already consumed window
    s.reply(21, reason="duplicate")
    yield s.case("repeat-stale", recovery=15)

    s = Script(fmt)
    s.lap()
    s.reply(20, fault=True)
    s.now += 0.499
    s.tile(20, show=SECOND)
    yield s.case("early-inside")

    s = Script(fmt)
    s.lap()
    s.reply(20, fault=True)
    s.now += 0.5
    s.tile(20, fault=True)
    s.reply(21, SECOND)
    yield s.case("early-limit")

    s = Script(fmt)
    s.lap(answered=False)
    s.tile(20, fault=True)
    s.reply(21, fault=True)
    s.rotate()
    s.fresh()
    yield s.case("unanswered")

    s = Script(fmt)
    s.lap()
    s.tile(11, fault=True)
    s.reply(21, fault=True)
    s.rotate()
    s.fresh()
    yield s.case("equal-stamp")

    s = Script(fmt)
    s.tile()
    s.seq += 1
    s.reply(reason="gap", fault=True)
    s.seq -= 2
    s.reply(12, reason="old_seq", fault=True)
    s.seq += 1
    s.tile(13, reason="unsynced")
    s.fresh()
    yield s.case("gap-backfill")

    s = Script(fmt)
    s.tile()
    s.epoch += 1
    s.seq = 0
    s.reply(reason="gap", fault=True)
    s.reply(12, reason="unsynced", fault=True)
    s.fresh()
    yield s.case("missing-reset")

    s = Script(fmt)
    s.tile()
    s.rotate()
    s.start(100)
    s.tile(110)
    s.epoch, s.seq = 1, 3
    s.reply(reason="old_epoch", fault=True)
    s.epoch, s.seq = 2, 4
    s.reply(111, FRESH)
    yield s.case("old-epoch")

    s = Script(fmt)
    s.tile()
    s.reply(show=FIRST)
    s.rotate()
    s.start()
    s.tile(reason="replay", fault=True)
    s.reply(reason="replay", fault=True)
    s.rotate()
    s.fresh(200, "web-3/1/2")
    yield s.case("rotate-replay")

    s = Script(fmt)
    s.tile()
    s.rotate()
    s.start(100, live=False)
    s.tile(110, reason="history", live=False, fault=True)
    s.reply(111, fault=True)
    s.rotate()
    s.fresh(200, "web-3/1/2")
    yield s.case("history-live")

    s = Script(fmt)
    s.tile()
    s.now = 6
    s.reply(fault=True)
    s.reply(reason="duplicate", fault=True)
    s.rotate()
    s.fresh()
    yield s.case("deadline-duplicate")

    s = Script(fmt)
    s.now = 6
    s.tile(seen=1, reason="expired", fault=True)
    s.reply(fault=True)
    s.rotate()
    s.fresh()
    yield s.case("expired-draw")

    s = Script(fmt)
    s.tile()
    s.seq -= 1
    s.reply(reason="old_seq", fault=True)
    s.now = 5.999
    s.reply(12, FIRST)
    yield s.case("old-seq-inside")
