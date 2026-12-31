"""Per-opponent discard evidence and ordinal heuristics for four-player riichi."""
from collections import Counter
from collections.abc import Iterable
from dataclasses import dataclass

from src.domain import Action, Event, Fact, State, Tile
from src.mahjong.defense import Opponent, opponents, visible_counts
from src.mahjong.scoring import _basic, _next
from src.mahjong.scoring.shapes import OUTSIDE, fixed_group, index


@dataclass(frozen=True, slots=True)
class Evidence:
    tile: str
    visible: int
    genbutsu: bool
    reserve: tuple[str, ...]  # Known physical copies left, irrespective of riichi lock.
    riichi: bool | None
    dealer: bool | None
    open_count: int
    early: tuple[str, ...] | None
    declaration: str | None
    suji: tuple[str, ...]
    walls: tuple[tuple[str, int], ...]
    meld_bonus: int  # Indicator hits plus red fives under TASK-019 rules.
    tile_bonus: int
    indicators_known: bool


@dataclass(frozen=True, slots=True)
class Estimate:
    danger: str
    reasons: tuple[str, ...]
    ron_points: tuple[int, int]  # Conditional scenarios before honba, even on genbutsu.


@dataclass(frozen=True, slots=True)
class Risk:
    actor: int
    action_id: str
    evidence: Evidence
    estimate: Estimate


def _routes(base, player, visible):
    """Inspect each possible two-sided route separately, e.g. 23 and 56 for 4."""
    n, suit = int(base[0]), base[1]
    suji, walls, routes = [], {}, []
    if suit != "z":
        for step in (-1, 1):
            end = n + 3 * step
            if not 1 <= end <= 9:
                continue
            other = f"{end}{suit}"
            if player.genbutsu(other):
                suji.append(other)
            pair = [f"{n + k * step}{suit}" for k in (1, 2)]
            walls.update((t, visible[t]) for t in pair if visible[t] >= 3)
            routes.append(4 if other in suji else max(visible[t] for t in pair))
    return tuple(suji), tuple(walls.items()), routes


@dataclass(frozen=True, slots=True)
class _MeldInfo:
    opened: int
    bonus: int
    han: int
    fu: int
    flush: str | None


def _points(e, melds):
    # A legal ron needs a yaku. Hidden shape, fu and ura are unknown.
    low = max(1, melds.han + int(e.riichi is True)) + e.meld_bonus
    if not e.genbutsu:
        low += e.tile_bonus
    high = low + (3 if melds.flush or e.riichi is not False else 2)

    def ron(han, fu, factor):
        return (_basic(han, fu, 0) * factor + 99) // 100 * 100

    return (ron(low, melds.fu, 6 if e.dealer is True else 4),
            ron(high, melds.fu + 20, 4 if e.dealer is False else 6))


def _estimate(e, routes, melds):
    points = _points(e, melds)
    flush = melds.flush
    if e.genbutsu:
        return Estimate("现物", ("该家振听限制",), points)
    base = Tile(e.tile).base
    reasons = []
    level = 1
    if e.riichi:
        level += 2
        reasons.append("立直")
    elif e.open_count >= 2:
        level += 1
        reasons.append("多副露")
    if e.declaration and base[1] != "z":
        declared = Tile(e.declaration).base
        if declared[1] == base[1] and abs(int(declared[0]) - int(base[0])) <= 2:
            level += 1
            reasons.append("宣言牌附近")
    if flush:
        reasons.append(f"疑似{flush}染手")
        if base[1] in (flush, "z"):
            level += 1
    if e.tile_bonus:
        level += 1
        reasons.append("宝牌")
    if routes:
        if min(routes) >= 4:
            level -= 2
            reasons.append("筋或壁限制全部两面")
        elif min(routes) == 3:
            level -= 1
            reasons.append("剩余两面受限")
        elif max(routes) >= 3:
            reasons.append("仅部分两面受限")
        elif base[0] in "456":
            level += 1
            reasons.append("中张无筋")
    elif e.visible >= 3:
        level -= 1
        reasons.append("字牌多见")
    return Estimate("低" if level <= 0 else "高" if level >= 3 else "中",
                    tuple(reasons) or ("缺少强信号",), points)


