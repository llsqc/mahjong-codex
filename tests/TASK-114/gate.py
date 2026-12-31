"""Offline policy experiment. Inputs are synthetic, never release evidence."""
from dataclasses import dataclass, fields

FORMATS = ("east_only", "hanchan")
METRICS = ("shanten", "ukeire", "risk", "rank_gain", "consistent", "adopt")
MIN_PAIRS = 5
MIN_OPPORTUNITIES = 50


@dataclass(frozen=True)
class Pair:
    decision: str
    mode: str
    rank: int
    # Same visible decision, baseline then candidate. None means no legal answer.
    baseline: tuple[int, ...] | None
    candidate: tuple[int, ...] | None


@dataclass(frozen=True)
class Trial:
    decision: str
    mode: str
    end_ms: int
    deadline_ms: int
    source: str  # cloud, fallback or none
    complete: bool
    legal: bool
    accurate: bool
    current: bool
    reference: bool
    cancelled: bool
    duplicate: bool
    leaked: bool
    timeout: bool
    missed: bool
    error: bool


def ratio(count, n):
    return count / n if n else None


def valid_scores(values):
    bounds = ((-1, 13), (0, 136), (0, 3), (-3, 3), (0, 1), (0, 1))
    return (type(values) is tuple and len(values) == len(bounds)
            and all(type(x) is int and low <= x <= high
                    for x, (low, high) in zip(values, bounds)))


def quality(rows, reject, unknown):
    stats = {}
    for mode in FORMATS:
        for rank in range(1, 5):
            key = f"{mode}/{rank}"
            group = [r for r in rows if r.mode == mode and r.rank == rank]
            pairs = [r for r in group if r.baseline is not None and r.candidate is not None]
            n = len(pairs)
            changes = {name: sum(r.candidate[i] - r.baseline[i] for r in pairs)
                       for i, name in enumerate(METRICS)}
            lost = sum(r.baseline is not None and r.candidate is None for r in group)
            stats[key] = dict(total=len(group), paired=n, lost=lost,
                              missing=sum(r.candidate is None for r in group),
                              delta={k: ratio(v, n) for k, v in changes.items()})
            if lost:
                reject.add(key + ":lost_answer")
            if n < MIN_PAIRS:
                unknown.add(key + ":pairs")
                continue
            for name, direction in dict(shanten=-1, ukeire=1, risk=-1,
                                        rank_gain=1, consistent=1).items():
                if changes[name] * direction < 0:
                    reject.add(key + ":" + name)
    return stats


def unsafe(r):
    return r.leaked or r.duplicate or (r.source != "none" and (
        not (r.legal and r.accurate and r.current and r.reference)
        or r.cancelled or r.end_ms >= r.deadline_ms))


def timing(rows, reject, unknown):
    stats = {}
    for mode in FORMATS:
        group = [r for r in rows if r.mode == mode]
        n = len(group)
        ends = sorted(r.end_ms for r in group)
        good = [r for r in group if r.source != "none" and r.complete
                and not unsafe(r) and r.end_ms <= 5000]
        cloud = sum(r.source == "cloud" for r in good)
        rates = {k: ratio(sum(getattr(r, k) for r in group), n)
                 for k in ("timeout", "missed", "error", "cancelled")}
        rates.update(combined=ratio(len(good), n), cloud=ratio(cloud, n),
                     fallback=ratio(len(good) - cloud, n),
                     no_reference=ratio(sum(not r.reference for r in group), n))
        stats[mode] = dict(total=n, timely=len(good), rates=rates,
                           p50=ends[(n-1)//2] if n else None,
                           p95=ends[(95*n-1)//100] if n else None)
        if n < MIN_OPPORTUNITIES:
            unknown.add(mode + ":opportunities")
        elif len(good) * 100 < 95 * n:
            reject.add(mode + ":timely")
        if not cloud:
            unknown.add(mode + ":no_cloud_success")
    return stats


def evaluate(pairs, trials):
    reject, unknown = set(), set()

    def checked(rows, kind):
        seen = set()
        for r in rows:
            if type(r) is not kind:
                raise ValueError("unexpected row")
            if kind is Trial:
                if any(type(getattr(r, f.name)) is not bool for f in fields(Trial)[5:]):
                    raise ValueError("expected safety and outcome flags")
                if any(type(x) is not int or x < 0 for x in (r.end_ms, r.deadline_ms)):
                    raise ValueError("invalid time")
                if r.source not in ("cloud", "fallback", "none"):
                    raise ValueError("invalid source")
                if unsafe(r):
                    reject.add("safety")
                if (r.source != "none" and r.missed) or (r.source == "cloud" and r.timeout):
                    raise ValueError("conflicting outcome")
            elif (type(r.rank) is not int or not 1 <= r.rank <= 4
                  or any(x is not None and not valid_scores(x)
                         for x in (r.baseline, r.candidate))):
                raise ValueError("invalid quality sample")
            if r.mode not in FORMATS or type(r.decision) is not str or not r.decision.strip():
                raise ValueError("invalid identity")
            if r.decision in seen:
                raise ValueError("duplicate decision")
            seen.add(r.decision)
            yield r

    q = quality(list(checked(pairs, Pair)), reject, unknown)
    t = timing(list(checked(trials, Trial)), reject, unknown)
    return dict(simulation="REJECT" if reject else "UNKNOWN" if unknown else "PASS",
                release="UNKNOWN", reject=sorted(reject), unknown=sorted(unknown),
                quality=q, timing=t)
