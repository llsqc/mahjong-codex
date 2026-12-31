"""Offline demo-v1 validation and deterministic directory index."""
import argparse
from collections import Counter
import json
from pathlib import Path
import re
import sys

# Also support TASK-121 loading this file by absolute path from another cwd.
_ROOT = str(Path(__file__).resolve().parents[2])
sys.path.insert(0, _ROOT)
try:
    from src.domain.state import validate_move
    from src.mahjong.shanten import calculate
finally:
    sys.path.remove(_ROOT)

FIELDS = {
    "start_game": "id", "end_game": "", "end_kyoku": "",
    "start_kyoku": "bakaze kyoku honba kyotaku oya scores tehais dora_marker",
    "tsumo": "actor pai", "dahai": "actor pai tsumogiri",
    "reach": "actor", "reach_accepted": "actor", "dora": "dora_marker",
    "chi": "actor target pai consumed", "pon": "actor target pai consumed",
    "daiminkan": "actor target pai consumed", "ankan": "actor consumed",
    "kakan": "actor pai consumed", "hora": "actor target deltas",
    "ryukyoku": "deltas",
}
HONORS = "ESWNPFC"


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def fields(obj, required, optional=""):
    require(type(obj) is dict and set(required.split()) <= obj.keys()
            <= set((required + " " + optional).split()), "fields")


def integer(n, low=0, high=2147483647):
    require(type(n) is int and low <= n <= high, "integer")


def array(items, size=None):
    require(type(items) is list and (size is None or len(items) == size), "array")
    return items


def points(values):
    for n in array(values, 4):
        integer(n, -2147483648)
        require(n % 100 == 0, "points")


def label(s, chinese=False):
    require(type(s) is str and s.strip() and s.isprintable()
            and not re.search(r"[/\\@]|[a-zA-Z]:|[0-9]{8,}|(?:账号|昵称|用户名)\s*[:：]", s)
            and (not chinese or re.search(r"[\u3400-\u9fff]", s)), "label")


def code(t):
    require(type(t) is str and re.fullmatch(r"[ESWNPFC]|[1-9][mps]|5[mps]r", t), "tile")
    if t in HONORS:
        return f"{HONORS.index(t)+1}z"
    return "0" + t[1] if t.endswith("r") else t


def event(e):
    require(type(e) is dict and type(e.get("type")) is str and e["type"] in FIELDS, "event")
    k = e["type"]
    optional = {"hora": "pai scores", "ryukyoku": "scores", "reach_accepted": "scores deltas"}
    fields(e, "type " + FIELDS[k], optional.get(k, ""))
    if "scores" in e:
        points(e["scores"])
    for key in ("actor", "target", "oya", "id"):
        if key in e:
            integer(e[key], 0, 3)
    if "deltas" in e:
        points(e["deltas"])
    return k


