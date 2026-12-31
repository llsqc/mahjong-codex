"""Paired synthetic benchmark. Run from the repository root with -m."""
from collections import defaultdict
from dataclasses import replace
import json

from benchmarks.quality import __main__ as bench
from benchmarks.quality.cases import cases
from src.domain import Answer, Tile
from src.mahjong.ukeire import for_discards


def fixtures():
    for case in cases():
        yield case
        if case.name == "press":
            yield replace(case, name="third",
                          state=dict(case.state, scores=[29000, 30000, 31000, 9000]))


def place(scores, seat, order=bench.ROOM.tie_order):
    return sorted(order, key=lambda i: -scores[i]).index(seat) + 1


def cautious(request):
    """Only the fixed mock's lead threshold changes, from 5000 to 1."""
    state = request.state
    if state.riichi[1] and state.scores[0] > max(state.scores[1:]):
        river = {Tile(t).base for t in state.discards[1]}
        for action in request.actions:
            if action.kind == "discard" and Tile(action.tile).base in river:
                key = f"defense.1.{action.id}"
                return Answer(dict(decision_id=request.decision_id, action_id=action.id,
                                   fact_ids=[key], reason=request.facts[key].text))
    return bench.simulate(request)


def measure(case, service):
    # Use the same enumerator, reference, verification and labels as TASK-064.
    def inject(request):
        nonlocal req, raw
        req = request
        raw = service(request)
        return raw

    req = raw = None
    row = bench.evaluate(case, inject)
    if row["status"] == "error" and row["stage"] != "simulate":
        raise RuntimeError(row["stage"])
    values = {}
    if row["legal"]:
        action = next(a for a in req.actions if a.id == raw.action_id)
        state = req.state
        values["adopt"] = int(action.id == req.akagi.action_id)
        values["consistent"] = int(bench.reason_ok(req, action, raw))
        if action.kind == "ron":
            before, after, *_ = row["projection"]
            values["rank_gain"] = before - after
        elif action.kind in ("discard", "riichi"):
            effect = for_discards(state, [action])[action.id]
            values.update(shanten=effect.shanten.minimum, ukeire=effect.total_unseen)
            threats = [i for i, flag in enumerate(state.riichi) if flag and i != state.self]
            if threats:
                values["risk"] = sum(
                    Tile(action.tile).base not in {Tile(t).base for t in state.discards[i]}
                    for i in threats)
            scores = list(state.scores)
            if action.kind == "riichi":
                scores[state.self] -= 1000
            values["rank_gain"] = place(state.scores, state.self) - place(scores, state.self)
    return row, values


def counts(rows):
    result = bench.summarize(rows)
    result["rejected"] = sum(r["status"] == "rejected" for r in rows)
    return result


def paired(pairs):
    n = len(pairs)
    if not n:
        return dict(n=0, baseline=None, candidate=None, delta=None, ties=0)
    a, b = map(sum, zip(*pairs))
    return dict(n=n, baseline=round(a/n, 6), candidate=round(b/n, 6),
                delta=round((b-a)/n, 6), ties=sum(x == y for x, y in pairs))


def summarize(group):
    result = {name: counts([pair[i][0] for pair in group])
              for i, name in enumerate(("baseline", "candidate"))}
    for key in ("shanten", "ukeire", "risk", "rank_gain", "adopt", "consistent"):
        result[key] = paired([(a[key], b[key]) for (_, a), (_, b) in group
                              if key in a and key in b])
    return result


def compare(candidate=cautious, baseline=bench.simulate, samples=None):
    groups = defaultdict(list)
    seen = set()
    for case in fixtures() if samples is None else samples:
        if case.decision_id in seen:
            raise ValueError("duplicate decision")
        seen.add(case.decision_id)
        state = case.state
        fmt = state["match_format"]
        rank = place(state["scores"], state["self"])
        pair = measure(case, baseline), measure(case, candidate)
        for name in ("all", fmt, f"{fmt}/{rank}"):
            groups[name].append(pair)
    return {name: summarize(group) for name, group in sorted(groups.items())}


if __name__ == "__main__":
    print(json.dumps(compare(), sort_keys=True, indent=2))
