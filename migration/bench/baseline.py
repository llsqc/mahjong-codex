"""Synthetic Python worker. Run via compare.py from dotnet/."""
import ctypes as ct
import json
from pathlib import Path
import sys
from time import perf_counter as now, sleep

root = Path.cwd().parent
sys.path.insert(0, str(root))
from benchmarks.offline.latency import RULES, full, scenario, window
from src.codex_client.client import Outcome
from src.domain import Answer
from src.mahjong.actions import PassedWin
from src.mahjong.cache import DrawCache
from src.mahjong.risk import risk_facts
from src.web.flow import Flow
from src.web.guard import Guard
from src.web.match import Matcher
from src.web.state import Tracker
from src.web.tail import Tail


class Mock:
    request = None

    def decide(self, request, legal, *, deadline, cancel):
        self.enter = now()
        if self.request is not None:
            raise ValueError("duplicate")
        self.request = request
        answer = Answer(dict(decision_id=request.decision_id, action_id="a2",
                             fact_ids=["ukeire.a2"], reason="synthetic"))
        result = Outcome(request.decision_id, "ok", "ok", answer)
        self.leave = now()
        return result


def chain(path, data):
    rows = data["rows"]
    with path.open("xb") as f:
        f.write("".join(rows[:2]).encode())
    client = Mock()
    flow = Flow(tail=Tail(path), guard=Guard(), tracker_factory=Tracker, matcher=Matcher(),
                client=client, match_format=data["format"], clock=lambda: 10.)
    try:
        t = now()
        with path.open("ab") as f:
            f.write(rows[2].encode())
        if flow.poll():
            raise ValueError("early")
        draw = now()
        with path.open("ab") as f:
            f.write(rows[3].encode())
        while not (shown := flow.poll()):
            if now() - t > 10:
                raise TimeoutError("flow")
            sleep(.001)
        end = now()
        if len(shown) != 1 or flow.poll():
            raise ValueError("duplicate")
        a = shown[0]
        return (dict(flow=end-t, draw=draw-t, decision=client.enter-draw,
                     mock=client.leave-client.enter, finish=end-client.leave),
                dict(id=a.decision_id, action=a.action.id, source=a.source,
                     request=client.request.to_dict()))
    finally:
        flow.close()


def local(i):
    _, before, state = scenario(i)
    t = now()
    base = full(1, state)
    actions = base.result.require_complete()
    risks = risk_facts(state, actions)
    done = now()
    with_cache = DrawCache()
    try:
        start = now()
        if not with_cache.start(1, before, RULES, passed=PassedWin.CLEAR).result():
            raise ValueError("cache")
        ready = now()
        hit = with_cache.lookup(1, state, window(state))
        lookup = now()
        extra = risk_facts(state, hit.result.actions)
        end = now()
        if base != hit or extra != risks:
            raise ValueError("cache mismatch")
    finally:
        with_cache.close()
    return (dict(local=done-t, build=ready-start, hit=lookup-ready, complete=end-ready),
            dict(actions=[a.to_dict() for a in actions], shanten=base.shanten.minimum,
                 facts={k: v.to_dict() for k, v in {**base.defense, **risks}.items()},
                 ukeire={k: [v.shanten.minimum, v.improvements] for k, v in base.ukeire.items()}))


def peak():
    # PROCESS_MEMORY_COUNTERS on Windows, two DWORDs then eight SIZE_Ts.
    buf = (ct.c_size_t * 10)()
    if not ct.windll.psapi.GetProcessMemoryInfo(ct.c_void_p(-1), buf, ct.sizeof(buf)):
        raise OSError("GetProcessMemoryInfo")
    return buf[8 // ct.sizeof(ct.c_size_t)]


if __name__ == "__main__":
    folder = Path(sys.argv[1]).resolve()
    if folder.parent != root / "scratch/097/logs":
        raise ValueError("scratch only")
    data = json.loads((folder / "input.json").read_bytes())
    for n in range(int(sys.argv[2]) + 1):
        i = (n + int(sys.argv[3])) % 2
        times, result = chain(folder / "inspector.jsonl", data[i])
        if not n:
            print("ready", flush=True)
        (folder / "inspector.jsonl").unlink()
        more, value = local(i)
        print(json.dumps(dict(times=times | more, chain=result, local=value, peak=peak())))
