"""Synthetic offline lifecycle exercise. Only --export creates a file."""
import argparse
import json
from dataclasses import replace

from src.codex_client.client import Outcome
from src.decision.verify import verify
from src.domain import Answer, Reference, State
from src.mahjong.actions import ActionRules, Window
from src.replay import Replay
from src.replay.simulation.offline import FakeClient, QueueExecutor
from . import ObservedOffline

CASES = ("normal", "change", "rewrite", "missing", "failure", "wrong_id",
         "illegal", "reject", "timeout", "cancel", "no_ref", "short")


class Simulation(FakeClient):
    def __init__(self, enabled=True, log=None, mode="east_only", executor=None):
        self.calls = []
        self.executor = executor or QueueExecutor()
        self.app = ObservedOffline("private", self.reference, self, self.executor,
                                   clock=lambda: self.now, verify=self.check,
                                   enabled=enabled, log=log)
        opening = dict(type="start_kyoku", bakaze="E", kyoku=1, oya=0,
                       honba=0, kyotaku=0, scores=[25000]*4, dora_marker="2p",
                       tehais=["1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split(), [], [], []])
        self.rows = list(Replay("private", 0, mode).play(
            [event for i in range(len(CASES)) for event in
             (dict(opening, honba=i), dict(type="tsumo", actor=0, pai="9m"),
              dict(type="end_kyoku"))]))
        data = self.rows[0].opening.to_dict()
        self.state = State(dict(data, hand=data["hand"]+["9m"], draw="9m",
                                remaining=69, riichi=[False]*4, history_complete=True,
                                rule_profile="synthetic"))
        self.index = 0

    def reference(self, prefix, legal, *, deadline, cancel):
        self.calls.append(("ref", deadline))
        if self.case != "no_ref":
            key = legal.require_complete()[0].id
            return Reference(dict(decision_id=prefix.decision_id, action_id=key, ranked=[key]))

    def decide(self, request, legal, *, deadline, cancel):
        self.calls.append(("client", deadline))
        case = self.case
        if case == "failure":
            raise RuntimeError("private-error")
        if case == "missing":
            return Outcome(request.decision_id, "unavailable")
        out = super().decide(request, legal, deadline=deadline, cancel=cancel)
        if case == "bad_fact":
            return replace(out, answer=Answer(dict(out.answer.to_dict(), fact_ids=["missing"])))
        if case == "wrong_id":
            return replace(out, decision_id="private/stale/1")
        if case in ("change", "illegal"):
            key = request.actions[-1].id if case == "change" else "illegal"
            return replace(out, answer=Answer(dict(out.answer.to_dict(), action_id=key)))
        return out

    def check(self, request, answer):
        if self.case == "reject":
            return None
        return verify(request, answer) if self.case == "rewrite" else answer

    def start(self, case):
        self.case = case
        self.delay = 4.5 if case == "timeout" else .125
        self.interrupt = self.app.cancel if case == "cancel" else None
        self.app.update(self.rows[self.index*3+1])
        self.index += 1
        return self.app.start(self.state, Window("draw", frozenset()),
                              ActionRules("synthetic", "strict", "off"),
                              started=self.now, deadline=self.now + (2 if case == "short" else 6))

    def run(self, case):
        run = self.start(case)
        self.executor.drain()
        first = self.app.poll(run)
        self.executor.drain()
        second = self.app.poll(run)
        t = run.ticket
        if case in ("normal", "change"):
            self.app.played(t.decision_id, t.reference)
        return first, second, t.result, t.start, t.cutoff, t.end, t.stages, t.late


def synthetic(**options):
    sim = Simulation(**options)
    try:
        trace = [sim.run(case) for case in CASES]
        return sim.app, trace, sim.calls
    finally:
        sim.app.close()


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--export", help="new local .json file")
    args = parser.parse_args()
    app, trace, calls = synthetic()
    if app.observation_errors or (trace, calls) != synthetic(enabled=False)[1:]:
        raise RuntimeError("observation_mismatch")
    summary = app.review.report()
    del summary["turns"]
    print(json.dumps(dict(summary, requests=sum(k == "client" for k, _ in calls))))
    if args.export:
        app.review.export(args.export)
