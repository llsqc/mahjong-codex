"""Fixed four-player profile. Yaku values are han, or multiples for natural limits."""
from collections import Counter

from .shapes import DRAGONS, OUTSIDE, TERMINALS, WINDS


def triple(starts):
    return any({i, i+9, i+18} <= starts for i in range(9))


def evaluate(shape, tiles, win, closed, tsumo, seat, wind, events):
    kind, eye, groups, narrow = shape
    runs = Counter(g.start for g in groups if g.run)
    sets = {g.start for g in groups if not g.run}
    hidden = sum(not g.run and not g.exposed for g in groups)
    kans = sum(g.kan for g in groups)
    suits = {t // 9 for t in tiles if t < 27}
    honors = any(t >= 27 for t in tiles)
    limits = {}
    if events.first_draw:
        limits["天和" if seat == 27 else "地和"] = 1
    if kind == "kokushi":
        limits["国士无双十三面" if narrow else "国士无双"] = 2 if narrow else 1
    if hidden == 4:
        limits["四暗刻单骑" if narrow else "四暗刻"] = 2 if narrow else 1
    if kans == 4:
        limits["四杠子"] = 1
    if DRAGONS <= sets:
        limits["大三元"] = 1
    if WINDS <= sets:
        limits["大四喜"] = 2
    elif len(WINDS & sets) == 3 and eye in WINDS:
        limits["小四喜"] = 1
    if not suits:
        limits["字一色"] = 1
    if tiles.keys() <= TERMINALS:
        limits["清老头"] = 1
    if tiles.keys() <= {19, 20, 21, 23, 25, 32}:
        limits["绿一色"] = 1
    if closed and not honors and len(suits) == 1 and not kans:
        base = min(suits) * 9
        gates = Counter([base, base, *range(base, base + 9), base+8, base+8])
        if tiles >= gates:
            pure = tiles[win] > gates[win]
            limits["纯正九莲宝灯" if pure else "九莲宝灯"] = 2 if pure else 1
    if limits:
        return limits, 0, sum(limits.values())

    yaku = {}
    if events.double_riichi:
        yaku["两立直"] = 2
    elif events.riichi:
        yaku["立直"] = 1
    if events.ippatsu:
        yaku["一发"] = 1
    if closed and tsumo:
        yaku["门前清自摸和"] = 1
    if events.last:
        yaku["海底摸月" if tsumo else "河底捞鱼"] = 1
    if events.kan_win:
        yaku["岭上开花" if tsumo else "抢杠"] = 1
    if tiles.keys().isdisjoint(OUTSIDE):
        yaku["断幺九"] = 1
    if len(suits) == 1:
        yaku["混一色" if honors else "清一色"] = (2 if honors else 5) + closed
    if tiles.keys() <= OUTSIDE:
        yaku["混老头"] = 2
    if kind == "pairs":
        yaku["七对子"] = 2
        return yaku, 25, 0

    for t, name in ((seat, "自风"), (wind, "场风"), (31, "白"), (32, "发"), (33, "中")):
        if t in sets:
            yaku[name] = 1
    if len(sets & DRAGONS) == 2 and eye in DRAGONS:
        yaku["小三元"] = 2
    if hidden == 3:
        yaku["三暗刻"] = 2
    if kans == 3:
        yaku["三杠子"] = 2
    if not runs:
        yaku["对对和"] = 2
    if triple(sets):
        yaku["三色同刻"] = 2
    if triple(runs.keys()):
        yaku["三色同顺"] = 1 + closed
    if any({i, i+3, i+6} <= runs.keys() for i in (0, 9, 18)):
        yaku["一气通贯"] = 1 + closed
    if (runs and eye in OUTSIDE and sets <= OUTSIDE
            and all(i % 9 in (0, 6) for i in runs)):
        yaku["混全带幺九" if honors else "纯全带幺九"] = (1 if honors else 2) + closed
    doubles = sum(n // 2 for n in runs.values())
    if closed and doubles:
        yaku["二杯口" if doubles == 2 else "一杯口"] = 3 if doubles == 2 else 1

    extra = 2 * (narrow + (eye in DRAGONS) + (eye == seat) + (eye == wind))
    for g in groups:
        if not g.run:
            extra += (2 if g.exposed else 4) * (4 if g.kan else 1) * (
                2 if g.start in OUTSIDE else 1)
    if closed and not extra:
        yaku["平和"] = 1
        return yaku, 20 if tsumo else 30, 0
    fu = 20 + extra + (2 if tsumo else 10 if closed else 0)
    return yaku, max(30, (fu + 9) // 10 * 10), 0
