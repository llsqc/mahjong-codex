"""Independent checks complementing TASK-115 and the 090 tracker."""
from collections import Counter
import json
import re

FORMATS = ("east_only", "hanchan")
CALLS = {"chi", "pon", "daiminkan", "ankan", "kakan"}


def require(condition, code):
    if not condition:
        raise ValueError(code)


def unique(pairs):
    obj = dict(pairs)
    require(len(obj) == len(pairs), "duplicate_key")
    return obj


def read(path):
    return json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique,
                      parse_constant=lambda _: require(False, "nonfinite"))


def layout(i):
    if i <= 10:
        return FORMATS[i > 5], "ordinary"
    return FORMATS[i % 2 == 0], ("defense", "meld", "placement", "disagreement", "special")[(i-11)//2]


def vector(values):
    require(isinstance(values, list) and len(values) == 4 and
            all(type(n) is int and n % 100 == 0 for n in values), "points")
    return values.copy()


def inspect(record):
    events = record["events"]
    require(record["synthetic"] is True and record["schema_version"] == 1 and
            events[0] == {"type": "start_game", "id": 0} and
            events[-1] == {"type": "end_game"}, "boundary")
    scores, sticks, honba, index = [25000]*4, 0, 0, 0
    hands = []
    active = False
    defense = meld = False
    length = dict(east_only=4, hanchan=8)[record["format"]]
    for seq, e in enumerate(events[1:-1], 2):
        kind, actor, tile = e["type"], e.get("actor"), e.get("pai")
        if kind == "start_kyoku":
            require(not active and vector(e["scores"]) == scores and e["kyotaku"] == sticks, "opening")
            actual = ("ESWN".index(e["bakaze"])*4 + e["kyoku"] - 1)
            if hands and draw:
                # Tenpai is hidden. A draw permits either continuation or rotation.
                require(actual in (index, index+1), "draw_rotation")
                index = actual
            require(actual == index and e["oya"] == index % 4 and e["honba"] == honba, "rotation")
            own, *hidden = e["tehais"]
            require(len(own) == 13 and hidden == [["?"]*13]*3, "hands")
            seen = Counter([*own, e["dora_marker"]])
            last_round = index
            active, draw, winners, ready = True, False, set(), set()
            hands.append([])
        else:
            require(active, "outside_hand")
            if kind == "end_kyoku":
                require(draw or winners, "missing_result")
                active = False
                if not draw:
                    repeat = index % 4 in winners
                    honba = honba+1 if repeat else 0
                    index += int(not repeat)
                else:
                    honba += 1
                continue
            require(not draw and (not winners or kind == "hora"), "after_result")
            if actor == 0 and kind in ("tsumo", "chi", "pon"):
                hands[-1].append(seq)
            if kind == "reach_accepted":
                require(actor not in ready and scores[actor] >= 1000, "reach")
                scores[actor] -= 1000
                sticks += 1
                ready.add(actor)
                defense |= len(ready - {0}) >= 2
            elif kind in ("hora", "ryukyoku"):
                draw = kind == "ryukyoku"
                delta = vector(e["deltas"])
                require(sum(delta) == (0 if draw else sticks*1000), "pool")
                if not draw:
                    require(actor not in winners and delta[actor] > sticks*1000 and
                            all(x <= 0 for j, x in enumerate(delta) if j != actor), "winner")
                    target = e["target"]
                    if actor == target:
                        require(all(x < 0 for j, x in enumerate(delta) if j != actor), "tsumo")
                    else:
                        require(delta[target] < 0 and all(x == 0 for j, x in enumerate(delta)
                                if j not in (actor, target)), "ron")
                    winners.add(actor)
                    sticks = 0
                    if actor and actor == e["target"] and tile not in (None, "?"):
                        seen[tile] += 1
                scores = [a+b for a, b in zip(scores, delta)]
            elif kind == "tsumo":
                if actor == 0:
                    seen[tile] += 1
                else:
                    require(tile == "?", "hidden_draw")
            elif kind == "dahai" and actor:
                seen[tile] += 1
            elif kind in CALLS:
                meld |= kind in ("chi", "pon", "daiminkan", "kakan")
                if actor:
                    seen.update([tile] if kind == "kakan" else e["consumed"])
            elif kind == "dora":
                seen[e["dora_marker"]] += 1
        for code, n in seen.items():
            require(re.fullmatch(r"[1-9][mps]|5[mps]r|[ESWNPFC]", code) and
                    n <= (1 if code.endswith("r") else 3 if code.startswith("5") else 4), "tile_limit")
    require(not active and len(hands) >= length and last_round >= length-1 and all(hands), "incomplete")
    require(not sticks and scores == vector(record["final_scores"]) and sum(scores) == 100000, "final")
    require(record["theme"] != "defense" or defense, "defense")
    require(record["theme"] != "meld" or meld, "meld")
    return hands


def notes(record, annotations):
    require(isinstance(annotations, list), "annotations")
    kinds = set()
    for note in annotations:
        seq, kind = note["seq"], note["kind"]
        require(type(seq) is int and 1 <= seq <= len(record["events"]) and
                kind in ("highlight", "decision", "fault") and
                isinstance(note["text"], str) and note["text"].strip() and
                set(note) <= {"seq", "kind", "text", "akagi", "codex", "actual"}, "note")
        for key in ("akagi", "codex", "actual"):
            value = note.get(key)
            require(value is None or isinstance(value, str) and value.strip(), "action")
        if kind == "decision":
            trigger = record["events"][seq-1]
            require(trigger["type"] not in ("start_game", "end_game", "end_kyoku"), "trigger")
        kinds.add(kind)
    require("highlight" in kinds, "highlight")
    if record["theme"] == "disagreement":
        require(any(n["kind"] == "decision" and n.get("akagi") and n.get("codex") and
                    n["akagi"] != n["codex"] for n in annotations), "disagreement")
    if record["theme"] == "special":
        require("fault" in kinds, "fault")


def compare(hands, events, result):
    require("error" not in result and result["count"] == len(events), "replay")
    decisions = set(result["decisions"])
    require(all(decisions.intersection(hand) for hand in hands), "decision_window")
