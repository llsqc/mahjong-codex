"""Bounded, local strategy estimates. Never substitutes for a State or Reference."""
from collections import Counter
from dataclasses import dataclass, fields

from src.domain import Action, State, Tile
from src.mahjong.defense import opponents, visible_counts
from src.mahjong.scoring import score
from src.mahjong.shanten import from_state
from src.rules.match import phase


@dataclass(frozen=True, slots=True)
class Strategy:
    phase: str
    shanten: int
    targets: tuple[str, ...]
    links: tuple[tuple[str, str], ...]
    tsumo_estimate: tuple[int, int] | None
    threats: tuple[int, ...]
    genbutsu: tuple[tuple[int, tuple[str, ...]], ...]
    stance: str
    fold_at_shanten: int | None


@dataclass(frozen=True, slots=True)
class Summary:
    decision_id: str
    strategy: Strategy
    changed: tuple[str, ...]


def _points(state, distance):
    """Ordinary non-red self-draw scenarios at tenpai, excluding sticks."""
    me = state.self
    if (distance != 0 or len(state.hand) % 3 != 1 or state.riichi[me]
            or None in (state.dealer, state.round_wind, state.honba, state.sticks)
            or not state.dora_indicators or None in state.dora_indicators):
        return None
    visible = Counter()
    for tile, count in visible_counts(state).items():
        visible[Tile(tile).base] += count
    values = []
    for suit in "mpsz":
        for number in range(1, 8 if suit == "z" else 10):
            tile = f"{number}{suit}"
            if visible[tile] == 4:
                continue
            data = state.to_dict()
            data["hand"].append(tile)
            data["draw"] = tile
            win = Action(dict(id="estimate", kind="tsumo", target=me, tile=tile))
            result = score(State(data), win)
            if result:
                values.append(result.deltas[me])
    return (min(values), max(values)) if values else None


def _targets(state, counts, shape):
    groups = state.melds[state.self]
    closed = all(g["kind"] == "ankan" for g in groups)
    if state.riichi[state.self]:
        return ("riichi",)
    goals = []
    if shape.chiitoitsu == shape.minimum:
        goals.append("chiitoitsu")
    if shape.kokushi == shape.minimum:
        goals.append("kokushi")
    honors = {"5z", "6z", "7z"}
    if state.dealer is not None:
        honors.add(f"{1 + (state.self - state.dealer) % 4}z")
    if state.round_wind:
        honors.add(f"{1 + 'ESWN'.index(state.round_wind)}z")
    if any(counts[t] >= 2 for t in honors) or any(g["consumed"][0] in honors for g in groups):
        goals.append("yakuhai")
    if closed:
        if all(t[1] != "z" and t[0] not in "19" for t in counts) and all(
                g["consumed"][0][1] != "z" and g["consumed"][0][0] not in "19" for g in groups):
            goals.append("tanyao")
        goals.append("menzen_tsumo")
    return tuple(goals)


def _links(counts):
    # Discount links already covered by a sequence. Candidates may overlap.
    options = []
    for t, n in counts.items():
        if n >= 2:
            options.append((1, t, t))
        if t[1] == "z":
            continue
        for step in (1, 2):
            other = f"{int(t[0]) + step}{t[1]}"
            if other in counts:
                wide = step == 1 and t[0] != "1" and other[0] != "9"
                rank = int(t[0])
                completions = (rank - 1, rank + 2) if step == 1 else (rank + 1,)
                covered = any(f"{r}{t[1]}" in counts for r in completions)
                options.append((3 if covered else 0 if wide else 2, t, other))
    return tuple((a, b) for _, a, b in sorted(options)[:3])


def summarize(prefix, state, previous):
    shape = from_state(state)
    counts = Counter(Tile(t).base for t in state.hand)
    rivals = opponents(state)
    threats = tuple(o.actor for o in rivals if o.riichi)
    safe = tuple((o.actor, tuple(sorted(t for t in set(state.hand) if o.genbutsu(t))))
                 for o in rivals)
    locked = state.riichi[state.self]
    threshold = None if locked else (1 if len(threats) >= 2 else 2)
    stance = "locked" if locked else "build"
    if threats and not locked:
        stance = "fold" if shape.minimum >= threshold else "caution"
    strategy = Strategy(phase(state), shape.minimum, _targets(state, counts, shape),
                        _links(counts), _points(state, shape.minimum), threats,
                        safe, stance, threshold)
    changed = ("opening",) if previous is None else tuple(
        f.name for f in fields(strategy)
        if getattr(strategy, f.name) != getattr(previous.strategy, f.name))
    return Summary(prefix.decision_id, strategy, changed)
