"""Offline synthetic oracle only. Run from the worktree root with python -B."""
from dataclasses import asdict
from pathlib import Path
import json
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from src.domain import Action, Event, State
from src.mahjong.defense import defense_facts
from src.mahjong.lookahead import search, _order
from src.mahjong.rank import scenarios
from src.mahjong.risk import risk_facts
from src.rules.match import Rules


def shape(s):
    return [s.discard, s.shanten, [[t.base, t.unseen, t.codes] for t in s.improvements]]


def case(name, data, actions, events=(), reds=None, budget=500000):
    state = State(data)
    moves = tuple(map(Action, actions))
    prefix = tuple(map(Event, events))
    result = search(state, moves, max_probes=budget, reds=reds)
    facts = defense_facts(state, moves, prefix) | risk_facts(state, moves, prefix)
    return dict(name=name, state=data, actions=actions, events=events, reds=reds, budget=budget,
                facts={k: v.to_dict() for k, v in facts.items()},
                order=[p.action_id for p in sorted(result.projections, key=lambda p: _order(p.current))],
                search=[result.status, result.probes, result.horizon,
                        [[p.action_id, shape(p.current),
                          [[b.draw, b.after_draw, [shape(s) for s in b.choices]] for b in p.branches]]
                         for p in result.projections]])


base = dict(match_format="east_only", round_wind="E", round_number=4, honba=1, sticks=2,
            self=0, dealer=1, scores=[22000, 27000, 27000, 22000],
            hand="1m 2m 3m 4m 0m 5m 6m 7p 8p 9p 2s 2s 2s 5m".split(),
            draw="5m", discards=[[], ["4m"], ["0p"], []], melds=[[], [], [], []],
            riichi=[False, True, False, False], dora_indicators=["4m", "7z"], remaining=3,
            history_complete=True)
events = [dict(match_id="m", hand_id="h", seq=i, actor=a, kind=k, payload=p)
          for i, (a, k, p) in enumerate([(1, "riichi", dict(tile="4m", tsumogiri=False)),
                                         (2, "discard", dict(tile="0p", tsumogiri=True)),
                                         (0, "draw", dict(tile="5m"))])]
moves = [dict(id=i, kind=k, tile=t, tsumogiri=g) for i, k, t, g in [
    ("z", "discard", "5m", True), ("a", "discard", "5m", False),
    ("r", "discard", "0m", False), ("d", "discard", "4m", False),
    ("q", "riichi", "5m", True)]]
opened = dict(base, history_complete=False, dealer=None, riichi=None, remaining=4,
              dora_indicators=[None, "4z"], melds=[[], [], [
                  dict(kind="pon", consumed=["1z"] * 2, tile="1z", target=3),
                  dict(kind="chi", consumed=["2m", "3m"], tile="4m", target=1)],
                  [dict(kind="ankan", consumed=["6z"] * 4)]])
fixed = dict(base, hand=["1z", "2z"], draw="2z", remaining=8,
             melds=[[dict(kind="ankan", consumed=[t] * 4) for t in ("1s", "2s", "3s", "4s")], [], [], []])
walls = dict(base, discards=[[], ["2m", "8m"], ["3m", "3m", "3m"], ["6m", "6m"]],
             dora_indicators=["6m"], history_complete=False, remaining=0)
cases = [case("ties", base, moves, events),
         case("walls", walls, moves),
         case("open", opened, moves[:4]),
         case("partial", base, moves, events, budget=36),
         case("locked", dict(base, remaining=8), moves[-1:], events, [1, 1, 1]),
         case("free", dict(base, remaining=None), moves[:1], events, [1, 1, 1]),
         case("fixed", fixed, [dict(id="f", kind="discard", tile="2z", tsumogiri=True)])]
rules = Rules(30000, 4, "negative", True, "tenpai", True, True, True, True, True, "leader", (2, 1, 3, 0))
rows = scenarios(State(base), rules, basics=[8000, 240, 1000, 240])
output = dict(baseline="a505fbfccfe48917462103a1d20c98828f910412", cases=cases,
              placements=[asdict(row) for row in rows])
Path(__file__).with_name("synthetic.json").write_bytes(
    (json.dumps(output, ensure_ascii=False, separators=(",", ":")) + "\n").encode())
print([(c["name"], c["search"][:3], c["order"]) for c in cases])
