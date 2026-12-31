"""Offline, draw/discard-only scenarios. Raw in-memory traces are for tests only."""
from dataclasses import dataclass

from src.decision import Decision
from src.domain import Request, State
from src.replay import Prefix, Replay
from src.rules.match import NextHand, Outcome, resolve
from src.state.memory import StrategyMemory, Summary
from .offline import Decisions
from .scenarios import ROOM, scenario


@dataclass(frozen=True)
class Turn:
    prefix: Prefix
    memory: Summary
    request: Request
    decision: Decision
    late: int


def snapshot(prefix):
    """Fold public events independently. StrategyMemory exposes only a summary."""
    data = prefix.opening.to_dict()
    data.update(remaining=70, riichi=[False] * 4, history_complete=True,
                rule_profile="synthetic")
    for event in prefix.events:
        payload = event.to_dict()["payload"]
        if event.kind == "draw":
            data["remaining"] -= 1
            if event.actor == data["self"]:
                data["draw"] = payload["tile"]
                data["hand"].append(data["draw"])
        elif event.kind == "discard":
            data["discards"][event.actor].append(payload)
            if event.actor == data["self"]:
                data["hand"].remove(payload["tile"])
                data["draw"] = None
        else:
            raise ValueError("unsupported_event")
    return State(data)


def simulate(match_format, match_id, rows=None, *, observe=None):
    """One isolated match. observe receives only the current projected checkpoint."""
    replay = Replay(match_id, 0, match_format)
    memory = StrategyMemory(match_id)
    decisions = Decisions()
    expected = NextHand("E", 1, 0, 0)
    scores = (25000,) * 4
    boundaries = []
    overrides = 0
    started = finished = False
    transition = pending = None
    try:
        for row in scenario(match_format) if rows is None else rows:
            kind = row["type"]
            prefix = replay.append(row)
            if kind == "start_game":
                started = True
                continue
            if not started:
                raise ValueError("missing_start")
            if kind == "end_game":
                if expected is not None:
                    raise ValueError("premature_end")
                finished = True
                continue
            summary = memory.update(prefix)
            if kind == "start_kyoku":
                s = prefix.opening
                if (NextHand(s.round_wind, s.round_number, s.dealer, s.honba) != expected
                        or tuple(s.scores) != scores or s.sticks != 0
                        or summary.changed != ("opening",)):
                    raise ValueError("boundary")
                actor = s.dealer
                turns = 0
                drawing = True
                continue
            if kind == "end_kyoku":
                if transition is None:
                    raise ValueError("missing_settlement")
                expected, scores = transition.next_hand, transition.scores
                boundaries.append(dict(hand=prefix.hand_id, wind=s.round_wind,
                                       number=s.round_number, honba=s.honba,
                                       action=transition.action, reason=transition.reason))
                transition = None
                continue
            if kind not in ("tsumo", "dahai", "hora") or row["actor"] != actor:
                raise ValueError("turn_order")
            if drawing != (kind == "tsumo"):
                raise ValueError("draw_order")
            if kind == "hora":
                delta = row["deltas"]
                if (actor == 0 or row["target"] != actor or len(delta) != 4
                        or any(type(d) is not int for d in delta) or sum(delta)
                        or delta[actor] <= 0 or any(d >= 0 for i, d in enumerate(delta) if i != actor)):
                    raise ValueError("settlement")
                settled = State(dict(s.to_dict(), scores=[x+y for x, y in zip(scores, delta)]))
                transition = resolve(settled, Outcome("win", winner=actor), ROOM)
                if transition.action == "unknown":
                    raise ValueError("unresolved")
            elif kind == "dahai":
                if actor == 0:
                    actual = prefix.events[-1].to_dict()["payload"]
                    if pending is not None and (pending.tile != actual["tile"]
                                                or pending.tsumogiri != actual["tsumogiri"]):
                        overrides += 1
                    pending = None
                actor = (actor + 1) % 4
                drawing = True
            else:
                drawing = False
                if actor == 0:
                    turns += 1
                    fault = {2: "late", 3: "cancel"}.get(turns) if prefix.hand_id == "1" else None
                    turn = Turn(prefix, summary, *decisions.draw(prefix, snapshot(prefix), fault))
                    pending = turn.decision.action
                    if observe:
                        observe(turn)
        if not finished:
            raise ValueError("missing_end")
        return dict(match_format=match_format, boundaries=boundaries, scores=scores,
                    overrides=overrides, metrics=decisions.metrics.report())
    finally:
        memory.close()
        if decisions.previous:
            decisions.scheduler.cancel(decisions.previous)
