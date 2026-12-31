"""Deterministic, constrained deals. Only export seat zero's public projection."""
import json
from pathlib import Path
from random import Random
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
from src.domain import Action, State
from src.mahjong.scoring import score
from src.mahjong.shanten import calculate

OUT = Path(__file__).with_name("matches")
SUITS = "mps"
TILES = [f"{n}{s}" for s in "mpsz" for n in range(1, 8 if s == "z" else 10)]
DECK = TILES * 3 + ["0"+t[1] if t in ("5m", "5s", "5p") else t for t in TILES]
TITLES = """东风初巡 连庄之后 河中线索 追逐庄家 终盘进张
东南交替 一本场 庄家再战 巡目取舍 南场收官
双立直下的现物 两家宣言后的退路 三元牌碰出 断幺九吃进
东四换位 南四追分 手牌取舍分歧 进攻路线分歧 七对子单骑 国士无双""".split()
THEMES = ["ordinary"] * 10 + [t for t in
    ("defense", "meld", "placement", "disagreement", "special") for _ in range(2)]


def mj(t):
    if t[1] == "z":
        return "ESWNPFC"[int(t[0])-1]
    return "5"+t[1]+"r" if t[0] == "0" else t


def shape(rng, style):
    if style == "pairs":
        return rng.sample(TILES, 7) * 2
    if style == "orphans":
        ends = [t for t in TILES if t[1] == "z" or t[0] in "19"]
        return ends + [rng.choice(ends)]
    simple = style == "chi"
    pool = [t for t in TILES if not simple or t[1] != "z" and t[0] not in "19"]
    result = [rng.choice(pool)] * 2
    for _ in range(3 if style in ("pon", "chi") else 4):
        if rng.random() < .24:
            result.extend([rng.choice(pool)] * 3)
        else:
            suit = rng.choice(SUITS)
            start = rng.randint(2, 6) if simple else rng.randint(1, 7)
            result.extend(f"{n}{suit}" for n in range(start, start+3))
    return result


def utility(t, hand):
    n, s = int(t[0]) or 5, t[1]
    near = sum(3-abs(n-(int(u[0]) or 5)) for u in hand if u[1] == s
               and abs(n-(int(u[0]) or 5)) <= (0 if s == "z" else 2))
    return near + (t[0] == "0") * 4 + (s != "z" and n not in (1, 9))


