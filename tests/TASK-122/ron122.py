"""Deterministic, closed-hand single ron fixtures. Only public events are exported."""
from collections import Counter
import importlib.util
from pathlib import Path
import random

HERE = Path(__file__).resolve().parent


def load(task, name):
    path = HERE.parent / f"TASK-{task}" / f"{name}.py"
    spec = importlib.util.spec_from_file_location("ron122_" + name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


base = load(116, "generate")
codec = load(119, "record_io")
# (winner, discarder), including one dealer repeat per match.
PLANS = (
    [(0, 2), (1, 0), (0, 3), (3, 1), (0, 2)],
    [(2, 0), (1, 3), (2, 1), (0, 3), (2, 3)],
    [(3, 1), (0, 2), (2, 0), (3, 2), (1, 0),
     (3, 0), (3, 2), (0, 1), (2, 1)],
    [(1, 2), (2, 0), (0, 3), (3, 2), (1, 0),
     (2, 3), (0, 2), (1, 3), (1, 2)],
)


def slots(dealer):
    return [(dealer+i) % 4 for n in (4, 4, 4, 1) for i in range(4) for _ in range(n)]


def deal(wall, dealer):
    hands = [[] for _ in range(4)]
    for seat, tile in zip(slots(dealer), wall):
        hands[seat].append(tile)
    return hands


def build(rng, dealer, winner, payer):
    # Five pairs and three singles, no sequence or triplet. On the last
    # winner draw, pair one single, discard another, wait on the third.
    ranks = [f"{n}{s}" for n in (2, 3, 7, 8) for s in "mps"]
    *pairs, pickup, junk, wait = rng.sample(ranks, 8)
    opening = pairs * 2 + [pickup, junk, wait]
    rng.shuffle(opening)
    ready = 52 + (winner-dealer) % 4 + 4*rng.randint(4, 12)
    last = ready + (payer-winner) % 4
    fixed = dict(zip((i for i, a in enumerate(slots(dealer)) if a == winner), opening))
    fixed.update({ready: pickup, last: wait, 130: rng.choice(base.HONORS)})
    pool = list(base.TILES)
    for tile in fixed.values():
        pool.remove(tile)
    while True:
        rng.shuffle(pool)
        rest = iter(pool)
        wall = [fixed[i] if i in fixed else next(rest) for i in range(136)]
        if wait in wall[ready-4:51:-4] or wait in wall[ready+1:last]:
            continue
        if winner and not base._safe_opening(deal(wall, dealer)[0], wall[52 + (-dealer) % 4]):
            continue
        if len(set(wall[52:56])) > 1:
            return wall, ready, last, junk


def generate(number):
    rng = random.Random(12200 + number)
    scores = [25000]*4
    events = [dict(type="start_game", id=0)]
    walls = []
    index = honba = 0
    for winner, payer in PLANS[number-1]:
        dealer = index % 4
        wall, ready, last, junk = build(rng, dealer, winner, payer)
        walls.append(wall)
        hands = deal(wall, dealer)
        events.append(dict(type="start_kyoku", bakaze="ES"[index//4], kyoku=dealer+1,
                           oya=dealer, honba=honba, kyotaku=0, scores=scores.copy(),
                           dora_marker=wall[130], tehais=[hands[0][:]] + [["?"]*13 for _ in range(3)]))
        for pos in range(52, last+1):
            seat = (dealer+pos-52) % 4
            tile = wall[pos]
            events.append(dict(type="tsumo", actor=seat, pai="?" if seat else tile))
            hand = hands[seat]
            hand.append(tile)
            drop = 13
            if pos == ready:
                drop = hand.index(junk)
            elif seat != winner and 56 <= pos < ready and rng.random() < .45:
                drop = rng.randrange(13)
            events.append(dict(type="dahai", actor=seat, pai=hand.pop(drop), tsumogiri=drop == 13))
        points = (4800 if dealer == winner else 3200) + 300*honba
        delta = [0]*4
        delta[winner], delta[payer] = points, -points
        events.extend([dict(type="hora", actor=winner, target=payer, pai=wall[last], deltas=delta),
                       dict(type="end_kyoku")])
        scores = [x+y for x, y in zip(scores, delta)]
        if winner == dealer:
            honba += 1
        else:
            index += 1
            honba = 0
    events.append(dict(type="end_game"))
    record = dict(schema_version=1, synthetic=True, match_id=f"complex-122-{number:02}",
                  format="east_only" if number <= 2 else "hanchan",
                  title=("东风战" if number <= 2 else "半庄战") + "荣和演练" + "一二三四"[number-1],
                  theme="random", events=events, final_scores=scores, annotations=[])
    return record, walls


if __name__ == "__main__":
    for n in range(1, 5):
        record, _ = generate(n)
        (HERE / "matches" / (record["match_id"] + ".json")).write_bytes(codec.dumps(record) + b"\n")
        print(record["match_id"], len(record["events"]), record["final_scores"])
