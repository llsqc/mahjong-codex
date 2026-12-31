"""TASK-123. Private wall indices never enter the visible MJAI stream."""
import importlib.util
from pathlib import Path
import random

HERE = Path(__file__).resolve().parent


def dependency(number, name):
    path = HERE.parent / f"TASK-{number}" / f"{name}.py"
    spec = importlib.util.spec_from_file_location("kan123_" + name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


base = dependency(116, "generate")
schema = dependency(115, "schema")
codec = dependency(119, "record_io")
NAMES = {"ankan": "暗杠", "daiminkan": "大明杠", "kakan": "加杠"}


def slots(dealer):
    return [(dealer + i) % 4 for size in (4, 4, 4, 1) for i in range(4) for _ in range(size)]


def layout(rng, dealer, kind):
    a, b, c = rng.sample("mps", 3)
    dragon = rng.choice("PFC")
    marker = {"P": "C", "F": "P", "C": "F"}[dragon]
    # Three sequences across suits, a pair and the dragon quad. Keep 8c
    # in the first replacement slot and 9c in the live wall for tsumo.
    hand = [n+a for n in "234"] + [n+b for n in "67822"] + ["7"+c, "N"]
    hand += [dragon]*3 if kind != "kakan" else [dragon, dragon, "W"]
    if kind == "ankan":
        hand[5] = "W"  # Delay tenpai until the next ordinary draw.
    rng.shuffle(hand)
    claims = dict(zip([i for i, seat in enumerate(slots(dealer)) if seat == 0], hand))
    claims.update({130: "E", 128: marker, 135: "8"+c})
    target = 0 if kind == "ankan" else rng.randint(dealer, 3)
    first = 52 + (target-dealer) % 4 + 4*rng.randint(1, 3)
    claims[first] = dragon
    last = first
    if kind == "kakan":
        last += 4
        claims[last] = dragon
    if kind == "ankan":
        last += 4
        claims[last] = "8"+b
    claims[last+4] = "9"+c
    pool = list(base.TILES)
    for tile in claims.values():
        pool.remove(tile)
    rng.shuffle(pool)
    wall = [claims[i] if i in claims else pool.pop() for i in range(136)]
    return wall, first, target


def play(rng, index, kind, scores):
    dealer = index % 4
    wall, first, target = layout(rng, dealer, kind)
    hand = [wall[i] for i, seat in enumerate(slots(dealer)) if seat == 0]
    events = [dict(type="start_kyoku", bakaze="ES"[index//4], kyoku=dealer+1,
                   oya=dealer, scores=scores.copy(), honba=0, kyotaku=0,
                   dora_marker=wall[130], tehais=[hand] + [["?"]*13 for _ in range(3)])]

    def draw(seat, tile):
        events.append(dict(type="tsumo", actor=seat, pai=tile if seat == 0 else "?"))

    def discard(seat, tile, drawn=True):
        events.append(dict(type="dahai", actor=seat, pai=tile, tsumogiri=drawn))

    def circuit(pos):
        for seat in range(1, 4):
            draw(seat, wall[pos+seat])
            discard(seat, wall[pos+seat])
        draw(0, wall[pos+4])

    for pos in range(52, first):
        seat = (dealer+pos-52) % 4
        draw(seat, wall[pos])
        discard(seat, wall[pos])
    tile = wall[first]
    draw(target, tile)
    if kind == "ankan":
        events.append(dict(type=kind, actor=0, consumed=[tile]*4))
    else:
        discard(target, tile)
        if kind == "daiminkan":
            events.append(dict(type=kind, actor=0, target=target, pai=tile, consumed=[tile]*3))
        else:
            events.append(dict(type="pon", actor=0, target=target, pai=tile, consumed=[tile]*2))
            discard(0, "W", False)
            circuit(first)
            first += 4
            events.append(dict(type=kind, actor=0, pai=wall[first], consumed=[tile]*3))
    events.append(dict(type="dora", dora_marker=wall[128]))
    draw(0, wall[135])
    discard(0, "N", False)
    circuit(first)
    if kind == "ankan":
        discard(0, "W", False)
        first += 4
        circuit(first)
    # Dragon + four dora. Closed self-draw adds one han for ankan.
    unit = 3000 if kind == "ankan" else 2000
    delta = [4*unit] + [-unit*(1+(i == dealer)) for i in range(1, 4)]
    events.append(dict(type="hora", actor=0, target=0, pai=wall[first+4], deltas=delta))
    events.append(dict(type="end_kyoku"))
    scores[:] = [s+d for s, d in zip(scores, delta)]
    return events, wall


def generate(number):
    rng = random.Random(12300 + number)
    fmt = "east_only" if number <= 2 else "hanchan"
    scores = [25000]*4
    events = [dict(type="start_game", id=0)]
    notes, evidence = [], {}
    winners = [1] if number <= 2 else [1, 2, 3, 1, 2]
    for index, winner in enumerate(winners):
        # Reproduce 116's accepted deal without advancing its RNG.
        probe = random.Random(0)
        probe.setstate(rng.getstate())
        dealer = index % 4
        while True:
            wall, hands, _, _ = base._wall(probe, dealer, winner)
            if base._safe_opening(hands[0], wall[52 + (-dealer) % 4]):
                evidence[len(events)+1] = wall
                break
        events.extend(base._play(rng, index, 0, winner, scores))
    orders = (("ankan", "kakan", "daiminkan"), ("daiminkan", "ankan", "kakan"),
              ("kakan", "daiminkan", "ankan"), ("ankan", "daiminkan", "kakan"))
    for index, kind in enumerate(orders[number-1], len(winners)):
        part, wall = play(rng, index, kind, scores)
        evidence[len(events)+1] = wall
        seq = len(events)+1+next(i for i, e in enumerate(part) if e["type"] == kind)
        notes.append(dict(seq=seq, kind="highlight", text=NAMES[kind]+"后翻杠宝牌，岭上补摸后切北"))
        events.extend(part)
    events.append(dict(type="end_game"))
    title = ("东风" if number <= 2 else "半庄") + "三杠演练" + "一二三四"[number-1]
    return dict(schema_version=1, synthetic=True, match_id=f"complex-123-{number:02}",
                format=fmt, title=title, theme="random", events=events,
                annotations=notes, final_scores=scores), evidence


if __name__ == "__main__":
    for number in range(1, 5):
        record, _ = generate(number)
        print(schema.inspect_record(record), record["final_scores"])
        (HERE / "matches" / (record["match_id"]+".json")).write_bytes(codec.dumps(record))