def _meld_info(state, player: Opponent, bonus):
    tiles = []
    open_count = yakuhai = extra_fu = kans = 0
    winds = []
    if state.dealer is not None:
        winds.append(f"{(player.actor - state.dealer) % 4 + 1}z")
    if state.round_wind:
        winds.append(f"{'ESWN'.index(state.round_wind) + 1}z")
    for group in state.melds[player.actor]:
        tiles.extend(group["consumed"])
        if group["kind"] != "ankan":
            tiles.append(group["tile"])
            open_count += 1
        fixed = fixed_group(group)
        kans += fixed.kan
        if not fixed.run:
            extra_fu += ((2 if fixed.exposed else 4) * (4 if fixed.kan else 1)
                         * (2 if fixed.start in OUTSIDE else 1))
        tile = group["consumed"][0]
        if tile.endswith("z"):
            yakuhai += int(tile in ("5z", "6z", "7z")) + winds.count(tile)
    if open_count and player.riichi:
        raise ValueError("open_riichi")
    suits = {t[1] for t in tiles if t[1] != "z"}
    flush = next(iter(suits)) if open_count >= 2 and len(suits) == 1 else None
    fu = (20 if open_count else 30) + extra_fu
    han = 13 if kans == 4 else yakuhai + 2 * (kans == 3)
    return _MeldInfo(open_count, sum(map(bonus, tiles)), han, max(30, (fu + 9) // 10 * 10), flush)


def assess(state: State, actions: Iterable[Action],
           events: Iterable[Event] = ()) -> tuple[Risk, ...]:
    """Use validated candidates and optionally the visible prefix through this state."""
    prefix = tuple(events)
    players = opponents(state, prefix)
    if any(ev.kind in ("ron", "tsumo") for ev in prefix):
        raise ValueError("finished_hand")
    complete = getattr(state, "history_complete", None) is True
    declarations = {ev.actor: ev.payload["tile"] for ev in prefix
                    if complete and ev.kind == "riichi"}
    visible = Counter()
    for tile, count in visible_counts(state).items():
        visible[Tile(tile).base] += count
    indicators = state.dora_indicators
    dora = Counter(_next(index(t)) for t in indicators if t is not None)

    def bonus(tile):
        return dora[index(tile)] + int(tile.startswith("0"))

    info = {p.actor: _meld_info(state, p, bonus) for p in players}
    results, ids = [], set()
    for action in actions:
        state.validate_action(action)
        if action.id in ids:
            raise ValueError("duplicate_action_id")
        ids.add(action.id)
        if action.kind not in ("discard", "riichi"):
            continue
        base = Tile(action.tile).base
        hand = [t for t in state.hand if t is not None]
        hand.remove(action.tile)
        for p in players:
            melds = info[p.actor]
            suji, walls, routes = _routes(base, p, visible)
            e = Evidence(
                tile=action.tile, visible=visible[base], genbutsu=p.genbutsu(base),
                reserve=tuple(sorted(t for t in hand if p.genbutsu(t))),
                riichi=p.riichi, dealer=None if state.dealer is None else state.dealer == p.actor,
                open_count=melds.opened, early=p.river[:6] if complete else None,
                declaration=declarations.get(p.actor) if p.riichi else None,
                suji=suji, walls=walls, meld_bonus=melds.bonus, tile_bonus=bonus(action.tile),
                indicators_known=bool(indicators) and None not in indicators)
            results.append(Risk(p.actor, action.id, e, _estimate(e, routes, melds)))
    return tuple(results)


def risk_facts(state: State, actions: Iterable[Action],
               events: Iterable[Event] = ()) -> dict[str, Fact]:
    """v1 projection, with disjoint IDs for evidence and estimates."""
    facts = {}
    for risk in assess(state, actions, events):
        e, est = risk.evidence, risk.estimate
        status = {True: "立直", False: "未立直", None: "立直未知"}[e.riichi]
        seat = {True: "庄", False: "闲", None: "庄闲未知"}[e.dealer]
        early = "未知" if e.early is None else " ".join(e.early) or "无"
        walls = " ".join(f"{t}见{n}({'No Chance' if n == 4 else 'One Chance'})"
                         for t, n in e.walls)
        exact = (f"{seat}，{status}，明副露{e.open_count}组，前六舍{early}，"
                 f"宣言牌{e.declaration or '未确认'}。舍{e.tile}，同种可见{e.visible}张，"
                 f"{'现物' if e.genbutsu else '未确认现物'}，筋端{' '.join(e.suji) or '未见'}，"
                 f"壁{walls or '未见'}。按赤宝规则已知组牌宝牌{e.meld_bonus}番，"
                 f"舍牌宝牌{e.tile_bonus}番，{'指示牌有缺失' if not e.indicators_known else '所列指示牌已知'}。"
                 f"余手已确认现物{len(e.reserve)}张（不计出牌限制）。")
        low, high = est.ron_points
        scenario = "该家以其他牌荣和" if e.genbutsu else "该家以此牌荣和"
        estimate = (f"放铳危险度{est.danger}（{'、'.join(est.reasons)}）。"
                    f"假设{scenario}，参考打点{low}–{high}点，不含本场，非上下限。")
        for precision, text in (("exact", exact), ("estimate", estimate)):
            facts[f"risk.{precision}.{risk.actor}.{risk.action_id}"] = Fact(dict(
                actor=risk.actor, action_id=risk.action_id, precision=precision, text=text))
    return facts
