"""Adapters for validated turn-v1 documents and simulated desktop events."""
from src.mahjong.actions import PassedWin, Window
from src.mahjong.scoring import Events
from src.manual import _RULES
from src.manual.turns import prepare
from src.replay import Replay

from . import Session, Snapshot


def manual_turn(session: Session, doc, *, match_rules=None, goal=None, style="balanced"):
    """Validate the entire document before advancing. Keep an independent legal oracle."""
    _, state, legal = prepare(doc)
    stream = Replay(session.match_id, doc["seat"], doc["match_format"])
    prefixes = list(stream.play(doc["rows"]))
    old = session.cursor
    if old and (old.source_seq >= len(prefixes) or prefixes[old.source_seq] != old):
        raise ValueError("conflicting_history")
    for prefix in prefixes[old.source_seq + 1 if old else 0:]:
        session.update(prefix)
    scoring = Events(last=state.remaining == 0, first_draw=not state.discards[state.self])
    return Snapshot(prefixes[-1], state, Window("draw", frozenset(doc["buttons"])),
                    _RULES, PassedWin.CLEAR, scoring, match_rules, goal, style), legal


def desktop_event(session: Session, prefix, *, snapshot=None, started=None, deadline=None):
    """Push a visible event, optionally with its independently synchronized decision."""
    # A new public event retires the previous decision even if its state is unusable.
    session.update(prefix)
    if snapshot is None:
        return None
    if prefix != snapshot.prefix or started is None or deadline is None:
        raise ValueError("unsynchronized_event")
    return session.submit(snapshot, started=started, deadline=deadline)
