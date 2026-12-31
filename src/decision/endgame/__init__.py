"""Conditional single-winner comparisons for independently verified legal actions."""
from collections.abc import Iterable
from dataclasses import dataclass

from src.domain import Action, Event, Fact, State
from src.mahjong.actions import PassedWin
from src.mahjong.rank import Projection, scenarios, settle
from src.mahjong.risk import assess
from src.mahjong.scoring import Events, score
from src.mahjong.shanten import calculate
from src.rules.match import Outcome, Rules, phase, resolve

GOALS = {"争一": 1, "保二": 2, "避四": 3}
BOUNDARY = {"end": "终局", "advance": "进局", "repeat": "连庄", "extend": "延长"}
CALENDAR = {"regular": "常规局", "last": "预定末局", "extension": "延长局",
            "unknown": "局程未知"}


@dataclass(frozen=True)
class Comparison:
    facts: dict[str, Fact]
    strategy: dict[str, str]  # action ID -> trade-off, never a selected action
    ron: Projection | None
    passed: PassedWin | None

    def v1_facts(self) -> dict[str, dict]:
        """Plain objects for Request, excluding all local strategy text."""
        return {key: fact.to_dict() for key, fact in self.facts.items()}


def _order(scores, rules):
    priority = rules.tie_order if rules else None
    if (None in scores or not isinstance(priority, tuple)
            or not all(type(i) is int for i in priority)
            or sorted(priority) != list(range(4))):
        return None
    return sorted(priority, key=scores.__getitem__, reverse=True)


def _payment(state, rules, ron, scoring):
    if scoring is None or rules is None:
        return None
    try:
        # No inferred ura or special events. Missing payment inputs fail closed.
        value = score(state, ron, scoring)
        return settle(state, rules, ron, value) if value else None
    except ValueError:
        return None


def _deal_in(state, rules, risk):
    """Illustrate one risk-table payment on the discard, before riichi acceptance."""
    if rules is None or None in (state.dealer, state.honba, state.sticks, *state.scores):
        return None
    amount = risk.estimate.ron_points[0] + 300 * state.honba
    data = state.to_dict()
    data["scores"][state.self] -= amount
    data["scores"][risk.actor] += amount
    result = resolve(State(data), Outcome("win", risk.actor), rules)
    if result.action == "unknown":
        return None
    return amount, result.ranking.index(state.self) + 1, BOUNDARY[result.action]


def _describe(p):
    return f"第{p.before}→第{p.after}，{BOUNDARY[p.transition.action]}"


