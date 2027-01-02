"""Local CPU reference from a full TASK-008 Prefix and trusted TASK-018 Result."""
import json
import os
import subprocess
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from src.domain import Action, Reference, Tile, event_prefix, match_signature
from src.domain.core import invalid_number, unique
from src.mahjong.actions import Result
from src.replay import Prefix

WORKER = Path(__file__).resolve().parents[2] / "scratch/target/debug" / (
    "akagi-worker.exe" if os.name == "nt" else "akagi-worker"
)


class AdapterError(Exception):
    def __init__(self, code):
        self.code = code
        super().__init__(code)


def _require(ok):
    if not ok:
        raise AdapterError("invalid")


def _rows(p):
    s = p.opening
    events = event_prefix(p.events, s.self)
    _require(events and not p.ended and p.pending_reach is None
             and type(p.source_seq) is int and p.source_seq >= len(events) + len(p.markers)
             and events[0].seq == 0 and events[0].match_id == p.match_id
             and events[0].hand_id == p.hand_id and "/" not in p.match_id + p.hand_id)
    _require(len(s.hand) == 13 and s.draw is None and not any(s.melds)
             and not any(s.discards) and len(s.dora_indicators) == 1
             and None not in (*s.hand, *s.scores, s.dealer, s.round_wind, s.round_number,
                              s.honba, s.sticks, *s.dora_indicators))
    hands = [["?"] * 13 for _ in range(4)]
    hands[s.self] = s.hand
    yield dict(type="start_game", names=list("abcd"))
    yield dict(type="start_kyoku", bakaze=s.round_wind, kyoku=s.round_number,
               oya=s.dealer, honba=s.honba, kyotaku=s.sticks, scores=s.scores,
               tehais=hands, dora_marker=s.dora_indicators[0])

    markers = iter(p.markers)
    marker = next(markers, None)
    declared = set()
    for i, event in enumerate(events):
        reach = None
        while marker and marker.after_events == i:
            _require(type(marker.after_events) is int and reach is None)
            if marker.kind == "dora":
                yield dict(type="dora", dora_marker=str(Tile(marker.tile)))
            else:
                actor = marker.actor
                _require(type(actor) is int and 0 <= actor < 4)
                if marker.kind == "reach":
                    _require(actor not in declared)
                    declared.add(actor)
                    reach = actor
                elif marker.kind == "reach_accepted":
                    _require(actor in declared)
                    declared.remove(actor)
                else:
                    raise AdapterError("invalid")
                yield dict(type=marker.kind, actor=actor)
            marker = next(markers, None)

        kind, actor, data = event.kind, event.actor, event.payload
        _require(reach == (actor if kind == "riichi" else None))
        row = dict(type=kind, actor=actor)
        if kind == "draw":
            _require(actor != s.self or data["tile"] is not None)
            row.update(type="tsumo", pai=data["tile"] or "?")
        elif kind in ("discard", "riichi"):
            row.update(type="dahai", pai=data["tile"], tsumogiri=data["tsumogiri"])
        elif kind in ("chi", "pon", "daiminkan", "ankan", "kakan"):
            row["consumed"] = data["consumed"]
            if kind != "ankan":
                row["pai"] = data["tile"]
            if "target" in data:
                row["target"] = data["target"]
        else:
            raise AdapterError("invalid")
        yield row
    # Marker-only checkpoints cannot open a new decision.
    _require(marker is None)
    _require(kind in (("draw", "chi", "pon") if actor == s.self
                      else ("discard", "riichi", "kakan", "ankan")))


