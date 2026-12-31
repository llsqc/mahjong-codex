"""Run from the repository root with python -B -m tests.TASK-068.bench."""
from statistics import median
from time import perf_counter_ns

from benchmarks.quality.__main__ import ROOM, legal_actions
from benchmarks.quality.cases import cases
from src.codex_client.client import _params
from src.codex_client.compact import serialize, verify
from src.decision.endgame import compare
from src.decision.facts import collect
from src.domain import Request, State
from src.mahjong.scoring import Events


def sample(case):
    state = State(case.state)
    moves = legal_actions(state, case.payer)
    facts = collect(state, moves, (), Events())
    facts.update(compare(state, moves, ROOM, "争一", scoring=Events()).v1_facts())
    first = moves[-1].id
    ref = dict(decision_id=case.decision_id, action_id=first, ranked=[first],
               probabilities={first: 0.375})
    request = Request(dict(schema_version=1, decision_id=case.decision_id, mode="deep",
                           play_style="safe", state=case.state, facts=facts, akagi=ref,
                           actions=[a.to_dict() for a in moves]))
    return request, legal_actions(state, case.payer)


def measure(fn):
    for _ in range(10):
        fn()
    durations = []
    for _ in range(200):
        start = perf_counter_ns()
        fn()
        durations.append(perf_counter_ns() - start)
    return round(median(durations) / 1000, 1)


def main():
    print("id actions facts original_B chosen_B saved original_us chosen_us verify_us")
    for case in cases():
        if case.name not in ("red", "narrow", "direct"):
            continue
        req, legal = sample(case)
        raw = lambda: serialize(req, legal)
        packed = lambda: serialize(req, legal, compact=True)
        original, text = raw(), packed()
        if original != _params(req, "offline")["input"][0]["text"]:
            raise ValueError("baseline")
        check = lambda: verify(text, req, legal)
        check()
        before, after = len(original.encode()), len(text.encode())
        print(case.decision_id, len(legal), len(req.facts), before, after,
              f"{1-after/before:.2%}", measure(raw), measure(packed), measure(check))


if __name__ == "__main__":
    main()
