"""Single background worker for one decision stream. No implicit startup."""
from collections import OrderedDict
from dataclasses import dataclass, replace
from math import isfinite
from threading import Condition, Event, Thread
from time import monotonic

from src.domain import Action, State
from src.mahjong.lookahead import Result, search


@dataclass(frozen=True, slots=True)
class Update:
    version: int
    result: Result
    elapsed_ms: float
    cache_hit: bool = False


@dataclass(frozen=True, slots=True)
class _Job:
    version: int
    hand: tuple[str, str]
    state: State
    actions: tuple[Action, ...]
    reds: tuple[int, ...] | None
    start: float
    deadline: float
    probes: int
    stop: Event


class SearchPool:
    """Submit trusted candidates highest priority first. Versions must increase
    across all hands. poll returns None for obsolete versions. Only complete
    results cover all requested discard/riichi actions. Close after use.
    """

    def __init__(self, capacity=4, *, clock=monotonic):
        if type(capacity) is not int or capacity < 0:
            raise ValueError("capacity")
        self._capacity = capacity
        self._clock = clock
        self._cache = OrderedDict()
        self._condition = Condition()
        self._closed = False
        self._current = self._pending = self._update = None
        self._worker = Thread(target=self._run, name="mahjong-search", daemon=True)
        self._worker.start()

    def submit(self, version: int, match_id: str, hand_id: str, state: State,
               actions, *, time_ms: float, max_probes: int, reds=None):
        start = self._clock()
        if type(version) is not int or version < 0:
            raise ValueError("version")
        if not all(isinstance(x, str) and x for x in (match_id, hand_id)):
            raise ValueError("hand")
        if type(time_ms) not in (int, float) or not isfinite(time_ms) or time_ms < 0:
            raise ValueError("time_ms")
        if type(max_probes) is not int or max_probes < 0:
            raise ValueError("max_probes")
        actions = tuple(actions)
        if not isinstance(state, State) or not all(isinstance(a, Action) for a in actions):
            raise ValueError("snapshot")
        if reds is not None:
            reds = tuple(reds)
            if len(reds) != 3 or any(type(n) is not int or not 0 <= n <= 4 for n in reds):
                raise ValueError("red_quota")
        job = _Job(version, (match_id, hand_id), state, actions, reds, start,
                   start + time_ms / 1000, max_probes, Event())
        remaining = getattr(state, "remaining", None)
        horizon = 2 if remaining is None else min(2, remaining // 4)
        with self._condition:
            if self._closed:
                raise RuntimeError("closed")
            if self._current:
                if version <= self._current.version:
                    raise ValueError("stale_version")
                self._current.stop.set()
                if job.hand != self._current.hand:
                    self._cache.clear()
            self._current = job
            status = "running" if max_probes and time_ms else "budget"
            self._update = Update(version, Result(status, 0, horizon, ()), 0)
            self._pending = job if status == "running" else None
            self._condition.notify()

    def poll(self, version: int) -> Update | None:
        with self._condition:
            if self._update and self._update.version == version:
                return self._update
            return None

    def cancel(self, version: int) -> bool:
        with self._condition:
            update = self._update
            if not update or update.version != version or update.result.status != "running":
                return False
            self._current.stop.set()
            self._pending = None
            self._update = Update(version, replace(update.result, status="cancelled"),
                                  (self._clock() - self._current.start) * 1000)
            return True

    def close(self):
        with self._condition:
            self._closed = True
            if self._current:
                self._current.stop.set()
            self._current = self._pending = self._update = None
            self._cache.clear()
            self._condition.notify()
        self._worker.join()

    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.close()

    def _run(self):
        while True:
            with self._condition:
                self._condition.wait_for(lambda: self._closed or self._pending is not None)
                if self._closed:
                    return
                job, self._pending = self._pending, None
            try:
                self._evaluate(job)
            except Exception as error:
                # Never publish exception text or reuse a failed prefix.
                status = "invalid" if isinstance(error, ValueError) else "unavailable"
                with self._condition:
                    if not job.stop.is_set():
                        result = replace(self._update.result, status=status, projections=())
                        self._update = Update(job.version, result, (self._clock() - job.start) * 1000)
            finally:
                del job

    def _evaluate(self, job):
        key = (job.hand, job.state.to_json(), job.reds,
               tuple(sorted(a.to_json() for a in job.actions)))
        with self._condition:
            if job.stop.is_set():
                return
            cached = self._cache.get(key)

        def publish(result, hit=False):
            with self._condition:
                if job.stop.is_set():
                    return
                now = self._clock()
                if now >= job.deadline and result.status in ("running", "complete"):
                    result = replace(self._update.result, status="timeout", probes=result.probes)
                    job.stop.set()
                    hit = False
                if result.complete and self._capacity:
                    self._cache[key] = result
                    self._cache.move_to_end(key)
                    if len(self._cache) > self._capacity:
                        self._cache.popitem(last=False)
                self._update = Update(job.version, result, (now - job.start) * 1000, hit)

        if cached is not None:
            by_id = {p.action_id: p for p in cached.projections}
            ordered = tuple(by_id[a.id] for a in job.actions if a.id in by_id)
            publish(replace(cached, probes=0, projections=ordered), True)
        else:
            publish(search(job.state, job.actions, max_probes=job.probes, reds=job.reds,
                           deadline=job.deadline, cancelled=job.stop.is_set,
                           clock=self._clock, on_progress=publish))