def compare(state: State, actions: Iterable[Action], rules: Rules | None, goal: str,
            *, scoring: Events | None = None, events: Iterable[Event] = ()) -> Comparison:
    """Use one complete legal window and its verified scoring context (if known)."""
    if goal not in GOALS:
        raise ValueError("unknown_goal")
    limit = GOALS[goal]
    actions = tuple(actions)
    risks = assess(state, actions, events)
    me = state.self
    order = _order(state.scores, rules)
    calendar = phase(state)
    facts, strategy = {}, {}

    def add(key, action, text, precision="exact", actor=me):
        facts[f"endgame.{key}.{action.id}"] = Fact(dict(
            actor=actor, action_id=action.id, precision=precision, text=text))

    declarations = {(a.tile, a.tsumogiri) for a in actions if a.kind == "riichi"}
    misses = set()
    by_id = {a.id: a for a in actions}
    threats = {r.actor for r in risks if r.evidence.riichi}
    for risk in risks:
        if risk.actor not in threats:
            continue
        a = by_id[risk.action_id]
        status = "现物" if risk.evidence.genbutsu else "未确认现物"
        add(f"river.{risk.actor}", a, f"舍{a.tile}对立直家{risk.actor}为{status}。",
            actor=risk.actor)
        if not risk.evidence.genbutsu:
            add(f"risk.{risk.actor}", a, f"对立直家{risk.actor}放铳危险度{risk.estimate.danger}。",
                "estimate", risk.actor)
            example = _deal_in(state, rules, risk)
            if example:
                amount, place, boundary = example
                add(f"loss.{risk.actor}", a,
                    f"假设此舍牌放铳给座位{risk.actor}，支付{amount}点（含本场，"
                    f"未交新供托），第{place}，{boundary}。", "estimate")
                if place > limit:
                    misses.add(a.id)

    for a in actions:
        if a.kind not in ("discard", "riichi"):
            continue
        declare = a.kind == "riichi"
        dama = not declare and (a.tile, a.tsumogiri) in declarations
        label = "立直成立交1000点后" if declare else "默听" if dama else "舍牌"
        note = ("可取得立直役，后续改打受限。" if declare else
                "保留改打机会，荣和仍需有役。" if dama else "需权衡牌效率。")
        safe = {r.actor for r in risks if r.action_id == a.id and r.evidence.genbutsu}
        if threats and threats <= safe and not declare:
            note += "可作对全部已知立直家的现物防守，仍需防其他家。"
            if None not in state.hand:
                hand = list(state.hand)
                hand.remove(a.tile)
                distance = calculate(hand, state.melds[me]).minimum
                add("shape", a, f"舍{a.tile}后向听数为{distance}。")
                if distance > 0 and declarations:
                    note += "代价是放弃本巡听牌机会。"
        if a.id in misses:
            note += "示例放铳会跌出目标或仍未达标。"
        if order:
            scores = list(state.scores)
            scores[me] -= 1000 if declare else 0
            after = _order(scores, rules).index(me) + 1
            rival = [i for i in order if i != me][limit - 1]
            gap = scores[me] - scores[rival]
            add("standing", a, f"{CALENDAR[calendar]}，{label}暂计{scores[me]}点，"
                f"按同分顺序第{after}，与座位{rival}差{gap:+}点（未结算）。")
            if declare and order.index(me) < limit and gap <= 0:
                note += "交供托后与目标边界对手同分或落后，需比较默听和防守。"
            elif after > limit:
                note += "暂未达标，需权衡增番与放铳风险。"
            else:
                note += "暂在目标内，留意放铳失位。"
        else:
            add("standing", a, f"{label}暂时顺位未知。", "estimate")
        strategy[a.id] = f"{goal}：{note}"

    wins = [a for a in actions if a.kind == "ron"]
    if not wins:
        return Comparison(facts, strategy, None, None)
    if len(wins) != 1:
        raise ValueError("ambiguous_ron")
    ron = wins[0]
    p = _payment(state, rules, ron, scoring)
    if p is None:
        add("unknown", ron, "单家荣和结算或局界未知。", "estimate")
        strategy[ron.id] = f"{goal}：无法确认和后顺位。"
    else:
        # Compare against the seat to overtake, or the first outside the goal.
        rival = [i for i in order if i != me][limit - 1]
        direct = ron.target == rival
        route = "直击" if direct else "非直击"
        add("win", ron, f"单家荣和座位{ron.target}（相对座位{rival}{route}），"
            f"含供托后{p.transition.scores[me]}点，{_describe(p)}。")
        payer = next(i for i in order if i not in (me, rival)) if direct else rival
        other = next(s.results[0] for s in scenarios(state, rules, basics=[p.basic])
                     if s.winner == me and s.discarder == payer)
        alternative = "非直击" if direct else "直击"
        add("hypothesis", ron, f"假设相同基本点由座位{payer}放铳（{alternative}），"
            f"{_describe(other)}，仅作对照。", "estimate")
        reached = p.after <= limit
        if p.transition.action == "end":
            note = "可兑现目标。" if reached else f"可锁定第{p.after}，未达目标。"
        else:
            note = ("暂达目标" if reached else "暂未达标") + "，之后顺位仍可变。"
        strategy[ron.id] = f"{goal}：{note}"

    passed = None
    for a in actions:
        if a.kind != "pass":
            continue
        flags = getattr(state, "riichi", None)
        passed = PassedWin.CLEAR.decline(missed=True, riichi=flags[me] if flags else None)
        duration = {PassedWin.RIICHI: "立直振听至本局结束",
                    PassedWin.TEMPORARY: "临时振听至下次自摸牌",
                    PassedWin.UNKNOWN: "振听持续时间未知"}[passed]
        add("furiten", a, f"过荣后{duration}，振听限制荣和，不限制自摸。")
        add("future", a, "过牌后能否再和、是否失位及最终顺位未知。", "estimate")
        if p is None:
            note = "和牌收益未知，过荣有振听代价。"
        elif p.transition.action == "end" and p.after > limit:
            note = f"若愿放弃确定的第{p.after}，可考虑过荣追位，也可能失位。"
        elif p.transition.action == "end":
            note = "过荣会放弃可兑现的目标。"
        else:
            note = "荣和后仍有后续局，过荣需额外承担振听风险。"
        if getattr(state, "remaining", None) == 0:
            note = "牌山已尽，不能指望后续摸牌追位。"
        strategy[a.id] = f"{goal}：{note}"
    return Comparison(facts, strategy, p, passed)


def contextual_comparison(state, actions, rules, goal, scoring, events) -> Comparison | None:
    """Do not infer a target, calendar or tie priority from play style or seat."""
    if (not isinstance(goal, str) or goal not in GOALS or not isinstance(rules, Rules)
            or phase(state) == "unknown" or _order(state.scores, rules) is None):
        return None
    try:
        return compare(state, actions, rules, goal, scoring=scoring, events=events)
    except ValueError:
        # Optional projections must not replace or relax the base fact checks.
        return None
