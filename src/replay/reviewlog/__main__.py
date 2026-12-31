"""Synthetic TASK-044 replay. No model answer is exposed by its Turn."""
import argparse
import json

from src.domain import Action
from src.mahjong.actions import ActionRules, Window, enumerate_actions
from src.replay import Replay
from src.replay.simulation import simulate
from src.replay.simulation.scenarios import scenario
from . import ReviewLog


def synthetic():
    log = ReviewLog()
    rules = ActionRules("synthetic", "strict", "off")
    pending = None

    def observe(turn):
        nonlocal pending
        req = turn.request
        legal = enumerate_actions(req.state, Window("draw", frozenset()), rules)
        actions = legal.require_complete()
        req.validate_complete(actions)
        pending = turn.prefix.decision_id
        log.begin(pending, req.state, actions)
        log.reference(req.akagi)
        log.finish(turn.decision)
        if turn.late:
            log.late(pending)

    def events(mode):
        nonlocal pending
        replay = Replay(mode, 0, mode)
        for event in scenario(mode):
            prefix = replay.append(event)
            yield event
            if event["type"] == "dahai" and event["actor"] == 0:
                actual = prefix.events[-1]
                log.played(pending, Action(dict(id="actual", kind=actual.kind,
                                                **actual.payload)))
                pending = None

    for mode in ("east_only", "hanchan"):
        simulate(mode, mode, events(mode), observe=observe)
    return log


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--export", help="new local .json file")
    args = parser.parse_args()
    log = synthetic()
    if args.export:
        log.export(args.export)
    summary = log.report()
    del summary["turns"]
    print(json.dumps(summary))
