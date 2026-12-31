"""Only trusted, locally computed facts enter a deep request."""
from src.mahjong.defense import defense_facts
from src.mahjong.scoring import score
from src.mahjong.ukeire import for_discards


def collect(state, actions, events, scoring_events, confirmed=None):
    if confirmed is None:
        defense = defense_facts(state, actions, events)
        ukeire = for_discards(state, actions)
    else:
        defense, ukeire = confirmed.defense, confirmed.ukeire
    facts = {k: v.to_dict() for k, v in defense.items()}

    def add(key, action_id, text):
        facts[f"{key}.{action_id}"] = dict(actor=state.self, action_id=action_id,
                                           precision="exact", text=text)

    for key, value in ukeire.items():
        add("ukeire", key, f"舍牌后向听数为{value.shanten.minimum}，"
                           f"改善牌中未见{value.total_unseen}张（含他家暗手等）。")
    # Situational yaku cannot be inferred from the hand alone.
    if scoring_events is not None:
        for action in actions:
            if action.kind not in ("ron", "tsumo"):
                continue
            try:
                result = score(state, action, scoring_events)
            except ValueError:
                continue  # e.g. unknown ura indicators
            if result:
                add("score", action.id, f"单家和牌收入{result.deltas[state.self]}点（不含供托）。")
    return facts


def local_reason(request, action):
    if request:
        for key in ("ukeire", "score"):
            fact = request.facts.get(f"{key}.{action.id}")
            if fact:
                return fact.text
    if action.kind in ("discard", "riichi"):
        return f"本轮可合法{'立直并' if action.kind == 'riichi' else ''}打出{action.tile}。"
    return "该动作已通过本轮合法性检查。"
