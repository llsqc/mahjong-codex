"""Ground a Scheduler answer in exact local facts for the chosen action."""
import re

from src.decision.facts import collect
from src.domain import Action, Answer, Fact, Request

_LIMIT = 80


def _evidence(request: Request, action: Action) -> dict[str, str]:
    if action.kind in ("discard", "riichi"):
        # Recompute only the selected discard. The callback lacks the event
        # prefix, so a post-riichi pass alone cannot certify genbutsu here.
        try:
            local = collect(request.state, (action,), (), None)
        except ValueError:
            return {}
        return {key: row["text"] for key, row in local.items()
                if len(row["text"]) <= _LIMIT and request.facts.get(key) == Fact(row)}

    if action.kind in ("ron", "tsumo"):
        # Scoring events remain private to collect. Only quote its income.
        key = f"score.{action.id}"
        fact = request.facts.get(key)
        if (isinstance(fact, Fact) and fact.precision == "exact"
                and fact.action_id == action.id and fact.actor == request.state.self
                and len(fact.text) <= _LIMIT
                and re.fullmatch(r"单家和牌收入[0-9]+点（不含供托）。", fact.text)):
            return {key: fact.text}
    return {}


def _strategy(action: Action, cited: list[str], evidence: dict[str, str]) -> str | None:
    efficiency = f"ukeire.{action.id}"
    if efficiency not in cited or len(cited) < 2:
        return None

    move = "立直打出" if action.kind == "riichi" else "打出"
    effect = evidence[efficiency].removeprefix("舍牌后")
    clauses = [f"{move}{action.tile}后{effect}"]
    for key in cited:
        if key == efficiency:
            continue
        # Keep the seat and its qualification together. Never infer safety
        # from a substring such as “现物” inside “未确认现物”.
        _, _, defense = evidence[key].partition("。")
        if defense.endswith("未确认现物。"):
            clauses.append(defense[:-1] + "，仍需防范荣和。")
        elif defense.endswith("现物（该家曾舍同种牌）。"):
            clauses.append(defense[:-1] + "，可防该家荣和。")
        else:
            return None
    reason = "".join(clauses)
    return reason if len(reason) <= _LIMIT else None


def verify(request: Request, answer: Answer) -> Answer | None:
    """Rebuild a bounded reason without changing the decision or action."""
    try:
        request.validate_answer(answer)
    except ValueError:
        return None

    action = next(a for a in request.actions if a.id == answer.action_id)
    evidence = _evidence(request, action)
    if not evidence:
        return None

    cited = [key for key in answer.fact_ids if key in evidence]
    reason = _strategy(action, cited, evidence)
    if reason is None:
        # Prefer an exact quote, then a usable citation, then a local replacement.
        preferred = f"ukeire.{action.id}"
        default = preferred if preferred in evidence else next(iter(evidence))
        key = next((k for k in cited if evidence[k] == answer.reason),
                   cited[0] if cited else default)
        cited, reason = [key], evidence[key]
    if answer.fact_ids == tuple(cited) and answer.reason == reason:
        return answer
    return Answer(dict(decision_id=request.decision_id, action_id=action.id,
                       fact_ids=cited, reason=reason))
