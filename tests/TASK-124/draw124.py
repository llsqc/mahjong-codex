"""Deterministic exhaustive draws. Never serialize the private deal."""
import importlib.util
from pathlib import Path
import random

HERE = Path(__file__).resolve().parent
MATCHES = HERE / "matches"


def load(task, name):
    path = HERE.parent / f"TASK-{task}" / f"{name}.py"
    spec = importlib.util.spec_from_file_location(f"draw124_{name}", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


schema = load(115, "schema")
base = load(116, "generate")
codec = load(119, "record_io")

# Each string lists tenpai seats. First listed player declares riichi.
PLANS = {
    1: ("east_only", "庄家独听与连庄", ["0", "12", "02", "1", "13"], 1),
    2: ("east_only", "全员未听后轮庄", ["", "123", "23", "01"], 2),
    3: ("hanchan", "跨风供托与三家听牌",
        ["12", "1", "02", "13", "12", "123", "02", "13", "31"], 1),
    4: ("hanchan", "全员听牌与罚符轮转",
        ["0123", "23", "0", "03", "01", "3", "12", "03", "1"], 2),
}


def deal(rng, ready, dealer):
    # No sequences or triples. Each honor wait's other copies stay in
    # the dead wall, so nobody passes a winning tile after declaration.
    pairs = [f"{n}{s}" for n in "1369" for s in "mps"] * 2
    waits = rng.sample(base.HONORS, len(ready))
    hands = [[] for _ in range(4)]
    dead = waits * 3
    pool = list(base.TILES)
    for seat, wait in zip(ready, waits):
        # Use two complete shuffled sets of twelve, with six pairs per seat.
        if len(pairs) % 12 == 0:
            block = pairs[-12:]
            rng.shuffle(block)
            pairs[-12:] = block
        hand = [pairs.pop() for _ in range(6)] * 2 + [wait]
        rng.shuffle(hand)
        hands[seat] = hand
        for tile in hand + [wait] * 3:
            pool.remove(tile)
    for _ in range(100):
        rng.shuffle(pool)
        rest = pool.copy()
        for seat in range(4):
            if seat not in ready:
                hands[seat] = [rest.pop() for _ in range(13)]
        live = rest[:70]
        if any(schema.calculate(map(schema.code, h), []).minimum == 0
               for i, h in enumerate(hands) if i not in ready):
            continue
        if len(set(live[:4])) == 1 or any(
            not any(t[0] in "2345678" for t in live[i::4]) for i in range(4)
        ):
            continue
        if 0 in ready or base._safe_opening(hands[0], live[-dealer % 4]):
            return hands, live, rest[70:] + dead
    raise ValueError("deal")


def generate(number):
    fmt, title, plan, winner = PLANS[number]
    rng = random.Random(12400 + number)
    scores = [25000] * 4
    events = [dict(type="start_game", id=0)]
    index = sticks = 0
    evidence = []
    for honba, seats in enumerate(plan):
        ready = tuple(map(int, seats))
        dealer = index % 4
        hands, live, dead = deal(rng, ready, dealer)
        # Build seat zero's sixth pair on the second draw, allowing an
        # ordinary decision before 090 starts tracking possible passed wins.
        exchange = None
        if 0 in ready:
            pos = 4 + (-dealer % 4)
            slot = next(i for i, t in enumerate(hands[0]) if t not in base.HONORS)
            source = next(i for i in range(12, 70) if live[i][:2] not in hands[0])
            live[pos], live[source] = live[source], live[pos]
            exchange = live[pos]
            hands[0][slot], live[pos] = exchange, hands[0][slot]
        evidence.append((hands, live, dead))
        events.append(dict(type="start_kyoku", bakaze="ES"[index // 4], kyoku=dealer+1,
                           oya=dealer, honba=honba, kyotaku=sticks, scores=scores.copy(),
                           dora_marker=dead[8], tehais=[hands[0]] + [["?"]*13 for _ in range(3)]))
        for turn, tile in enumerate(live):
            actor = (dealer + turn) % 4
            events.append(dict(type="tsumo", actor=actor, pai="?" if actor else tile))
            declare = ready and actor == ready[0] and 8 <= turn < 12
            if declare:
                events.append(dict(type="reach", actor=actor))
            swap = exchange is not None and actor == 0 and 4 <= turn < 8
            events.append(dict(type="dahai", actor=actor, pai=exchange if swap else tile,
                               tsumogiri=not swap))
            if declare:
                events.append(dict(type="reach_accepted", actor=actor))
                scores[actor] -= 1000
                sticks += 1
        n = len(ready)
        delta = [0]*4 if n in (0, 4) else [
            3000 // n if i in ready else -3000 // (4-n) for i in range(4)]
        scores = [s+d for s, d in zip(scores, delta)]
        events.extend([dict(type="ryukyoku", deltas=delta), dict(type="end_kyoku")])
        index += dealer not in ready

    if index != base.LENGTH[fmt] - 1:
        raise ValueError("all last")
    # 116 supplies a closed tanyao seven-pairs tsumo, inclusive of honba.
    finish = list(base._play(rng, index, len(plan), winner, scores))
    finish[0]["kyotaku"] = sticks
    finish[-2]["deltas"][winner] += sticks * 1000
    scores[winner] += sticks * 1000
    events.extend(finish)
    events.append(dict(type="end_game"))
    return dict(schema_version=1, synthetic=True, match_id=f"complex-124-{number:02}",
                format=fmt, title=title, theme="random", events=events,
                final_scores=scores, annotations=[]), evidence


if __name__ == "__main__":
    for number in PLANS:
        record, _ = generate(number)
        schema.validate(record)
        (MATCHES / (record["match_id"] + ".json")).write_bytes(codec.dumps(record))
        print(schema.inspect_record(record), record["final_scores"])
