"""Run from repository root with the command in the TASK-016 report."""
from random import Random
from statistics import median, quantiles
from time import perf_counter_ns

from src.mahjong.shanten import _suit, calculate


def measure(label, hands):
    times = []
    values = []
    for hand in hands:
        start = perf_counter_ns()
        values.append(calculate(hand).minimum)
        times.append((perf_counter_ns() - start) / 1000)
    p95 = quantiles(times, n=100, method="inclusive")[94]
    print(f"{label} n={len(times)} total={sum(times)/1000:.2f}ms "
          f"median={median(times):.2f}us p95={p95:.2f}us sum={sum(values)}")
    return values


if __name__ == "__main__":
    wall = [f"{n}{s}" for s in "mpsz" for n in range(1, 8 if s == "z" else 10)
            for _ in range(4)]
    for suit in "mps":
        wall[wall.index("5" + suit)] = "0" + suit
    rng = Random(16)
    hands = [rng.sample(wall, 13 + i % 2) for i in range(1000)]
    _suit.cache_clear()
    first = measure("first", hands)
    if measure("repeat", hands) != first:
        raise RuntimeError("inconsistent results")
    hand = hands[1]
    candidates = [hand[:i] + hand[i+1:] for i in range(len(hand))]
    measure("discards", candidates * 100)
