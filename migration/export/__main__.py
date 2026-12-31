"""Run with python -m migration.export [--check] from the worktree root."""
import argparse
import hashlib
import json
import platform
from collections import defaultdict
from dataclasses import fields, is_dataclass
from enum import Enum

from src.decision.pipeline import MockCodex
from src.decision.unified import Session
from src.rules.match import Outcome, Rules, phase, resolve
from src.decision.verify import verify
from src.domain import Action, Answer, Request, State
from src.mahjong import ukeire
from src.mahjong.actions import ActionRules, PassedWin, Result, Window, enumerate_actions
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.cache import draws
from src.mahjong.scoring import Events, score
from src.mahjong.shanten import Shanten, calculate
from src.replay.simulation.offline import QueueExecutor
from src.web.guard import Guard
from src.web.match import Matcher
from src.web.state import Tracker

from .cases import ROOT, core_cases, web_cases

BASE = "a505fbfccfe48917462103a1d20c98828f910412"
DEST = ROOT / "migration/fixtures"
ORACLES = {
    "rules": "src.rules.match.phase + resolve",
    "decision": "src.decision.unified.Session + MockCodex + Tracker + Matcher",
    "domain": "src.domain.Request.from_fixture + Answer",
    "shanten": "src.mahjong.shanten.calculate",
    "ukeire": "src.mahjong.ukeire.visible_counts + from_state + src.mahjong.cache.draws",
    "actions": "src.mahjong.actions.enumerate_actions + scoring_eligibility(Events())",
    "score": "src.mahjong.scoring.score",
    "verify": "src.decision.verify.verify",
    "guard": "src.web.guard.Guard.feed",
    "state": "src.web.state.Tracker.feed",
    "match": "src.web.state.Tracker.feed + src.web.match.Matcher.feed",
    "sources": "src.web.state.Tracker.feed + src.mahjong.actions.enumerate_actions",
}
NORMAL = dict(objects="sorted keys", arrays="preserve order and duplicates",
              sets="sorted ascending", enums="value", nulls="preserve",
              numbers="exact", errors="ValueError code", encoding="UTF-8 LF")


def encode_value(value):
    if hasattr(value, "to_dict"):
        return value.to_dict()
    if isinstance(value, Enum):
        return value.value
    if isinstance(value, frozenset):
        return sorted(value)
    if is_dataclass(value):
        result = {f.name: getattr(value, f.name) for f in fields(value)}
        if isinstance(value, Shanten):
            result["minimum"] = value.minimum
        if isinstance(value, ukeire.Ukeire):
            result["total_unseen"] = value.total_unseen
        if isinstance(value, Result):
            result["complete"] = value.complete
        return result
    raise TypeError(type(value).__name__)


def dump(value):
    return (json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False,
                       sort_keys=True, default=encode_value) + "\n").encode("utf8")


def enumerate_local(data):
    window = dict(data["window"], buttons=frozenset(data["window"]["buttons"]))
    return enumerate_actions(State(data["state"]), Window(**window), ActionRules(**data["rules"]),
                             passed=PassedWin(data["passed"]), eligible=scoring_eligibility(Events()))


def trace(module, data):
    tracker = Tracker(data["match_id"], data["match_format"])
    matcher = Matcher()
    turn = None
    results = []
    for row, now in zip(data["rows"], data["now"], strict=True):
        if row["kind"] == "mjai_event":
            try:
                step = tracker.feed(row)
            except ValueError as error:
                if module != "state":
                    raise
                results.append(dict(error=str(error)))
                continue
            snap = step["snapshot"]
            turn = dict(step, deadline=row["seen"] + data["ttl"]) if snap else None
        if module == "match":
            ref = matcher.feed(row, turn=turn, now=now)
            results.append(dict(decision_id=turn["prefix"].decision_id if turn else None,
                                reference=ref))
        else:
            prefix = step["prefix"]
            results.append(dict(source_seq=prefix.source_seq if prefix else None,
                                event=prefix.events[-1] if prefix and prefix.events else None,
                                decision_id=prefix.decision_id if snap else None,
                                state=snap.state if snap else None, legal=step["legal"]))
    return results


def compare_sources(data):
    web = trace("state", data["AkagiLog"])[-1]
    visual = data["SteamVision"]
    paired = dict(AkagiLog=dict(state=web["state"], actions=web["legal"].require_complete()),
                  SteamVision=dict(state=State(visual["state"]),
                                   actions=enumerate_local(visual).require_complete()))
    if dump(paired["AkagiLog"]) != dump(paired["SteamVision"]):
        raise ValueError("source_mismatch")
    return paired


