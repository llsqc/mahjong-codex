"""In-memory synthetic demonstration. Run from the worktree as documented."""
from time import monotonic, sleep

from src.decision.pipeline import FORMATS, MockCodex
from src.decision.unified import Snapshot
from src.domain import Reference
from src.mahjong.actions import ActionRules, PassedWin, Window
from src.mahjong.scoring import Events
from src.manual.turns import example, prepare
from src.replay import Replay
from src.web.flow import Flow


class Tail:
    def __init__(self):
        self.rows = []
        self.seq = self.closed = 0
        self.epoch = 1

    def append(self, event=None, *, seen=0, live=True):
        kind = "mjai_event" if event else "bot_reaction"
        data = dict(kind=kind, ts_ms=100)
        if event:
            data["event"] = event
        else:
            data.update(actor_id=0, trigger=dict(type="tsumo", actor=0, pai="9m"),
                        action=dict(type="dahai", actor=0, pai="9m", tsumogiri=True))
        self.seq += 1
        self.rows.append(dict(kind=kind, epoch=self.epoch, seq=self.seq,
                              seen=seen, live=live, data=data))

    def poll(self, *, now):
        rows, self.rows = self.rows, []
        return rows

    def close(self):
        self.closed += 1


class Guard:
    def __init__(self):
        self.reset()

    def reset(self):
        self.last = None

    def desync(self):
        # This stub only tracks the stream cursor, which must survive desync.
        pass

    def feed(self, row, *, now):
        key = row["epoch"], row["seq"]
        if key == self.last:
            return dict(op="drop", allow=False, reason="duplicate")
        self.last = key
        if row["kind"] == "reset":
            return dict(op="reset", allow=False, reason="reset")
        return dict(op="apply", allow=row["live"], reason="ok")


class Tracker:
    """Only the two known draw checkpoints of the synthetic example."""
    def __init__(self, match_id, match_format):
        self.replay = Replay(match_id, 0, match_format)
        self.doc = example(match_format)
        self.rows = []

    def feed(self, row):
        event = row["data"]["event"]
        result = dict(prefix=None, snapshot=None, legal=None)
        if event["type"] in ("start_game", "end_game"):
            return result
        item = dict(event, seq=len(self.rows))
        if item != self.doc["rows"][len(self.rows)]:
            raise ValueError("desync")
        self.rows.append(item)
        p = result["prefix"] = self.replay.append(item)
        if len(self.rows) in (2, 10):
            _, state, result["legal"] = prepare(dict(self.doc, rows=self.rows))
            result["snapshot"] = Snapshot(p, state, Window("draw", frozenset()),
                                          ActionRules("manual", "strict", "off"),
                                          PassedWin.CLEAR, Events())
        return result


class Matcher:
    pending = False

    def reset(self):
        self.pending = False

    cancel = reset

    def feed(self, row, *, turn, now):
        if row["kind"] == "bot_reaction":
            self.pending = True
        if self.pending and turn:
            self.pending = False
            key = next(a.id for a in turn["legal"].actions if a.tsumogiri)
            return Reference(dict(decision_id=turn["prefix"].decision_id,
                                  action_id=key, ranked=[key]))


class Example:
    def __init__(self, fmt, *, tracker=Tracker, matcher=None, client=None):
        self.tail = Tail()
        self.client = client or MockCodex("normal")
        self.events = [dict(type="start_game", id=0)]
        for item in example(fmt)["rows"]:
            self.events.append({k: v for k, v in item.items() if k != "seq"})
        self.flow = Flow(tail=self.tail, guard=Guard(), tracker_factory=tracker,
                         matcher=matcher or Matcher(), client=self.client,
                         match_format=fmt, clock=lambda: self.client.now)

    def push(self, events, **options):
        for event in events:
            self.tail.append(event, **options)
        return self.flow.poll()

    def until(self, condition):
        limit = monotonic() + 4
        while monotonic() < limit:
            shown = self.flow.poll()
            if condition(shown):
                return shown
            sleep(.002)
        raise AssertionError("poll timeout")


if __name__ == "__main__":
    for fmt in FORMATS:
        demo = Example(fmt)
        try:
            demo.push(demo.events[:3])
            demo.client.now = .25
            demo.tail.append(seen=.25)
            result, = demo.until(bool)
            print(fmt, result.decision_id, result.source, result.action.kind,
                  result.elapsed_ms, "ms (simulated)")
        finally:
            demo.flow.close()
