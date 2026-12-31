"""Only synthetic player-visible prefixes. Labels are written before inference."""
import json
from dataclasses import dataclass
from pathlib import Path

from benchmarks.quality.cases import cases
from src.mahjong.actions import ActionRules, PassedWin, Window, enumerate_actions
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.scoring import Events
from src.manual.turns import example
from src.replay import Prefix, Replay
from src.replay.simulation import scenario, snapshot

FORMATS = ("east_only", "hanchan")


@dataclass(frozen=True)
class Sample:
    source: str
    prefix: Prefix
    buttons: str = ""
    preferred: tuple[str, ...] = ()


def missing(records=None):
    # Reconcile snapshots by exact decision ID and state, never by hand similarity.
    if records is None:
        path = Path(__file__).resolve().parents[2] / "reports/TASK-053/baseline.json"
        records = json.loads(path.read_text(encoding="utf8"))["rows"]
    by_id = {}
    for row in records:
        by_id.setdefault(row["id"], []).append(row)
    for case in cases():
        matches = by_id.pop(case.decision_id, [])
        status = "unmatched"
        if len(matches) == 1 and matches[0]["input"] == case.state:
            if (hasattr(case, "prefix") or {"rows", "prefix", "events"} &
                    (matches[0].keys() | case.state.keys())):
                raise ValueError("re-audit TASK-053")
            status = "missing_prefix"
        yield dict(source="053", format=case.state["match_format"], id=case.decision_id,
                   status=status)
    for group in by_id.values():
        for row in group:
            yield dict(source="053", format=row["input"]["match_format"], id=row["id"],
                       status="unmatched")


def draws(fmt, rows):
    for p in Replay("044-" + fmt, 0, fmt).play(rows):
        if p.events and p.events[-1].kind == "draw" and p.events[-1].actor == 0:
            yield Sample("044", p)


def authored(fmt):
    # Last scheduled hand. Dealer 3 discards North before our first draw.
    white = "1m 2m 3m 4m 5m 6m P P P 6s 7s 2p 2p"
    red = "1m 2m 3m 4m 5mr 6m 3p 4p 5p 6s 7s P P"
    close = [29200, 31200, 21000, 18600]
    for name, hand, tile, buttons, preferred, scores in (
        ("win", white, "5s", "tsumo riichi", ("tsumo",), close),
        ("push", white, "9m", "riichi", ("riichi:9m",), [16000, 35000, 28000, 21000]),
        ("keep-red", red, "C", "riichi", ("riichi:7z", "discard:7z"), close),
        ("direct", white, "1s", "ron pass", ("ron",), close),
        ("indirect", white, "1s", "ron pass", ("pass",), close),
        ("protect", white, "1s", "ron pass", ("ron",), [32000, 31000, 21000, 17000]),
    ):
        opening = dict(type="start_kyoku", bakaze="E" if fmt == "east_only" else "S",
                       kyoku=4, oya=3, scores=scores, honba=0, kyotaku=0, dora_marker="9p",
                       tehais=[hand.split(), *[["?"] * 13 for _ in range(3)]])
        rows = [opening, dict(type="tsumo", actor=3, pai="?"),
                dict(type="dahai", actor=3, pai="N", tsumogiri=True),
                dict(type="tsumo", actor=0, pai=tile)]
        if "ron" in buttons:
            rows.append(dict(type="dahai", actor=0, pai=tile, tsumogiri=True))
            if name == "indirect":
                rows.extend([dict(type="tsumo", actor=1, pai="?"),
                             dict(type="dahai", actor=1, pai="3s", tsumogiri=True)])
            payer = 2 if name == "indirect" else 1
            rows.extend([dict(type="tsumo", actor=payer, pai="?"),
                         dict(type="dahai", actor=payer, pai="8s", tsumogiri=True)])
        replay = Replay(f"065-{fmt}-{name}", 0, fmt)
        for row in rows:
            prefix = replay.append(row)
        yield Sample("065", prefix, buttons, preferred)


def samples():
    for fmt in FORMATS:
        yield from draws(fmt, scenario(fmt))
        demo = example(fmt)
        replay = Replay("063-" + fmt, 0, fmt)
        for row in demo["rows"]:
            prefix = replay.append(row)
        yield Sample("063", prefix, " ".join(demo["buttons"]))
        yield from authored(fmt)


def label(action):
    if action.kind in ("discard", "riichi"):
        return f"{action.kind}:{action.tile}"
    return action.kind


def enumerate_sample(sample):
    p = sample.prefix
    state = snapshot(p)
    last = p.events[-1]
    buttons = frozenset(sample.buttons.split())
    window = (Window("draw", buttons) if last.actor == 0 else
              Window("discard", buttons, last.actor, last.payload["tile"]))
    events = Events(first_draw=not state.discards[0], last=state.remaining == 0)
    legal = enumerate_actions(state, window, ActionRules("synthetic", "strict", "off"),
                              passed=PassedWin.CLEAR, eligible=scoring_eligibility(events))
    return legal