def decision(data):
    tracker = Tracker(data["match_id"], data["match_format"])
    matcher = Matcher()
    turn = ref = None
    for row, now in zip(data["rows"], data["now"], strict=True):
        if row["kind"] == "mjai_event":
            step = tracker.feed(row)
            if step["snapshot"]:
                started = row["seen"]
                turn = dict(step, deadline=started + data["ttl"])
        ref = matcher.feed(row, turn=turn, now=now)

    def provider(prefix, legal, **kwargs):
        return ref

    client = MockCodex(data["mock"])
    client.now = now
    queue = QueueExecutor()
    with Session(data["match_id"], provider, client, executor=queue, clock=lambda: client.now) as app:
        if data["mock"] == "cancel":
            client.interrupt = app.cancel
        run = app.submit(turn["snapshot"], started=started, deadline=data["deadline"])
        queue.drain()
        first = app.poll(run)
        queue.drain()
        polls = [first, app.poll(run), app.poll(run)]
        return dict(request_count=len(client.requests), reference=ref, result=run.ticket.result,
                    delivered=[p for p in polls if p and p.action])


def run(module, data):
    if module == "decision":
        return decision(data)
    if module == "rules":
        state = State(data["state"])
        room = Rules(**dict(data["rules"], tie_order=tuple(data["rules"]["tie_order"])))
        return dict(phase=phase(state), transition=resolve(state, Outcome(**data["outcome"]), room))
    if module == "domain":
        return dict(request=Request.from_fixture(data), answer=Answer(data["answer"]))
    if module == "shanten":
        return calculate(**data)
    if module == "ukeire":
        state = State(data["state"])
        return dict(visible=ukeire.visible_counts(state), ukeire=ukeire.from_state(state),
                    draws=draws(state, tuple(data["reds"])))
    if module == "score":
        return score(State(data["state"]), Action(data["action"]))
    if module == "actions":
        return enumerate_local(data)
    if module == "verify":
        return verify(Request(data["request"]), Answer(data["answer"]))
    if module == "guard":
        guard = Guard()
        return [guard.feed(row, now=now) for row, now in zip(data["rows"], data["now"], strict=True)]
    if module in ("state", "match"):
        return trace(module, data)
    if module == "sources":
        return compare_sources(data)
    raise KeyError(module)


def evaluate(module, data):
    try:
        return run(module, data)
    except ValueError as error:
        if module not in ("domain", "shanten"):
            raise
        return dict(error=str(error))


def generate():
    groups = defaultdict(list)
    for module, name, data in (*core_cases(), *web_cases()):
        groups[module].append(dict(id=module+"."+name, module=module, tags=[module, name],
                                   baseline=BASE, source=ORACLES[module], normalization=NORMAL,
                                   input=data, expected=evaluate(module, data)))
    files = {}
    manifest = dict(schema_version=1, baseline=BASE, synthetic=True, seed=0,
                    clock="monotonic seconds: seen, now, ttl; event timestamps: ts_ms",
                    normalization=NORMAL, count=sum(map(len, groups.values())), modules=[],
                    known_gaps=[
                        "Structured Steam observations only; no capture or recognition.",
                        "Sanitized event rows only; mock transport only, no file tailing or UI.",
                        "Tracker suppresses uncertain windows; null does not certify no legal moves.",
                        "Matcher and verify return null without detailed rejection codes.",
                        "No live services, performance measurements or C# results.",
                    ])
    for module, cases in sorted(groups.items()):
        filename = module+".json"
        files[filename] = dump(cases)
        manifest["modules"].append(dict(module=module, file=filename, count=len(cases),
                                        sha256=hashlib.sha256(files[filename]).hexdigest()))
    files["manifest.json"] = dump(manifest)
    return files


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    files = generate()
    if args.check:
        actual = {p.name: p.read_bytes() for p in DEST.glob("*.json")}
        changed = sorted(k for k in files.keys() | actual.keys() if actual.get(k) != files.get(k))
        if changed:
            raise SystemExit("different files: " + ", ".join(changed))
    else:
        DEST.mkdir(parents=True, exist_ok=True)
        for name, content in files.items():
            (DEST / name).write_bytes(content)
    manifest = files["manifest.json"]
    print(platform.python_version(), len(files), "files", json.loads(manifest)["count"], "cases",
          "manifest sha256", hashlib.sha256(manifest).hexdigest())


if __name__ == "__main__":
    main()
