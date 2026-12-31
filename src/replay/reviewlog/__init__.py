"""Single ordered offline stream. Only export() performs I/O."""
import json
import re
from copy import deepcopy
from pathlib import Path
from threading import Event

from src.decision import Decision
from src.domain import Action, Answer, Reference, State
from src.domain.core import check, integer
from src.domain.decision import index_actions


_CODES = ("timeout", "missing_reference", "short_time", "invalid", "cancelled",
          "unsupported", "unavailable")


def _move(signature):
    kind, target, tile, drawn, consumed = signature
    return dict(kind=kind, target=target, tile=tile, tsumogiri=drawn,
                consumed=list(consumed))


def _different(left, right):
    return None if left is None or right is None else left != right


def _rate(rows, name):
    known = [r[name] for r in rows if r[name] is not None]
    count = sum(known)
    return dict(count=count, denominator=len(known),
                rate=count / len(known) if known else None)


class ReviewLog:
    """Open projected checkpoints in replay order. A new checkpoint seals the last."""

    def __init__(self):
        self._rows = []
        self._late_signals = {}
        self._hands = {}
        self._matches = {}
        self._current = None

    def begin(self, decision_id: str, state: State, legal, *, cutoff_ms=None):
        """legal is the independent complete enumeration or None for an incomplete snapshot."""
        check(type(decision_id) is str and
              re.fullmatch(r"[^/]+/[^/]+/[0-9]+", decision_id), "decision")
        match, hand, seq = decision_id.split("/")
        check(match.strip() and hand.strip() and type(state) is State, "checkpoint")
        if cutoff_ms is not None:
            integer(cutoff_ms, 0)
        actions = tuple(legal) if legal is not None else ()
        check(all(type(a) is Action for a in actions), "legal")
        index = index_actions(state, actions) if legal is not None else {}
        key = match, hand
        if decision_id == self._current:
            check(index == self._index and cutoff_ms == self._cutoff
                  and state.match_format == self._row["match_format"], "conflict")
            return
        if key in self._hands:
            check(key == self._hand and int(seq) > self._seq, "stale")
        if match in self._matches:
            check(match == self._hand[0], "retired_match")

        self._current, self._hand, self._seq = decision_id, key, int(seq)
        self._index, self._cutoff = index, cutoff_ms
        mid = self._matches.setdefault(match, len(self._matches) + 1)
        hid = self._hands.setdefault(key, len(self._hands) + 1)
        self._row = dict(decision_id=f"m{mid}/h{hid}/d{len(self._rows)+1}",
                         match_format=state.match_format)
        self._rows.append(self._row)

    def _require(self, decision_id):
        check(self._current is not None and decision_id == self._current, "stale")

    def _put(self, **values):
        # Reject a conflicting duplicate before changing any field.
        for key, value in values.items():
            check(key not in self._row or self._row[key] == value, "conflict")
        merged = self._row | values
        source = merged.get("source")
        if source == "fallback" and "akagi" in merged:
            check(merged["akagi"] == merged["displayed"], "fallback_action")
        if source == "cloud":
            check(self._cutoff is None or merged["elapsed_ms"] < self._cutoff, "expired")
            if "codex" in merged and merged["returned_ms"] <= merged["elapsed_ms"]:
                check(merged["codex"] == merged["displayed"], "changed_action")
        self._row.update(values)

    def _lookup(self, aid):
        check(aid in self._index, "illegal")
        return _move(self._index[aid])

    def _action(self, action):
        check(type(action) is Action and self._index.get(action.id) == action.signature(),
              "action")
        return self._lookup(action.id)

    def reference(self, ref: Reference):
        check(type(ref) is Reference, "reference")
        self._require(ref.decision_id)
        check(set(ref.ranked) <= self._index.keys(), "ranked")
        self._put(akagi=self._lookup(ref.action_id))

    def returned(self, answer: Answer, elapsed_ms: int, *, before_terminal=False):
        """Observe a validated original answer, never a reconstructed one."""
        check(type(answer) is Answer, "answer")
        self._require(answer.decision_id)
        integer(elapsed_ms, 0)
        move = self._lookup(answer.action_id)
        if self._cutoff is not None and elapsed_ms >= self._cutoff:
            self.late(answer.decision_id)
            return
        check(type(before_terminal) is bool, "order")
        self._put(codex=move, returned_ms=elapsed_ms, _before=before_terminal)

    def late_signal(self, decision_id):
        """Bind a one-way late flag before sealing. Workers never access rows."""
        self._require(decision_id)
        return self._late_signals.setdefault(len(self._rows) - 1, Event())

    def late(self, decision_id):
        self._require(decision_id)
        self._put(late=True)

    def finish(self, result: Decision, *, corrected=None, reference_timeout=False):
        """Observed terminal delivery or explicit none/cancellation."""
        check(type(result) is Decision, "terminal")
        self._require(result.decision_id)
        source = result.source
        check(type(source) is str and source in ("cloud", "fallback", "none"), "source")
        check((result.action is None) == (source == "none"), "display")
        check(corrected is None or (type(corrected) is bool and source == "cloud"),
              "correction")
        code = result.fallback_reason
        check(code is None or type(code) is str, "code")
        check(code != "cancelled" or source == "none", "cancel")
        check(source != "cloud" or code is None, "cloud")
        values = dict(source=source, elapsed_ms=integer(result.elapsed_ms, 0),
                      displayed=self._action(result.action) if result.action else None,
                      code=code if type(code) is str and code in _CODES else None)
        if reference_timeout:
            check(code == "missing_reference", "reference_timeout")
            values["_reference_timeout"] = True
        if corrected is not None:
            values["corrected"] = corrected
        if result.reference is not None:
            values["akagi"] = self._action(result.reference)
        self._put(**values)

    def played(self, decision_id, action: Action):
        self._require(decision_id)
        # A replay action may have its own ID. Match its entire v1 signature.
        check(type(action) is Action and action.signature() in self._index.values(), "player")
        self._put(player=_move(action.signature()))

    @staticmethod
    def _project(raw):
        row = deepcopy(raw)
        for key in ("akagi", "codex", "returned_ms", "displayed", "source",
                    "code", "elapsed_ms", "corrected", "player", "late"):
            row.setdefault(key, None)
        before = row.pop("_before", False)
        source = row["source"]
        if (row["returned_ms"] is not None and row["elapsed_ms"] is not None
                and (row["returned_ms"] > row["elapsed_ms"]
                     or (row["returned_ms"] == row["elapsed_ms"]
                         and source != "cloud" and not before))):
            row.update(codex=None, returned_ms=None, late=True)
        row["fallback"] = None if source is None else source == "fallback"
        row["timeout"] = (row["code"] == "timeout" if row["code"] is not None
                          else False if source == "cloud" else None)
        if row.pop("_reference_timeout", False):
            row["timeout"] = True
        row["cancelled"] = (row["code"] == "cancelled" if row["code"] is not None
                            else False if source in ("cloud", "fallback") else None)
        row["disagree"] = (_different(row["akagi"], row["codex"])
                           if source == "cloud" else None)
        row["agree"] = None if row["disagree"] is None else not row["disagree"]
        row["player_changed"] = _different(row["displayed"], row["player"])
        return row

    def report(self):
        rows = [self._project(row) for row in self._rows]
        for index, signal in self._late_signals.items():
            if signal.is_set():
                rows[index]["late"] = True
        rates = {k: _rate(rows, k) for k in ("agree", "disagree", "player_changed",
                                             "corrected", "fallback", "timeout", "cancelled")}
        return dict(schema_version=1, total=len(rows), rates=rates,
                    late_count=sum(r["late"] is True for r in rows),
                    missing_codex=sum(r["codex"] is None for r in rows), turns=rows)

    def export(self, path):
        """Create a new local JSON file only on explicit request."""
        path = Path(path)
        check(not str(path).startswith(("//", "\\\\")), "local")
        path = path.resolve()
        check(not str(path).startswith(("//", "\\\\")) and path.suffix == ".json", "local")
        with path.open("x", encoding="utf8") as stream:
            json.dump(self.report(), stream, ensure_ascii=False, allow_nan=False, indent=2)
