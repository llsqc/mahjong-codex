"""Offline four-player fixtures. Only generate() projects the private wall to v1."""
import argparse
from collections import Counter
import json
import random

LENGTH = {"east_only": 4, "hanchan": 8}
HONORS = "ESWNPFC"
TILES = tuple(
    f"{rank}{suit}" + ("r" if rank == 5 and copy == 0 else "")
    for suit in "mps" for rank in range(1, 10) for copy in range(4)
) + tuple(HONORS * 4)


def _wall(rng, dealer, winner):
    # Four 4-tile packets per sweep, three sweeps, then one per player.
    order = [(dealer + i) % 4 for i in range(4)]
    slots = [seat for size in (4, 4, 4, 1) for seat in order for _ in range(size)]
    opening = [i for i, seat in enumerate(slots) if seat == winner]
    rng.shuffle(opening)
    # No 5 and no sequence, so the only decomposition is seven pairs.
    pairs = rng.sample([f"{n}{s}" for s in "mps" for group in ((2, 3, 4), (6, 7, 8))
                        for n in rng.sample(group, 2)], 7)
    missing = rng.randint(3, 5)
    turns = rng.randint(5, 15)
    draws = [52 + (winner - dealer) % 4 + 4*i for i in range(turns)]
    pickups = sorted(rng.sample(draws[:-1], missing - 1)) + [draws[-1]]
    claims = dict(zip(opening, pairs + pairs[missing:]))
    claims.update(zip(pickups, pairs[:missing]))
    claims[130] = rng.choice(HONORS)  # third stack from the end, dead wall
    pool = list(TILES)
    for tile in claims.values():
        pool.remove(tile)
    rng.shuffle(pool)
    # Reserve the winning tiles before dealing anybody else's hand.
    wall = [claims[i] if i in claims else pool.pop() for i in range(136)]
    hands = [[] for _ in range(4)]
    for i, seat in enumerate(slots):
        hands[seat].append(wall[i])
    junk = [wall[i] for i in opening[14-missing:]]
    return wall, hands, pickups, junk


def _settle(dealer, winner, honba):
    # Closed tsumo + tanyao + chiitoitsu = 4 han, 25 fu, base 1600.
    delta = [-(3200 if dealer in (winner, seat) else 1600) - 100*honba
             for seat in range(4)]
    delta[winner] -= sum(delta)
    return delta


def _safe_opening(hand, draw):
    # Three isolated singles exclude normal and seven-pair tenpai before
    # seat zero draws (090 otherwise may mark passed-win history unknown).
    # Keep at least three singles after any first discard and avoid kan buttons.
    counts = Counter(t[:2] for t in hand + [draw])
    outside = sum(t in HONORS or t[0] in "19" for t in counts)
    isolated = sum(n == 1 and (t in HONORS or not any(
        f"{int(t[0])+d}{t[1]}" in counts for d in (-2, -1, 1, 2)))
        for t, n in counts.items())
    return outside <= 8 and isolated >= 4 and max(counts.values()) < 4


def _play(rng, index, honba, winner, scores):
    dealer = index % 4
    while True:
        wall, hands, pickups, junk = _wall(rng, dealer, winner)
        if _safe_opening(hands[0], wall[52 + (-dealer) % 4]):
            break
    yield dict(type="start_kyoku", bakaze="ES"[index//4], kyoku=dealer+1,
               oya=dealer, honba=honba, kyotaku=0, scores=scores.copy(),
               dora_marker=wall[130], tehais=[hands[0].copy()] + [["?"]*13 for _ in range(3)])
    for pos in range(52, pickups[-1]+1):
        actor = (dealer + pos - 52) % 4
        tile = wall[pos]
        hand = hands[actor]
        hand.append(tile)
        yield dict(type="tsumo", actor=actor, pai=tile if actor == 0 else "?")
        if pos == pickups[-1]:
            if sorted(Counter(hand).values()) != [2]*7:
                raise ValueError("invalid winning hand")
            delta = _settle(dealer, winner, honba)
            scores[:] = [s+d for s, d in zip(scores, delta)]
            yield dict(type="hora", actor=actor, target=actor, pai=tile, deltas=delta)
            yield dict(type="end_kyoku")
            return
        if actor == winner:
            drop = hand.index(junk.pop()) if pos in pickups else 13
        else:
            drop = rng.randrange(13) if rng.random() < 0.4 else 13
        # Do not trigger a four-winds abort on the opening circuit.
        if pos == 52:
            wind = hand[drop] if hand[drop] in "ESWN" else None
        elif pos < 56 and hand[drop] != wind:
            wind = None
        elif 54 <= pos < 56 and wind and actor != winner:
            wind = None
            drop = next(i for i, t in enumerate(hand) if t != wind)
        yield dict(type="dahai", actor=actor, pai=hand.pop(drop), tsumogiri=drop == 13)


def generate(seed, format):
    """Return a fresh JSON-compatible record for an unsigned 64-bit seed."""
    if type(seed) is not int or not 0 <= seed < 2**64:
        raise ValueError("seed must be uint64")
    if format not in LENGTH:
        raise ValueError("unsupported format")
    rng = random.Random(seed + (2**64 if format == "hanchan" else 0))
    leader = rng.randrange(4)
    repeat = rng.choice([True, False])
    scores = [25000]*4
    events = [dict(type="start_game", id=0)]
    for index in range(LENGTH[format]):
        dealer = index % 4
        # A single optional first-wind repeat, never an all-last dealer win.
        honba = int(repeat and index == 0)
        if honba:
            events.extend(_play(rng, index, 0, dealer, scores))
        winner = leader
        if dealer == leader or (index >= 4 and index % 2 and rng.randrange(2)):
            winner = (dealer + rng.randint(1, 3)) % 4
        events.extend(_play(rng, index, honba, winner, scores))
    events.append(dict(type="end_game"))
    return dict(schema_version=1, synthetic=True,
                match_id=f"random-{format.replace('_', '-')}-{seed}",
                format=format, title="合成东风战" if format == "east_only" else "合成半庄战",
                theme="random", events=events, final_scores=scores, annotations=[])


def statistics(count):
    totals = Counter()
    for i in range(count):
        fmt = ("east_only", "hanchan")[i % 2]
        record = generate(i//2, fmt)
        totals[fmt] += 1
        totals["events"] += len(record["events"])
        totals["hands"] += sum(e["type"] == "hora" for e in record["events"])
        if sum(record["final_scores"]) != 100000 or max(record["final_scores"]) < 30000:
            raise ValueError(record["match_id"])
    return dict(totals)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--count", type=int, default=1000)
    args = parser.parse_args()
    if args.count < 1:
        parser.error("count must be positive")
    print(json.dumps(statistics(args.count)))
