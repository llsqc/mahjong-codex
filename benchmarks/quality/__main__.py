"""Run from the repository root with python -B -m benchmarks.quality."""
import json
from collections import Counter
from dataclasses import asdict

from src.decision.facts import collect
from src.decision.verify import verify
from src.domain import Answer, Request, State, Tile
from src.mahjong.actions import ActionRules, Window, enumerate_actions, PassedWin
from src.mahjong.rank import settle
from src.mahjong.scoring import Events, has_yaku, score
from src.mahjong.ukeire import for_discards
from src.rules.match import Rules

from .cases import cases, REASONS


ROOM = Rules(30000, 4, "negative", True, "tenpai", True, True, True,
             True, True, "leader", (0, 1, 2, 3))
RULES = ActionRules("quality", "strict", "off")


def legal_actions(state, payer):
    window = (Window("draw", frozenset({"riichi"})) if payer is None else
              Window("discard", frozenset({"ron", "pass"}), payer, "8s"))
    return enumerate_actions(state, window, RULES, passed=PassedWin.CLEAR,
                             eligible=lambda s, w, a: has_yaku(s, a)).require_complete()


def simulate(req):
    """Fixed greedy mock. Only receives the v1 request, never a Case."""
    s = req.state
    win = next((a for a in req.actions if a.kind == "ron"), None)
    if win:
        choice, prefix = win, "score"
    else:
        efficiency = for_discards(s, req.actions)
        threat = next((i for i, flag in enumerate(s.riichi) if flag), None)
        safe = [a for a in req.actions if a.kind == "discard" and threat is not None
                and Tile(a.tile).base in {Tile(t).base for t in s.discards[threat]}]
        if safe and s.scores[0] >= max(s.scores[1:]) + 5000:
            choice, prefix = safe[0], f"defense.{threat}"
        else:
            def key(a):
                value = efficiency[a.id]
                return value.shanten.minimum, -value.total_unseen, a.kind != "riichi", a.id

            choice, prefix = min(req.actions, key=key), "ukeire"
    citation = f"{prefix}.{choice.id}"
    return Answer(dict(decision_id=req.decision_id, action_id=choice.id,
                       fact_ids=[citation], reason=req.facts[citation].text))


def hard_options(case):
    # Independent full signatures for these closed, unlocked hands only.
    if case.payer is not None:
        return [dict(kind="ron", target=case.payer, tile="8s"), dict(kind="pass")]
    return [dict(kind="discard", tile=t, tsumogiri=t == "9m")
            for t in sorted(set(case.state["hand"]))] + [
                dict(kind="riichi", tile="9m", tsumogiri=True)]


def signature(action):
    return {k: v for k, v in action.to_dict().items() if k != "id"}


def reason_ok(req, action, answer):
    # Judge the delivered move, even when it misses the strategy target.
    if action.kind == "ron":
        label, prefix, actor = "income1300", "score", 0
    elif action.kind in ("riichi", "discard") and action.tile == "9m":
        label, prefix, actor = "wait8", "ukeire", 0
    elif action.kind == "discard" and action.tile in ("6s", "0m"):
        if not req.state.riichi[1] or Tile(action.tile).base not in req.state.discards[1]:
            return False
        label = "safe6" if action.tile == "6s" else "safeRed"
        prefix, actor = "defense.1", 1
    else:
        return False
    key = f"{prefix}.{action.id}"
    fact = req.facts.get(key)
    return bool(fact and answer.fact_ids == (key,) and fact.actor == actor
                and fact.precision == "exact" and fact.action_id == action.id
                and answer.reason == fact.text == REASONS[label])


def evaluate(case, service=simulate):
    options = hard_options(case)
    row = dict(id=case.decision_id, group=case.group, input=case.state, payer=case.payer,
               outage=case.outage, allowed=case.allowed, expected_projection=case.projection,
               evidence=case.reason, hard_options=options, legal=False, goal=False,
               accurate=False, missing=True, status="missing")
    stage = "enumerate"
    try:
        state = State(case.state)
        actions = legal_actions(state, case.payer)
        row["actions"] = [a.to_dict() for a in actions]
        actual = [signature(a) for a in actions]
        row["complete"] = len(actual) == len(options) and all(o in actual for o in options)
        stage = "request"
        first = actions[0].id
        req = Request(dict(schema_version=1, decision_id=case.decision_id, mode="deep",
                           state=case.state, actions=row["actions"],
                           facts=collect(state, actions, (), Events()),
                           akagi=dict(decision_id=case.decision_id, action_id=first,
                                      ranked=[first])))
        req.validate_complete(actions)
        stage = "simulate"
        raw = None if case.outage else service(req)
        if raw is None:
            return row
        row["raw"] = raw.to_dict()
        stage = "verify"
        answer = verify(req, raw)
        if answer is None:
            return dict(row, status="rejected")
        req.validate_answer(answer)
        action = next(a for a in actions if a.id == answer.action_id)
        move = action.kind
        if move in ("discard", "riichi"):
            move += ":" + action.tile
        row.update(missing=False, delivered=answer.to_dict(), move=move,
                   legal=signature(action) in options, status="delivered")
        stage = "reason"
        row["accurate"] = row["legal"] and reason_ok(req, action, answer)
        stage = "settle"
        if case.payer is not None:
            ron = next(a for a in actions if a.kind == "ron")
            p = settle(state, ROOM, ron, score(state, ron))
            row["projection"] = (p.before, p.after, p.transition.action, p.transition.scores)
        row["goal"] = (row["legal"] and move in case.allowed
                       and row.get("projection") == case.projection)
    except Exception as exc:
        # Keep the opportunity, without logging arbitrary exception payloads.
        row.update(status="error", stage=stage, error=type(exc).__name__)
    return row


def summarize(rows):
    counts = Counter()
    for row in rows:
        counts["total"] += 1
        for field in ("legal", "goal", "accurate", "missing", "complete"):
            counts[field] += int(row.get(field, False))
        counts["errors"] += int(row["status"] == "error")
    return dict(counts)


def run():
    rows = [evaluate(case) for case in cases()]
    groups = {}
    for row in rows:
        fmt = row["input"]["match_format"]
        for name in ("all", fmt, row["group"], fmt + "/" + row["group"]):
            groups.setdefault(name, []).append(row)
    return dict(version=1, room=asdict(ROOM), rules=asdict(RULES), reasons=REASONS,
                summary={k: summarize(v) for k, v in groups.items()}, rows=rows)


if __name__ == "__main__":
    result = run()
    print(json.dumps(result, sort_keys=True, separators=(",", ":")))
    raise SystemExit(bool(result["summary"]["all"]["errors"]))
