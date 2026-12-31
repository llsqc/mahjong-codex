"""Generate only TASK-091's synthetic per-turn facts and order, never a worker or client."""
import json
from pathlib import Path
import sys

root = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(root))
from src.decision.endgame import contextual_comparison
from src.decision.facts import collect
from src.domain import Action, Event, State
from src.mahjong.lookahead import _order
from src.mahjong.ukeire import for_discards
from src.rules.match import Rules
from types import SimpleNamespace

room = Rules(30000, 4, "negative", True, "tenpai", True, True, True, True, True,
             "leader", (0, 1, 2, 3))
out = {}
for case in json.loads((root / "migration/fixtures/state.json").read_text(encoding="utf8")):
    if case["id"] not in ("state.east_only", "state.hanchan"):
        continue
    events = []
    for step in case["expected"]:
        if step["event"]:
            events.append(Event(step["event"]))
        if not step["decision_id"]:
            continue
        state = State(step["state"])
        actions = tuple(map(Action, step["legal"]["actions"]))
        facts = collect(state, actions, events, None)
        facts.update(contextual_comparison(state, actions, room, "保二", None, events).v1_facts())
        values = for_discards(state, actions)

        def key(action):
            shape = values[action.id]
            return _order(SimpleNamespace(shanten=shape.shanten.minimum, unseen=shape.total_unseen,
                                          improvements=shape.improvements, discard=action.tile))

        out[case["id"] + "/" + step["decision_id"]] = dict(
            order=[a.id for a in sorted(actions, key=key)], facts=facts)

Path(__file__).with_name("turns.json").write_bytes(
    (json.dumps(out, ensure_ascii=False, sort_keys=True, indent=2) + "\n").encode("utf8"))