class Match:
    def __init__(self):
        self.scores = [25000] * 4
        self.sticks = self.hands = self.decisions = 0
        self.next_rounds = {(0, 0)}
        self.phase = "between"

    def reveal(self, tile):
        code(tile)
        self.visible[tile] += 1
        limit = 1 if tile.endswith("r") else 3 if tile.startswith("5") else 4
        require(self.visible[tile] <= limit, "tile quota")

    def open(self, e):
        require(self.phase == "between" and min(self.scores) >= 0, "opening")
        for key in ("kyoku", "honba", "kyotaku"):
            integer(e[key])
        require(e["scores"] == self.scores and e["kyotaku"] == self.sticks, "balance")
        self.dealer = self.turn = e["oya"]
        require(e["bakaze"] in tuple("ESWN") and e["kyoku"] == self.turn + 1, "dealer")
        self.round = "ESWN".index(e["bakaze"]) * 4 + self.turn
        self.honba = e["honba"]
        require((self.round, self.honba) in self.next_rounds, "round")
        hands = array(e["tehais"], 4)
        require(hands[1:] == [["?"] * 13] * 3, "private hand")
        self.hand = array(hands[0], 13).copy()
        self.visible = Counter()
        for t in self.hand + [e["dora_marker"]]:
            self.reveal(t)
        self.groups = [[] for _ in range(4)]
        self.locked = set()
        self.winners = set()
        self.pending = self.draw = self.last = self.kan = None
        self.dora_due = False
        self.kans = self.windows = 0
        self.discards = []
        self.first_draw = True
        self.remaining = 70
        self.phase = "opening"
        self.hands += 1

    def shanten(self, extra=()):
        return calculate(map(code, [*self.hand, *extra]), self.groups[0]).minimum

    def meld(self, e, k, a):
        require(self.remaining and not self.dora_due, "meld timing")
        used = array(e["consumed"])
        move = dict(kind=k, consumed=list(map(code, used)))
        if k != "ankan":
            move["tile"] = code(e["pai"])
        groups = self.groups[a]
        if k in ("chi", "pon", "daiminkan"):
            require(self.phase == "river" and e["target"] == self.turn
                    and e["pai"] == self.last and a not in self.locked, "call")
            move["target"] = self.turn
        else:
            require(self.phase == "draw" and a == self.turn, "kan")
        validate_move(move, a)
        if k == "kakan":
            prior = next((g for g in groups if g["kind"] == "pon" and
                          sorted([g["tile"], *g["consumed"]]) == sorted(move["consumed"])), None)
            require(prior is not None, "pon required")
            groups.remove(prior)
            move["target"] = prior["target"]
            used = [e["pai"]]
        for t in used:
            if a == 0:
                self.hand.remove(t)
            else:
                self.reveal(t)
        groups.append(move)
        require(len(groups) <= 4, "meld count")
        self.turn = a
        if k in ("chi", "pon"):
            self.phase = "call"
            self.windows += int(a == 0)
        else:
            self.kans += 1
            require(self.kans <= 4, "kan count")
            self.kan = k
            self.last = used[0] if k == "ankan" else e["pai"]
            self.phase = "kan"
            self.dora_due = True

    def settle(self, e, k, a):
        d = e["deltas"]
        if k == "ryukyoku":
            require(self.phase in ("river", "draw", "kan") and not sum(d), "draw settlement")
            if self.remaining:
                winds = (len(self.discards) == 4 and not any(self.groups)
                         and len(set(self.discards)) == 1 and self.last in tuple("ESWN"))
                first_turn = self.phase == "draw" and not any(self.groups) and self.remaining >= 66
                require(not any(d) and (winds or first_turn or len(self.locked) == 4
                                        or self.kans == 4), "early draw")
            else:
                require(self.phase == "river" and sorted(d) in (
                    [0]*4, [-3000, 1000, 1000, 1000], [-1500, -1500, 1500, 1500],
                    [-1000, -1000, -1000, 3000]), "exhaustive draw")
            self.phase = "result"
        else:
            target = e["target"]
            tile = e.get("pai")
            if tile not in (None, "?"):
                code(tile)
            require(target == self.turn and a not in self.winners, "winner")
            if a == target:
                require(self.phase == "draw" and all(x < 0 for i, x in enumerate(d) if i != a),
                        "tsumo settlement")
                if a == 0:
                    require(tile in (None, "?", self.draw) and self.shanten() == -1, "own tsumo")
                elif tile not in (None, "?"):
                    self.reveal(tile)
                self.phase = "win"
            else:
                require((self.phase in ("river", "ron") or
                         self.phase == "kan" and self.kan != "daiminkan")
                        and tile in (None, "?", self.last) and d[target] < 0
                        and all(x == 0 for i, x in enumerate(d) if i not in (a, target)), "ron")
                if a == 0:
                    require(self.shanten([self.last]) == -1, "own ron")
                self.phase = "ron"
            # Payment-only deltas and pot-inclusive deltas both reconcile to
            # the same next opening. Never apply a score snapshot as a delta.
            pot = self.sticks * 1000
            require(d[a] > 0 and sum(d) in (0, pot), "pot")
            if pot and not sum(d):
                d = d.copy()
                d[a] += pot
            self.sticks = 0
            self.winners.add(a)
        self.scores = [x + y for x, y in zip(self.scores, d)]
        points(self.scores)
        require(e.get("scores", self.scores) == self.scores, "result scores")

    def step(self, e):
        k = event(e)
        a = e.get("actor")
        p = self.phase
        if k == "start_kyoku":
            return self.open(e)
        require(p != "between" and (p != "reach" or k == "dahai"), "phase")
        if k == "end_kyoku":
            require(p in ("win", "ron", "result") and self.windows, "incomplete hand")
            self.decisions += self.windows
            repeat = (self.round, self.honba + 1)
            if self.winners:
                self.next_rounds = {repeat if self.dealer in self.winners else (self.round + 1, 0)}
            else:
                self.next_rounds = {repeat}
                if not self.remaining and self.dealer not in self.locked:
                    self.next_rounds.add((self.round + 1, self.honba + 1))
            self.phase = "between"
            return
        require(p not in ("result", "win") and (p != "ron" or k == "hora"), "after result")
        require(self.pending is None or k in ("reach_accepted", "hora", "dora"), "acceptance")
        if k in ("hora", "ryukyoku"):
            return self.settle(e, k, a)
        if k == "reach":
            require(p == "draw" and a == self.turn and a not in self.locked
                    and self.remaining >= 4 and self.scores[a] >= 1000
                    and all(g["kind"] == "ankan" for g in self.groups[a]), "reach")
            self.phase = "reach"
        elif k == "reach_accepted":
            require(p == "river" and self.pending == a, "reach accepted")
            if "deltas" in e:
                require(e["deltas"] == [-1000 if i == a else 0 for i in range(4)], "stick")
            self.locked.add(a)
            self.scores[a] -= 1000
            require(e.get("scores", self.scores) == self.scores, "reach scores")
            self.sticks += 1
            self.pending = None
        elif k == "dora":
            require(self.dora_due and p in ("kan", "river", "draw"), "dora")
            self.reveal(e["dora_marker"])
            self.dora_due = False
        elif k == "tsumo":
            require(p in ("opening", "river", "kan") and self.remaining > 0
                    and (p == "kan" or not self.dora_due)
                    and a == (self.turn + (p == "river")) % 4, "draw order")
            self.remaining -= 1
            self.turn = a
            self.draw = e["pai"]
            if a == 0:
                self.reveal(self.draw)
                self.hand.append(self.draw)
                first = self.first_draw and not any(self.groups)
                self.first_draw = False
                terminals = {t for t in self.hand if t in HONORS or t[0] in "19"}
                if (0 not in self.locked and not self.dora_due and not (first and len(terminals) >= 9)
                        and not (p == "kan" and not self.remaining)):
                    self.windows += 1
            else:
                require(self.draw == "?", "private draw")
            self.phase = "draw"
        elif k == "dahai":
            drawn = e["tsumogiri"]
            t = e["pai"]
            code(t)
            require(p in ("draw", "reach", "call") and a == self.turn and type(drawn) is bool
                    and (not drawn or p != "call") and (drawn or a not in self.locked), "discard")
            if a == 0:
                require((t == self.draw) if drawn else (t in (self.hand if p == "call"
                                                              else self.hand[:-1])), "own discard")
                self.hand.remove(t)
                if p == "reach":
                    require(self.shanten() == 0, "tenpai")
            else:
                self.reveal(t)
            if p == "reach":
                self.pending = a
            self.discards.append(t)
            self.last = t
            self.phase = "river"
        elif k in ("chi", "pon", "daiminkan", "ankan", "kakan"):
            self.meld(e, k, a)
        else:
            raise ValueError("boundary")