def deal(rng, fmt, index, honba, scores, winner, style):
    dealer = index % 4
    wind = "ES"[index//4]
    wall = DECK.copy()
    rng.shuffle(wall)
    hands = [[] for _ in range(4)]
    # Each reserved draw replaces one initial filler. Extra turns discard the draw.
    plan = {}
    fillers = {}
    defense = style == "defense"
    call = style in ("pon", "chi")
    finish = rng.randint(10, 15)
    locked = {1: 6, 2: 7} if defense else {}
    if defense:
        for a in range(3):
            wall.remove("4z")
            hands[a].append("4z")
    if call:
        group = [rng.choice(["5z", "6z", "7z"])] * 3 if style == "pon" else ["3m","4m","5m"]
        for t in group:
            wall.remove(t)
        hands[0].extend(group[:2])
        hands[3].append(group[2])
    for a in ([1, 2] if defense else [winner]):
        target = shape(rng, style)
        rng.shuffle(target)
        for i, tile in enumerate(target):
            if tile not in wall and tile in ("5m", "5p", "5s"):
                tile = target[i] = "0"+tile[1]
            if tile not in wall:
                return
            wall.remove(tile)
        last = target.pop()
        if a == winner:
            plan[a, finish] = last
        else:
            wall.append(last)
            rng.shuffle(wall)
        ready = locked.get(a, finish-1)
        turns = [k for k in range(1, ready) if not (call and k == 3)]
        changes = rng.randint(5, min(len(turns)+1, 9))
        for k in rng.sample(turns, changes-1) + [ready]:
            plan[a, k] = target.pop()
        hands[a].extend(target)
        fillers[a] = [wall.pop() for _ in range(changes + int(call) - int(defense))]
        hands[a].extend(fillers[a])
    for h in hands:
        while len(h) < 13:
            h.append(wall.pop())
        rng.shuffle(h)
    indicator = wall.pop()
    dead = [indicator] + [wall.pop() for _ in range(13)]
    assert len(wall)+len(plan) == 70 and all(len(h) == 13 for h in hands)
    events = [dict(type="start_kyoku", bakaze=wind, kyoku=dealer+1, honba=honba,
                   kyotaku=0, oya=dealer, scores=scores.copy(), dora_marker=mj(indicator),
                   tehais=[list(map(mj, hands[0]))] + [["?"]*13 for _ in range(3)])]
    rivers = [[] for _ in range(4)]
    melds = [[] for _ in range(4)]
    flags = [False]*4
    visits = [0]*4
    paid = scores.copy()
    a = dealer
    while True:
        visits[a] += 1
        k = visits[a]
        h = hands[a]
        declare = locked.get(a) == k
        # In the meld showcase East deals, so seat 3's second discard
        # replaces seat 0's third draw.
        if call and a == 0 and k == 3:
            for t in group[:2]:
                h.remove(t)
            rivers[3][-1]["called_by"] = 0
            melds[0].append(dict(kind=style, target=3, tile=group[2], consumed=group[:2]))
            events.append(dict(type=style, actor=0, target=3, pai=mj(group[2]),
                               consumed=list(map(mj, group[:2]))))
            discard, drawn = fillers[0].pop(), False
            if style == "chi" and discard in ("2m","5m","0m"):
                return
        else:
            swap = (a, k) in plan
            draw = plan.pop((a, k)) if swap else wall.pop()
            events.append(dict(type="tsumo", actor=a, pai=mj(draw) if not a else "?"))
            if a == winner and k == finish:
                h.append(draw)
                break
            if declare or defense and a == 0 and k == 8:
                discard, drawn = "4z", False
            elif call and a == 3 and k == 2:
                discard, drawn = group[2], False
            elif swap:
                discard, drawn = fillers[a].pop(), False
            elif a in fillers:
                discard, drawn = draw, True
            else:
                choices = h + [draw]
                reserved = ("4z" if defense and a == 0 and k < 8 else
                            group[2] if call and a == 3 and k == 1 else None)
                pos = min((i for i,t in enumerate(choices) if t != reserved or i == 13),
                          key=lambda i: utility(choices[i], choices)+rng.random())
                discard, drawn = choices[pos], pos == 13
            h.append(draw)
        h.remove(discard)
        if declare:
            if calculate(h).minimum != 0:
                return
            events.append(dict(type="reach", actor=a))
        rivers[a].append(dict(tile=discard, tsumogiri=drawn))
        events.append(dict(type="dahai", actor=a, pai=mj(discard), tsumogiri=drawn))
        if declare:
            flags[a] = True
            paid[a] -= 1000
            events.append(dict(type="reach_accepted", actor=a))
        a = (a+1)%4
    assert not plan and sorted(wall+dead+sum(hands, [])+
        [d["tile"] for r in rivers for d in r]+(group[:2] if call else [])) == sorted(DECK)
    state = State(dict(match_format=fmt, round_wind=wind, round_number=dealer+1,
        honba=honba, sticks=sum(flags), self=a, dealer=dealer, scores=paid, hand=h,
        draw=draw, discards=rivers, melds=melds, dora_indicators=[indicator], riichi=flags))
    result = score(state, Action(dict(id="win", kind="tsumo", target=a)),
                   ura_indicators=[dead[1]] if flags[a] else [])
    if not result:
        return
    deltas = list(result.deltas)
    deltas[a] += result.pot
    after = [s+d for s,d in zip(paid, deltas)]
    if min(after) < 1000:
        return
    events.extend([dict(type="hora", actor=a, target=a, pai=mj(draw), deltas=deltas),
                   dict(type="end_kyoku")])
    return events, after, result


def rank(scores):
    return sorted(range(4), key=lambda a: -scores[a]).index(0)+1


def build(n):
    rng = Random(117000+n)
    length = 4 if n <= 5 or n > 10 and n%2 else 8
    fmt = "east_only" if length == 4 else "hanchan"
    theme = THEMES[n-1]
    scores = [25000]*4
    stream = [dict(type="start_game", id=0)]
    ledger = []
    repeat = 0 if theme == "meld" else 1 + n%(length-2)
    for index in range(length):
        dealer = index%4
        for honba in range(1+int(index == repeat)):
            style = "normal"
            if index == 0 and not honba and theme in ("defense", "meld"):
                style = {11:"defense",12:"defense",13:"pon",14:"chi"}[n]
            if index == length-1 and theme == "special":
                style = "pairs" if n == 19 else "orphans"
            for _ in range(2000):
                winner = rng.choice([a for a in range(4) if a != dealer])
                if index == repeat and not honba:
                    winner = dealer
                elif style == "defense":
                    winner = 1
                elif style != "normal" or theme == "placement" and index == length-1:
                    winner = 0
                elif theme == "placement" and dealer != 0:
                    winner = rng.choice([a for a in (1,2,3) if a != dealer])
                made = deal(rng, fmt, index, honba, scores, winner, style)
                if made:
                    events, after, result = made
                    if index == length-1 and max(after) < 30000:
                        continue
                    if n == 16 and index == length-1 and rank(after) > 2:
                        continue
                    if theme == "placement" and index == length-1 and rank(after) >= rank(scores):
                        continue
                    break
            else:
                raise ValueError((n, index, scores))
            scores = after
            stream.extend(events)
            ledger.append((len(stream)-1, result))
    stream.append(dict(type="end_game"))
    return dict(schema_version=1, synthetic=True, match_id=f"demo-{n:02}",
                format=fmt, title=TITLES[n-1], theme=theme, events=stream,
                final_scores=scores, annotations=[]), ledger


def encode(data):
    return (json.dumps(data, ensure_ascii=False, indent=2)+"\n").encode()


LEDGER = ROOT / "reports/TASK-117/settlement.tsv"


def settlement():
    yield "match_id\tseq\tactor\tyaku\than\tfu\tyakuman\tdora\tred\tura\tbasic\tpot\tdeltas_before_pot"
    for n in range(1, 21):
        data, entries = build(n)
        for seq, r in entries:
            actor = data["events"][seq-1]["actor"]
            fields = [data["match_id"], seq, actor, "、".join(k for k,v in r.yaku),
                      r.han, r.fu, r.yakuman, r.dora, r.red, r.ura, r.basic, r.pot,
                      ",".join(map(str, r.deltas))]
            yield "\t".join(map(str, fields))


if __name__ == "__main__":
    LEDGER.write_bytes(("\n".join(settlement())+"\n").encode())
    for n in range(1, 21):
        data, ledger = build(n)
        (OUT / (data["match_id"]+".json")).write_bytes(encode(data))
        print(n, len(data["events"]), data["final_scores"], ledger[-1][1].yaku)
