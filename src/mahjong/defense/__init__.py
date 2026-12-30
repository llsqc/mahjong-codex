"""Visible evidence for ron defense, restricted to the current hand."""
from collections import Counter
from collections.abc import Iterable
from dataclasses import dataclass

from src.domain import Action, Event, Fact, State, Tile, event_prefix


@dataclass(frozen=True, slots=True)
class Opponent:
    actor: int
    riichi: bool | None
    river: tuple[str, ...]  # Physical codes, including called discards.
    discarded: frozenset[str]  # Base kinds, including known meld sources.
    passed: frozenset[str]  # Closed discard windows after confirmed riichi.
    meld_count: int

    def genbutsu(self, tile: str) -> bool:
        """False means unproven. No suji, wall or probability inference."""
        base = Tile(tile).base
        return base in self.discarded or base in self.passed


def _after_riichi(state, rivers, flags, events):
    prefix = event_prefix(events, state.self)
    passed = [set() for _ in range(4)]
    if not prefix or getattr(state, "history_complete", None) is not True:
        return passed

    # A pass by one seat does not close the response window for all seats.
    active = set()
    seen = [[] for _ in range(4)]
    pending = None
    for event in prefix:
        if event.kind in ("ron", "tsumo"):
            raise ValueError("finished_hand")
        if event.kind == "pass":
            continue
        if pending is not None:
            source, code, caller = pending
            if event.kind in ("chi", "pon", "daiminkan"):
                if (event.payload["target"], event.payload["tile"], event.actor) != (source, code, caller):
                    raise ValueError("call_mismatch")
            elif caller is not None or event.kind not in ("draw", "discard", "riichi"):
                raise ValueError("call_mismatch")
            base = Tile(code).base
            for actor in active - {source}:
                passed[actor].add(base)
            pending = None
        elif event.kind in ("chi", "pon", "daiminkan"):
            raise ValueError("missing_discard")
        if event.kind in ("discard", "riichi"):
            actor = event.actor
            code = event.payload["tile"]
            index = len(seen[actor])
            if index >= len(rivers[actor]) or rivers[actor][index] != code:
                raise ValueError("river_mismatch")
            entry = state.discards[actor][index]
            caller = None if isinstance(entry, str) else entry.get("called_by")
            seen[actor].append(code)
            pending = actor, code, caller
            if event.kind == "riichi":
                if actor in active or flags[actor] is False:
                    raise ValueError("riichi_conflict")
                if flags[actor] is True:
                    active.add(actor)

    if any(tuple(row) != river for row, river in zip(seen, rivers)):
        raise ValueError("river_mismatch")
    return passed


def opponents(state: State, events: Iterable[Event] = ()) -> tuple[Opponent, ...]:
    """Supply same-hand events through the snapshot, or omit for snapshot only."""
    flags = getattr(state, "riichi", None) or (None,) * 4
    rivers = [tuple(d if isinstance(d, str) else d["tile"] for d in row)
              for row in state.discards]
    discarded = [{Tile(code).base for code in row} for row in rivers]
    for groups in state.melds:
        for group in groups:
            if group["kind"] == "ankan":
                continue
            # Kakan carries the original provider but not the original red identity.
            code = group["consumed"][0] if group["kind"] == "kakan" else group["tile"]
            discarded[group["target"]].add(Tile(code).base)
    passed = _after_riichi(state, rivers, flags, events)
    return tuple(Opponent(i, flags[i], rivers[i], frozenset(discarded[i]),
                          frozenset(passed[i]), len(state.melds[i]))
                 for i in range(4) if i != state.self)


def visible_counts(state: State) -> Counter[str]:
    """Known physical codes only. Draw is in hand and called tiles are in melds."""
    counts = Counter(t for t in (*state.hand, *state.dora_indicators) if t is not None)
    for row in state.discards:
        for entry in row:
            if isinstance(entry, str):
                counts[entry] += 1
            elif entry.get("called_by") is None:
                counts[entry["tile"]] += 1
    for groups in state.melds:
        for group in groups:
            counts.update(group["consumed"])
            if group["kind"] != "ankan":
                counts[group["tile"]] += 1
    return counts


def defense_facts(state: State, actions: Iterable[Action],
                  events: Iterable[Event] = ()) -> dict[str, Fact]:
    """One v1 fact per discard/riichi candidate and opponent."""
    players = opponents(state, events)
    visible = Counter()
    for tile, count in visible_counts(state).items():
        visible[Tile(tile).base] += count
    facts = {}
    ids = set()
    for action in actions:
        state.validate_action(action)
        if action.id in ids:
            raise ValueError("duplicate_action_id")
        ids.add(action.id)
        if action.kind not in ("discard", "riichi"):
            continue
        base = Tile(action.tile).base
        for player in players:
            if base in player.discarded:
                reason = "现物（该家曾舍同种牌）"
            elif base in player.passed:
                reason = "现物（该家立直后同种牌已通过）"
            else:
                reason = "未确认现物"
            status = {True: "已立直", False: "未立直", None: "立直未知"}[player.riichi]
            text = (f"舍{action.tile}，同种牌已知可见{visible[base]}张（含手牌）。"
                    f"对座位{player.actor}（{status}）{reason}。")
            facts[f"defense.{player.actor}.{action.id}"] = Fact(dict(
                actor=player.actor, action_id=action.id, precision="exact", text=text))
    return facts