def inspect_record(record):
    fields(record, "schema_version synthetic match_id format title theme events final_scores annotations")
    integer(record["schema_version"], 1, 1)
    require(record["synthetic"] is True, "synthetic")
    mid = record["match_id"]
    require(type(mid) is str and re.fullmatch("[a-z0-9-]{1,64}", mid), "match_id")
    fmt = record["format"]
    require(fmt in ("east_only", "hanchan"), "format")
    require(record["theme"] in ("ordinary", "defense", "meld", "placement", "disagreement",
                                "special", "random"), "theme")
    label(record["title"], True)
    events = array(record["events"])
    require(len(events) >= 2 and event(events[0]) == "start_game" and events[0]["id"] == 0
            and event(events[-1]) == "end_game", "game boundary")
    match = Match()
    for seq, e in enumerate(events[1:-1], 2):
        try:
            match.step(e)
        except ValueError as exc:
            raise ValueError(f"seq {seq}: {exc}") from exc
    minimum = 4 if fmt == "east_only" else 8
    require(match.phase == "between" and match.hands >= minimum and match.round >= minimum - 1,
            "incomplete match")
    scores = record["final_scores"]
    points(scores)
    if match.sticks:
        # TASK-044 room pays outstanding sticks to the leader (seat order breaks ties).
        leader = match.scores.index(max(match.scores))
        match.scores[leader] += 1000 * match.sticks
    require(scores == match.scores and sum(scores) == 100000, "final balance")
    for note in array(record["annotations"]):
        fields(note, "seq kind text", "akagi codex actual")
        integer(note["seq"], 1, len(events))
        require(note["kind"] in ("highlight", "decision", "fault"), "kind")
        label(note["text"])
        for key in ("akagi", "codex", "actual"):
            if note.get(key) is not None:
                label(note[key], True)
    return dict(match_id=mid, format=fmt, hands=match.hands, events=len(events),
                decisions=match.decisions)


def validate(record):
    """Validate one decoded record without modifying any nested data."""
    inspect_record(record)


def unique_object(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs), "duplicate key")
    return result


def _decode(path):
    try:
        data = json.loads(Path(path).read_text(encoding="utf-8"), object_pairs_hook=unique_object)
    except RecursionError as exc:
        raise ValueError("json depth") from exc
    return data


def load_record(path):
    data = _decode(path)
    validate(data)
    return data


def index_directory(directory):
    root = Path(directory)
    require(root.is_dir(), "directory")
    rows, ids, bodies = [], set(), set()
    for path in sorted(root.glob("*.json")):
        require(path.is_file() and not path.is_symlink(), "file")
        record = _decode(path)
        row = inspect_record(record)
        mid = record["match_id"]
        require(mid not in ids, "duplicate match_id")
        require(path.name == mid + ".json", "filename")
        body = json.dumps(record["events"], sort_keys=True, separators=(",", ":"))
        require(body not in bodies, "duplicate events")
        ids.add(mid)
        bodies.add(body)
        rows.append(row)
    require(rows, "empty directory")
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    try:
        print(json.dumps(index_directory(parser.parse_args().directory), indent=2))
    except (OSError, ValueError) as error:
        parser.error("file error" if isinstance(error, OSError) else str(error))
