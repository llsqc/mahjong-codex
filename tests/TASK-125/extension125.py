"""Deterministic synthetic extension matches. Private evidence stays outside v1."""
from importlib.util import module_from_spec, spec_from_file_location
from pathlib import Path
from random import Random

HERE = Path(__file__).resolve().parent
OUT = HERE / "matches"


def dependency(number, name):
    spec = spec_from_file_location(name, HERE.parent / f"TASK-{number}" / f"{name}.py")
    module = module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


regular = dependency(117, "showcase117")
extra = dependency(116, "generate")
codec = dependency(119, "record_io")
CASES = (
    ("east_only", 103, (3,), "南一逆转"),
    ("east_only", 239, (1, 0), "南二夺首"),
    ("hanchan", 300, (1,), "西一逆转"),
    ("hanchan", 404, (3, 0), "西二夺首"),
)


def build(number):
    fmt, seed, winners, title = CASES[number-1]
    rng = Random(seed)
    scores = [25000]*4
    events = [dict(type="start_game", id=0)]
    ledger = []
    notes = []
    length = extra.LENGTH[fmt]
    for index in range(length):
        for _ in range(2000):
            winner = (index + rng.randint(1, 3)) % 4
            made = regular.deal(rng, fmt, index, 0, scores, winner, "normal")
            if made:
                break
        else:
            raise ValueError("deal")
        hand, scores, result = made
        events.extend(hand)
        ledger.append((len(events)-1, result.han, result.fu, list(result.deltas)))

    notes.append(dict(seq=len(events)-1, kind="highlight",
                      text=f"末局结算后无人达到三万点，进入{title[0]}场。"))
    for offset, winner in enumerate(winners):
        # 116 uses the index for dealer and wind only. Honor indicators
        # cannot affect the all-simple seven pairs, even in the West round.
        hand = list(extra._play(rng, offset, 0, winner, scores))
        hand[0]["bakaze"] = "ESW"[length//4]
        events.extend(hand)
        ledger.append((len(events)-1, 4, 25, hand[-2]["deltas"].copy()))
        message = "仍不足三万，继续轮庄。" if max(scores) < 30000 else "逆转登顶，比赛结束。"
        notes.append(dict(seq=len(events)-1, kind="highlight",
                          text=f"座{winner}自摸，{message}"))
    events.append(dict(type="end_game"))
    return dict(schema_version=1, synthetic=True, match_id=f"complex-125-{number:02}",
                format=fmt, title=title, theme="random", events=events,
                final_scores=scores, annotations=notes), ledger


if __name__ == "__main__":
    for number in range(1, len(CASES)+1):
        record, ledger = build(number)
        data = codec.dumps(record)
        (OUT / (record["match_id"]+".json")).write_bytes(data)
        print(number, len(record["events"]), record["final_scores"])
        for seq, han, fu, delta in ledger:
            print(seq, record["events"][seq-1]["actor"], han, fu, delta)
