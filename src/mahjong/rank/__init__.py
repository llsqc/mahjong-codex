"""Single-win placement projections. Scores are pre-payment, net of deposits."""
from dataclasses import dataclass
from types import SimpleNamespace

from src.domain import Action, State
from src.domain.core import check, integer
from src.mahjong.scoring import Score, _basic, _payments
from src.rules.match import Outcome, Rules, Transition, phase, resolve


@dataclass(frozen=True)
class Projection:
    basic: int
    deltas: tuple[int, ...]  # payment only, including honba
    before: int             # self's one-based place
    after: int
    transition: Transition  # scores and ranking after awarding sticks

    @property
    def gain(self) -> int:
        return self.before - self.after


@dataclass(frozen=True)
class Scenario:
    winner: int
    discarder: int | None  # None means tsumo
    results: tuple[Projection, ...]  # ascending basic points

    def minimum(self, place: int, *, final=False) -> Projection | None:
        """First tested payment reaching this place or better, optionally ending play."""
        integer(place, 1, 4)
        return next((p for p in self.results if p.after <= place
                     and (not final or p.transition.action == "end")), None)

    @property
    def max_hold(self) -> Projection | None:
        """Largest tested win that leaves self no worse off in placement."""
        return next((p for p in reversed(self.results) if p.gain >= 0), None)

    @property
    def first_drop(self) -> Projection | None:
        return next((p for p in self.results if p.gain < 0), None)


def _require_snapshot(state):
    check(None not in (state.dealer, state.honba, state.sticks, *state.scores),
          "unknown_snapshot")
    check(phase(state) != "unknown", "unknown_calendar")


def _project(state, rules, winner, basic, deltas):
    data = state.to_dict()
    data["scores"] = [a + b for a, b in zip(state.scores, deltas)]
    result = resolve(State(data), Outcome("win", winner), rules)
    check(result.action != "unknown", result.reason)
    order = sorted(rules.tie_order, key=state.scores.__getitem__, reverse=True)
    before = order.index(state.self) + 1
    return Projection(basic, deltas, before, result.ranking.index(state.self) + 1, result)


def settle(state: State, rules: Rules, action: Action, score: Score) -> Projection:
    """Apply TASK-019's result for self from this same snapshot exactly once."""
    _require_snapshot(state)
    state.validate_action(action)
    check(action.kind in ("ron", "tsumo") and isinstance(score, Score), "win_required")
    integer(score.basic, 1)
    check(score.pot == state.sticks * 1000 and
          score.deltas == _payments(state, action, score.basic), "payment_mismatch")
    return _project(state, rules, state.self, score.basic, score.deltas)


def _ladder(tsumo):
    # Conventional payment table through single yakuman, not hand feasibility.
    values = {_basic(han, fu, 0) for han in range(1, 5) for fu in range(30, 111, 10)}
    for han in range(2, 5):
        values.add(_basic(han, 25, 0))
        if tsumo:
            values.add(_basic(han, 20, 0))
    return sorted(values | {_basic(han, 0, 0) for han in (5, 6, 8, 11, 13)})


def scenarios(state: State, rules: Rules, *, basics=None) -> tuple[Scenario, ...]:
    """All four tsumos and twelve rons. Optional positive basic points replace the table."""
    _require_snapshot(state)
    if basics is not None:
        basics = sorted({integer(value, 1) for value in basics})
        check(basics, "empty_ladder")
    table = {tsumo: basics or _ladder(tsumo) for tsumo in (False, True)}
    rows = []
    for winner in range(4):
        # Only public payment fields are needed. Never synthesize an opponent hand.
        payer_view = SimpleNamespace(self=winner, dealer=state.dealer, honba=state.honba)
        for target in range(4):
            tsumo = target == winner
            action = Action(dict(id="projection", kind="tsumo" if tsumo else "ron",
                                 target=target))
            results = tuple(_project(state, rules, winner, basic,
                                     _payments(payer_view, action, basic))
                            for basic in table[tsumo])
            rows.append(Scenario(winner, None if tsumo else target, results))
    return tuple(rows)