def _check_window(p, actions):
    # Result does not carry a decision ID. Check incoming/winning tile and actor
    # against this exact checkpoint, including the optional tile omitted by Hora.
    last = p.events[-1]
    for action in actions:
        if last.actor == p.opening.self:
            if last.kind in ("chi", "pon"):
                _require(action.kind == "discard" and not action.tsumogiri)
            else:
                _require(action.kind in ("discard", "riichi", "tsumo", "ankan", "kakan", "pass"))
                if action.kind == "tsumo":
                    _require(action.target == last.actor)
                if action.kind == "tsumo" or getattr(action, "tsumogiri", False):
                    tile = last.payload["tile"]
                    _require(getattr(action, "tile", tile) == tile)
        elif action.kind != "pass":
            _require(action.kind in ("chi", "pon", "daiminkan", "ron")
                     and action.target == last.actor)
            if last.kind in ("ankan", "kakan"):
                _require(action.kind == "ron")
            if last.kind == "ankan":
                _require(not hasattr(action, "tile") or action.tile in last.payload["consumed"])
            else:
                tile = last.payload["tile"]
                _require(getattr(action, "tile", tile) == tile)


def _reference(reply, decision_id, actions):
    _require(type(reply) is dict)
    if set(reply) == {"error"} and reply["error"] in ("invalid", "unavailable", "unsupported"):
        raise AdapterError(reply["error"])
    _require(set(reply) == {"decision_id", "first", "ranked"}
             and reply["decision_id"] == decision_id)
    ranked = reply["ranked"]
    _require(type(ranked) is list and 1 <= len(ranked) <= 3 and ranked[0] == reply["first"])
    first = match_signature(reply["first"], actions)
    ids = [first.id]
    for signature in ranked[1:]:
        if signature is None:
            continue
        try:
            other = match_signature(signature, actions)
        except ValueError:
            continue  # Secondary candidates need not cover our rule set.
        if other.id not in ids:
            ids.append(other.id)
    return Reference(dict(decision_id=decision_id, action_id=first.id, ranked=ids))


def _exchange(command, payload, remaining):
    # Windows can block writing a large prefix before communicate's timeout starts.
    with subprocess.Popen(
        command, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
    ) as process, ThreadPoolExecutor(max_workers=1) as pool:
        try:
            future = pool.submit(process.communicate, payload)
            while not future.done():
                try:
                    future.result(timeout=min(remaining(), 0.02))
                except TimeoutError:
                    continue
            output, _ = future.result()
            if process.returncode:
                raise AdapterError("unavailable")
            return output
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()


def decide(prefix: Prefix, decision_id: str, legal: Result, *, timeout_ms=1500,
           cancel=None, worker=WORKER) -> Reference:
    """Replay from opening on every call. cancel is an optional threading.Event."""
    def exchange(payload, remaining):
        raw = _exchange([os.fspath(worker)], payload, remaining)
        remaining()
        return json.loads(raw, object_pairs_hook=unique, parse_constant=invalid_number)

    return _decide(prefix, decision_id, legal, _budget(timeout_ms, cancel), exchange)


def _budget(timeout_ms, cancel, closed=None):
    _require(type(timeout_ms) is int and timeout_ms > 0)
    deadline = time.monotonic() + timeout_ms / 1000

    def remaining():
        if (cancel is not None and cancel.is_set()) or (closed is not None and closed.is_set()):
            raise AdapterError("cancelled")
        left = deadline - time.monotonic()
        if left <= 0:
            raise AdapterError("timeout")
        return left

    return remaining


def _decide(prefix, decision_id, legal, remaining, exchange):
    try:
        remaining()
        _require(isinstance(prefix, Prefix) and prefix.decision_id == decision_id
                 and isinstance(legal, Result))
        actions = legal.require_complete()
        _require(all(isinstance(a, Action) for a in actions)
                 and len({a.id for a in actions}) == len(actions))
        payload = json.dumps(dict(decision_id=decision_id, seat=prefix.opening.self,
                                  events=list(_rows(prefix)))).encode()
        _check_window(prefix, actions)
        remaining()
        reply = exchange(payload, remaining)
        remaining()
        ref = _reference(reply, decision_id, actions)
        remaining()
        return ref
    except OSError:
        raise AdapterError("unavailable") from None
    except (ValueError, TypeError, AttributeError, KeyError, RecursionError):
        raise AdapterError("invalid") from None
