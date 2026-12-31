"""Ground a Scheduler answer in the trusted output of decision.facts.collect."""
from src.domain import Action, Answer, Fact, Request


def _sources(action: Action, own: int):
    if action.kind in ("discard", "riichi"):
        yield f"ukeire.{action.id}", own
        for seat in range(4):
            if seat != own:
                yield f"defense.{seat}.{action.id}", seat
    elif action.kind in ("ron", "tsumo"):
        yield f"score.{action.id}", own


def verify(request: Request, answer: Answer) -> Answer | None:
    """Keep one exact local statement. Never splice or infer claims from prose.

    Scheduler supplies a complete legal set and local facts. In particular,
    defense may depend on prior events unavailable in the request snapshot.
    """
    try:
        request.validate_answer(answer)
    except ValueError:
        return None

    action = next(a for a in request.actions if a.id == answer.action_id)
    evidence = {}
    for key, actor in _sources(action, request.state.self):
        fact = request.facts.get(key)
        if (isinstance(fact, Fact) and fact.precision == "exact"
                and fact.action_id == action.id and fact.actor == actor
                and len(fact.text) <= 80):
            evidence[key] = fact.text
    if not evidence:
        return None

    # Prefer an exact quote, then a usable citation, then a local replacement.
    cited = [key for key in answer.fact_ids if key in evidence]
    key = next((k for k in cited if evidence[k] == answer.reason),
               cited[0] if cited else next(iter(evidence)))
    if answer.fact_ids == (key,) and answer.reason == evidence[key]:
        return answer
    return Answer(dict(decision_id=request.decision_id, action_id=action.id,
                       fact_ids=[key], reason=evidence[key]))
