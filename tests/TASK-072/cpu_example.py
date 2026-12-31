"""Explicit local CPU check. Run from the worktree root via python -m."""
import argparse
from contextlib import ExitStack
from time import monotonic, sleep

from src.decision.pipeline import FORMATS, ROOM, MockCodex, cpu_reference
from src.decision.unified import Session, Snapshot
from src.decision.unified.adapters import desktop_event, manual_turn
from src.mahjong.actions import ActionRules, PassedWin, Window
from src.mahjong.scoring import Events
from src.manual.turns import _Worker, example, prepare
from src.replay import Replay


def compare_input(doc, provider, desktop):
    fmt = doc["match_format"]
    client = MockCodex("normal")
    with Session(fmt, provider, client) as session:
        start = monotonic()
        if desktop:
            _, state, _ = prepare(doc)
            for prefix in Replay(fmt, 0, fmt).play(doc["rows"]):
                if prefix.source_seq < doc["rows"][-1]["seq"]:
                    desktop_event(session, prefix)
            snapshot = Snapshot(prefix, state, Window("draw", frozenset(doc["buttons"])),
                                ActionRules("manual", "strict", "off"), PassedWin.CLEAR,
                                Events(), ROOM, "争一")
            run = desktop_event(session, prefix, snapshot=snapshot, started=start, deadline=start+6)
        else:
            snapshot, _ = manual_turn(session, doc, match_rules=ROOM, goal="争一")
            run = session.submit(snapshot, started=start, deadline=start+6)
        while True:
            result = session.poll(run)
            if result is not None or run.ticket.result is not None:
                break
            sleep(.001)
        if (not result or result.source != "cloud" or len(client.requests) != 1
                or session.observation_errors):
            raise RuntimeError("expected simulated decision")
        print(fmt, "desktop" if desktop else "manual", "simulated_codex", result.elapsed_ms,
              {key: end-begin for key, (begin, end) in run.ticket.stages.items()})
        row, = session.review.report()["turns"]
        for field in ("elapsed_ms", "returned_ms"):
            row.pop(field)
        return client.requests[0], result.action, result.reason, row


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--akagi-worker", required=True)
    parser.add_argument("--resident", action="store_true")
    args = parser.parse_args()
    with ExitStack() as stack:
        if args.resident:
            reference = _Worker(args.akagi_worker, 5000, True)
            stack.callback(reference.close)
        else:
            reference = cpu_reference(args.akagi_worker)
        for fmt in FORMATS:
            doc = example(fmt)
            doc["rows"][0].update(kyoku=4, scores=[29200, 31200, 21000, 18600])
            if compare_input(doc, reference, False) != compare_input(doc, reference, True):
                raise RuntimeError("inconsistent decisions")
