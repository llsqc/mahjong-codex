"""Only trusted, locally computed facts enter a deep request."""
from src.mahjong.actions import PassedWin
from src.mahjong.defense import defense_facts
from src.mahjong.scoring import score
from src.mahjong.shanten import calculate
from src.mahjong.ukeire import for_discards


_CALLS = {"chi": "吃", "pon": "碰", "daiminkan": "大明杠"}
_DRAW_OPTIONS = {"ankan": "暗杠", "kakan": "加杠", "tsumo": "自摸", "riichi": "立直"}


def _missed_ron(locked):
    result = PassedWin.CLEAR.decline(missed=True, riichi=locked)
    if result is PassedWin.RIICHI:
        return "放弃荣和后立直振听，本局不能再荣和。"
    if result is PassedWin.TEMPORARY:
        return "放弃荣和后临时振听，自己下次摸牌前不能荣和。"
    return "放弃本次荣和，振听期限未确认。"


def _choice(state, action, actions, shanten, locked, groups):
    if locked is not False or shanten != 0 or any(g["kind"] != "ankan" for g in groups):
        return None
    other = "discard" if action.kind == "riichi" else "riichi"
    if not any(a.kind == other and a.tile == action.tile and a.tsumogiri == action.tsumogiri
               for a in actions):
        return None
    move = "摸切" if action.tsumogiri else "手切"
    trade = ("选择立直，之后换牌受限。" if action.kind == "riichi" else
             "选择默听，保留换牌空间，未确认和牌役。")
    text = f"{move}{action.tile}可选立直或默听。{trade}"
    # Include the new discard and called-away tiles, even for exhausted waits.
    hand = list(state.hand)
    hand.remove(action.tile)
    river = [d if isinstance(d, str) else d["tile"] for d in state.discards[state.self]]
    for tile in [action.tile, *river]:
        if calculate((*hand, tile), groups).minimum == -1:
            return text + f"自舍{tile}命中待牌，当前振听不能荣和。"
    return text


def _special_reason(state, action, actions, shanten):
    """Use only the current certified action set, never Akagi's ranked subset."""
    flags = getattr(state, "riichi", None)
    locked = flags[state.self] if flags else None
    groups = state.melds[state.self]
    kind = action.kind
    if kind in ("discard", "riichi"):
        return _choice(state, action, actions, shanten, locked, groups)
    if kind == "ankan":
        return f"用{'、'.join(action.consumed)}暗杠，不改变门前状态。"
    if kind == "kakan":
        return f"用手中{action.tile}给原碰（{'、'.join(action.consumed)}）加杠。"
    if kind != "pass" and kind not in _CALLS:
        return None

    closed = all(g["kind"] == "ankan" for g in groups)
    ron = next((a for a in actions if a.kind == "ron"), None)
    if kind in _CALLS:
        text = (f"用{'、'.join(action.consumed)}{_CALLS[kind]}座位{action.target}的"
                f"{action.tile}，" + ("失去门前状态。" if closed else "增加一组明副露。"))
        if ron and ron.target == action.target and getattr(ron, "tile", None) == action.tile:
            text += _missed_ron(locked)
        return text
    if ron:
        return "过牌。" + _missed_ron(locked)
    kinds = {a.kind for a in actions}
    calls = "、".join(name for k, name in _CALLS.items() if k in kinds)
    if calls:
        return f"过牌放弃本次{calls}，" + ("保留门前状态。" if closed else "不增加明副露。")
    options = "、".join(name for k, name in _DRAW_OPTIONS.items() if k in kinds)
    if options:
        return f"过牌跳过本次{options}选项。"
    return None


def collect(state, actions, events, scoring_events, confirmed=None):
    actions = tuple(actions)
    return _collect(state, actions, events, scoring_events, confirmed, candidates=actions)


def _collect(state, actions, events, scoring_events, confirmed=None, *, candidates):
    """Recompute a selected subset while keeping the full window for alternatives."""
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
    for action in actions:
        value = ukeire.get(action.id)
        text = _special_reason(state, action, candidates, value.shanten.minimum if value else None)
        if text:
            add("special", action.id, text)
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
        for key in ("special", "ukeire", "score"):
            fact = request.facts.get(f"{key}.{action.id}")
            if fact:
                return fact.text
    if action.kind in ("discard", "riichi"):
        return f"本轮可合法{'立直并' if action.kind == 'riichi' else ''}打出{action.tile}。"
    return "该动作已通过本轮合法性检查。"
