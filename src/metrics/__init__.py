"""Offline metrics. Submit one final observation per ground-truth opportunity."""

from hashlib import sha256
from statistics import median

from src.domain import Answer, Request

CLIENTS = ("steam", "web")
FORMATS = ("east_only", "hanchan", "unknown")
DURATIONS = ("detect", "capture", "recognize", "state", "local", "akagi",
             "cloud", "validate", "render")
STAGES = DURATIONS + ("first_legal", "complete")
ERRORS = ("unavailable", "unsupported", "invalid", "timeout", "cancelled",
          "recognition", "wrong_hand", "refusal", "quota", "offline", "other")
FLAGS = ("missed", "failed", "success", "cloud_success", "fallback_success",
         "fallback", "missing_reference", "error", "timeout", "cloud_timeout",
         "illegal_result", "expired_result", "illegal_display", "expired_display")


def _require(condition):
    if not condition:
        raise ValueError("invalid_metrics_input")


def _choice(value, allowed):
    _require(type(value) is str and value in allowed)
    return value


def _nonnegative(value):
    _require(type(value) is int and 0 <= value < 2**63)
    return value


def _latency(values):
    values.sort()
    n = len(values)
    return {"n": n, "median_ms": median(values) if n else None,
            "p95_ms": values[(95 * n - 1) // 100] if n else None}


def _summary(rows):
    n = len(rows)
    counts = {key: sum(row[key] for row in rows) for key in FLAGS}
    rates = {key: count / n if n else None for key, count in counts.items()}
    pairs = [row["agrees"] for row in rows if row["agrees"] is not None]
    counts.update(comparable=len(pairs), agreement=sum(pairs),
                  disagreement=len(pairs) - sum(pairs))
    for key in ("agreement", "disagreement"):
        rates[key] = counts[key] / len(pairs) if pairs else None
    return {"opportunities": n, "counts": counts, "rates": rates,
            "latency": {stage: _latency([r["ms"][stage] for r in rows if stage in r["ms"]])
                        for stage in STAGES}}


class Metrics:
    """One build and evidence stream per ledger. Times are monotonic integer ms."""

    def __init__(self, version, stream):
        self._version = _nonnegative(version)
        self._stream = _choice(stream, ("mjai", "frames", "live", "offline"))
        self._rows = {}

    def record(self, decision_id, client, match_format, *, detected, request=None,
               answer=None, stages=None, source="none", first_ms=None, complete_ms=None,
               deadline_ms=None, legal=False, reason_valid=False, stale=False,
               illegal_result=False, expired_result=False, error=None,
               fallback_reason=None, **_ignored):
        """Record a closed opportunity. Return False for an identical projected retry.

        first_ms, complete_ms and deadline_ms are offsets from first visibility.
        legal and reason_valid must come from independent local checks.
        stale refers to a displayed result, expired_result can be a discarded reply.
        """
        _choice(client, CLIENTS)
        _choice(match_format, FORMATS)
        _choice(source, ("none", "cloud", "fallback"))
        _require(type(decision_id) is str)
        parts = decision_id.split("/")
        _require(len(parts) == 3 and all(p.strip() for p in parts)
                 and parts[-1].isascii() and parts[-1].isdigit())
        token = sha256(decision_id.encode()).hexdigest()
        _require(all(type(x) is bool for x in (detected, legal, reason_valid, stale,
                                               illegal_result, expired_result)))
        if error is not None:
            _choice(error, ERRORS)
        if fallback_reason is not None:
            _choice(fallback_reason, ERRORS + ("short_time", "missing_reference"))
        shown = source != "none"
        fallback = fallback_reason is not None
        _require(shown == (first_ms is not None))
        _require(not shown or (detected and fallback == (source == "fallback")))
        _require(shown or not (legal or reason_valid or stale or complete_ms is not None))
        _require(detected or (not fallback and request is None and answer is None))
        _require(not reason_valid or complete_ms is not None)
        for value in (first_ms, complete_ms, deadline_ms):
            if value is not None:
                _nonnegative(value)
        _require(complete_ms is None or first_ms <= complete_ms)
        if stages is None:
            stages = {}
        _require(type(stages) is dict)
        ms = {k: _nonnegative(v) for k, v in stages.items()
              if type(k) is str and k in DURATIONS}

        reference = cloud = None
        valid_answer = False
        if request is not None:
            _require(isinstance(request, Request) and request.decision_id == decision_id
                     and request.state.match_format == match_format)
            actions = {a.id: a.signature() for a in request.actions}
            reference = actions[request.akagi.action_id]
        if answer is not None:
            _require(isinstance(answer, Answer) and request is not None)
            try:
                request.validate_answer(answer)
            except ValueError:
                if answer.decision_id != decision_id:
                    expired_result = True
                elif answer.action_id not in actions:
                    illegal_result = True
            else:
                valid_answer = True
                cloud = actions[answer.action_id]

        # A discarded cloud error must not invalidate a verified fallback.
        is_cloud = source == "cloud"
        wrong_hand = error in ("wrong_hand", "recognition")
        illegal_display = shown and (not legal or (is_cloud and illegal_result))
        last_ms = complete_ms if complete_ms is not None else first_ms
        past_deadline = shown and deadline_ms is not None and last_ms >= deadline_ms
        expired_display = shown and (stale or (is_cloud and expired_result) or past_deadline)
        timeout = error == "timeout" or past_deadline or (shown and last_ms > 5000)
        usable = (shown and not illegal_display and not expired_display and not wrong_hand
                  and (not is_cloud or valid_answer))
        if shown and not illegal_display and not wrong_hand:
            ms["first_legal"] = first_ms
        if complete_ms is not None:
            ms["complete"] = complete_ms
        success = usable and reason_valid and not timeout and error is None
        invalid_answer = (answer is not None or is_cloud) and not valid_answer
        illegal_result = illegal_result or illegal_display
        expired_result = expired_result or expired_display
        has_error = (error is not None or invalid_answer or illegal_result or expired_result
                     or (shown and not reason_valid) or fallback_reason in ERRORS or timeout)
        row = dict(decision_id=token, client=client, match_format=match_format,
                   source=source, ms=ms, first_ms=first_ms, deadline_ms=deadline_ms,
                   reason_valid=reason_valid, error_code=error, fallback_reason=fallback_reason,
                   akagi_action=reference, cloud_action=cloud,
                   agrees=reference == cloud if usable and is_cloud else None,
                   missed=not detected, failed=not success, success=success,
                   cloud_success=success and is_cloud, fallback_success=success and fallback,
                   fallback=fallback, missing_reference=request is None,
                   error=has_error,
                   timeout=timeout, cloud_timeout=fallback_reason == "timeout",
                   illegal_result=illegal_result, expired_result=expired_result,
                   illegal_display=illegal_display, expired_display=expired_display)
        if token in self._rows:
            if self._rows[token] != row:
                raise ValueError("conflicting_decision")
            return False
        self._rows[token] = row
        return True

    def report(self):
        rows = [dict(row, ms=row["ms"].copy()) for row in self._rows.values()]
        groups = {}
        for client in CLIENTS:
            groups[client] = {}
            for fmt in FORMATS:
                subset = [r for r in rows if r["client"] == client and r["match_format"] == fmt]
                groups[client][fmt] = _summary(subset)
        return {"version": self._version, "stream": self._stream, "groups": groups,
                "overall": _summary(rows), "decisions": rows}
