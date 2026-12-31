"""Offline timing model only. All times are integer virtual milliseconds."""
from dataclasses import dataclass

COLD = ("initialize", "isolation")
CHECKS = ("auth", "quota")
TURN = ("thread", "inference", "verify")
FORMATS = ("east_only", "hanchan")


def _ms(value):
    if type(value) is not int or value < 0:
        raise ValueError("expected nonnegative milliseconds")
    return value


class Clock:
    def __init__(self):
        self._now = 0

    @property
    def now(self):
        return self._now

    def advance(self, ms):
        self._now += _ms(ms)


@dataclass(frozen=True)
class Step:
    ms: int
    code: str = "ok"

    def __post_init__(self):
        _ms(self.ms)
        if self.code not in ("ok", "disconnected", "unknown_quota", "quota_exhausted",
                             "requires_chatgpt_pro", "unsafe_thread", "mcp_enabled"):
            raise ValueError("unknown simulation code")


class Script:
    """Each stage consumes exactly one scripted reply. Missing steps fail loudly."""
    def __init__(self, **steps):
        self._steps = {name: iter(values) for name, values in steps.items()}
        self.calls = []
        self.closed = 0
        self._threads = 0
        self._seen = set()
        self._sent = set()

    def take(self, stage):
        self.calls.append(stage)
        return next(self._steps[stage])

    def claim(self, mode, decision):
        # Persist across replacement sessions within this experiment.
        if decision in self._seen:
            return "duplicate_or_stale"
        self._seen.add(decision)
        if mode in self._sent:
            return "budget_exhausted"
        return "ok"

    def new_thread(self):
        self._threads += 1
        return self._threads

    def reserve(self, mode):
        self._sent.add(mode)


@dataclass(frozen=True)
class Trace:
    code: str
    warm: bool
    sent: bool
    thread: int | None
    elapsed_ms: int
    stages: tuple[tuple[str, int], ...]


class Simulation:
    """Sequential experiment. Reuse transport only, never a thread or preflight."""
    def __init__(self, service: Script, clock: Clock):
        self.service = service
        self.clock = clock
        self._ready = False
        self._closed = False

    def _drop(self):
        if self._ready:
            self.service.closed += 1
            self._ready = False

    def close(self):
        self._drop()
        self._closed = True

    def warmup(self, *, deadline, cancel_at=None):
        return self._run(None, None, None, _ms(deadline), cancel_at)

    def decide(self, mode, decision, *, started, reference, deadline=None, cancel_at=None):
        """Reference is (decision id, delay from start) or None. Deadline is absolute."""
        if mode not in FORMATS or not isinstance(decision, str) or not decision.strip():
            raise ValueError("invalid synthetic decision")
        if _ms(started) > self.clock.now:
            raise ValueError("future start")
        cutoff = started + 4500
        if deadline is not None:
            cutoff = min(cutoff, _ms(deadline) - 1500)
        wait = None
        if reference is not None and reference[0] == decision:
            wait = max(0, started + _ms(reference[1]) - self.clock.now)
        return self._run(mode, decision, wait, cutoff, cancel_at, started)

    def _run(self, mode, decision, wait, cutoff, cancel_at, started=None):
        clock = self.clock
        start = clock.now if started is None else started
        limit, stop = cutoff, "timeout"
        if cancel_at is not None and _ms(cancel_at) <= limit:
            limit, stop = cancel_at, "cancelled"
        warm = self._ready
        sent = False
        thread = None
        stages = []

        def finish(code):
            return Trace(code, warm, sent, thread, clock.now - start, tuple(stages))

        if self._closed:
            return finish("closed")
        if mode is not None:
            code = self.service.claim(mode, decision)
            if code != "ok":
                return finish(code)
        if clock.now >= limit:
            return finish(stop)
        if mode is not None and wait is None:
            return finish("missing_reference")

        plan = ("reference",) if mode else ()
        plan += (() if warm else COLD) + CHECKS
        if not warm:
            plan += ("model",)
        if mode:
            plan += TURN
        for stage in plan:
            if stage == "initialize":
                self._ready = True
            if stage == "inference":
                # Charge even if the simulated reply is lost or cancelled.
                self.service.reserve(mode)
                sent = True
            step = Step(wait) if stage == "reference" else self.service.take(stage)
            duration = min(step.ms, limit - clock.now)
            clock.advance(duration)
            stages.append((stage, duration))
            code = stop if clock.now >= limit else step.code
            if code != "ok":
                if stage != "reference":
                    self._drop()
                return finish(code)
            if stage == "thread":
                thread = self.service.new_thread()
        return finish("ok")
