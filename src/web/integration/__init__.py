"""Read-only web verification with the local simulated decision client."""
from collections import Counter
from time import monotonic, time_ns

from src.decision.pipeline import MockCodex
from src.web.flow import Flow
from src.web.guard import Guard
from src.web.match import Matcher
from src.web.state import Tracker
from src.web.tail import Tail


class CountingTail(Tail):
    """Pass rows through unchanged. Keep only aggregate visibility statistics."""

    def __init__(self, path):
        super().__init__(path)
        self.counts = Counter()
        self._viewer = None

    def poll(self, *, now):
        rows = super().poll(now=now)
        wall = time_ns() // 1_000_000
        for row in rows:
            if row["kind"] == "reset":
                self._viewer = None
            elif row["kind"] == "mjai_event":
                event = row["data"]["event"]
                if event["type"] == "start_game":
                    self._viewer = event["id"]
                elif event["type"] == "end_game":
                    self._viewer = None
                elif (row["live"] and event["type"] == "tsumo"
                      and event["actor"] == self._viewer):
                    self.counts["own_draw_rows"] += 1
            if row["kind"] == "reset":
                self.counts["reset"] += 1
            elif row["live"]:
                self.counts[row["kind"]] += 1
                delta = wall - row["data"]["ts_ms"]
                if delta < 0:
                    self.counts["clock_skew"] += 1
                else:
                    self.counts["samples"] += 1
                    self.counts["sum_ms"] += delta
                    self.counts["max_ms"] = max(delta, self.counts["max_ms"])
            else:
                self.counts["history"] += 1
        return rows


def assemble(path, match_format, clock=monotonic):
    client = MockCodex("normal")
    tail = CountingTail(path)
    try:
        flow = Flow(tail=tail, guard=Guard(), tracker_factory=Tracker,
                    matcher=Matcher(), client=client, match_format=match_format,
                    clock=clock)
    except Exception:
        tail.close()
        raise
    return flow, tail, client
