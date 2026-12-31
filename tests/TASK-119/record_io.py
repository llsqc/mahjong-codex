"""Offline synthetic v1 transport. Supply a private temporary directory, never a log root."""
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import unicodedata


MAX_BYTES = 2 * 1024 * 1024
IGNORED = {"match_id", "title", "theme", "annotations"}
ROOT = IGNORED | {"schema_version", "synthetic", "format", "events", "final_scores"}
FIELDS = {
    "start_game": "id",
    "start_kyoku": "bakaze kyoku honba kyotaku oya scores tehais dora_marker",
    "tsumo": "actor pai", "dahai": "actor pai tsumogiri",
    "reach": "actor", "reach_accepted": "actor", "dora": "dora_marker",
    "chi": "actor target pai consumed", "pon": "actor target pai consumed",
    "daiminkan": "actor target pai consumed", "ankan": "actor consumed",
    "kakan": "actor pai consumed", "hora": "actor target deltas",
    "ryukyoku": "deltas", "end_kyoku": "", "end_game": "",
}
TILES = set("ESWNPFC") | {n + suit for n in "123456789" for suit in "mps"} | {
    "5mr", "5pr", "5sr"}
THEMES = "ordinary defense meld placement disagreement special random".split()
PRIVATE = re.compile(
    r"玩家编号|玩家号|玩家ID|昵称|用户名|用户ID|账号|帐号|账户|姓名|实名|玩家名|用户号|网名|手机|电话|联系|邮箱|"
    r"密码|密钥|令牌|住址|身份证|好友码|房间号|牌谱号|微信|网址|路径|凭据|"
    r"uid|user|name|login|account|player|token|secret|password|cookie|api.?key|"
    r"微信号|qq|https?|www|[a-z]{2,}\d|\d{5}|(?:\d[ .-]*){7}", re.I)


def _require(ok):
    if not ok:
        raise ValueError("invalid synthetic record")


def _id(value):
    _require(type(value) is str and re.fullmatch("[a-z0-9-]{1,64}", value)
             and not re.search(r"(?:^|-)(?:user|uid|account|nickname|player|token|password|phone)(?:-|\d|$)|\d{11}", value)
             and not os.path.isreserved(value + ".json"))
    return value


def _text(value, limit):
    _require(type(value) is str and 0 < len(value) <= limit and re.search("[一-鿿]", value))
    clean = unicodedata.normalize("NFKC", value)
    _require(re.fullmatch(r"[一-鿿A-Za-z0-9 ,.!?、:;()「」《》。“”‘’·+-]+", clean)
             and not PRIVATE.search(clean.replace(" ", "")) and not re.search(r"[A-Za-z]{2,}\.[A-Za-z]", clean))


def _int(value, low=0, high=2147483647):
    _require(type(value) is int and low <= value <= high)


def _array(value, length):
    _require(type(value) is list and len(value) == length)


def _scores(value):
    _array(value, 4)
    for score in value:
        _int(score, -2147483648)


def _tile(value):
    _require(type(value) is str and value in TILES)


def _event(e):
    _require(type(e) is dict)
    kind = e.get("type")
    _require(type(kind) is str and kind in FIELDS)
    fields = {"type", *FIELDS[kind].split()}
    _require(e.keys() == fields or kind == "hora" and e.keys() == fields | {"pai"})
    for key in ("actor", "target"):
        if key in e:
            _int(e[key], 0, 3)
    if kind == "start_game":
        _int(e["id"], 0, 0)
    if kind == "start_kyoku":
        _require(e["bakaze"] in ("E", "S", "W", "N"))
        _int(e["oya"], 0, 3)
        _int(e["kyoku"], 1, 4)
        _int(e["honba"])
        _int(e["kyotaku"])
        _scores(e["scores"])
        _array(e["tehais"], 4)
        _array(e["tehais"][0], 13)
        for tile in e["tehais"][0]:
            _tile(tile)
        _require(e["tehais"][1:] == [["?"] * 13] * 3)
    if "dora_marker" in e:
        _tile(e["dora_marker"])
    if kind == "tsumo" and e["actor"] != 0:
        _require(e["pai"] == "?")
    elif "pai" in e:
        _tile(e["pai"])
    if kind == "dahai":
        _require(type(e["tsumogiri"]) is bool)
    if "consumed" in e:
        _array(e["consumed"], {"ankan": 4, "kakan": 3, "daiminkan": 3}.get(kind, 2))
        for tile in e["consumed"]:
            _tile(tile)
    if "deltas" in e:
        _scores(e["deltas"])
    return kind


def _stream(record):
    events = record["events"]
    _require(type(events) is list and len(events) >= 2)
    _require(_event(events[0]) == "start_game" and _event(events[-1]) == "end_game")
    scores = [25000] * 4
    hands = 0
    phase = "between"
    for e in events[1:-1]:
        kind = _event(e)
        _require(kind not in ("start_game", "end_game"))
        if phase == "between":
            _require(kind == "start_kyoku" and e["scores"] == scores
                     and sum(scores) + 1000 * e["kyotaku"] == 100000)
            hands += 1
            phase = "opening"
        elif kind == "end_kyoku":
            _require(phase in ("hora", "ryukyoku"))
            phase = "between"
        elif kind in ("hora", "ryukyoku"):
            _require(phase == "playing" or phase == kind == "hora")
            scores = [s + d for s, d in zip(scores, e["deltas"])]
            phase = kind
        else:
            _require(kind != "start_kyoku" and
                     (phase == "playing" or phase == "opening" and kind == "tsumo"))
            if kind == "reach_accepted":
                scores[e["actor"]] -= 1000
            phase = "playing"
    _require(phase == "between" and hands >= (4 if record["format"] == "east_only" else 8)
             and scores == record["final_scores"] and sum(scores) == 100000)


def _validate(record):
    _require(type(record) is dict and record.keys() == ROOT)
    _int(record["schema_version"], 1, 1)
    _require(record["synthetic"] is True and record["format"] in ("east_only", "hanchan")
             and record["theme"] in THEMES)
    _id(record["match_id"])
    _text(record["title"], 64)
    _scores(record["final_scores"])
    _stream(record)
    _require(type(record["annotations"]) is list)
    for note in record["annotations"]:
        _require(type(note) is dict and {"seq", "kind", "text"} <= note.keys()
                 <= {"seq", "kind", "text", "akagi", "codex", "actual"})
        _int(note["seq"], 1, len(record["events"]))
        _require(note["kind"] in ("highlight", "decision", "fault"))
        _text(note["text"], 256)
        for field in ("akagi", "codex", "actual"):
            if note.get(field) is not None:
                _text(note[field], 64)


def _encode(obj):
    return json.dumps(obj, sort_keys=True, ensure_ascii=False, allow_nan=False,
                      separators=(",", ":")).encode("utf-8")


def dumps(record):
    _validate(record)
    data = _encode(record)
    _require(len(data) <= MAX_BYTES)
    return data


def fingerprint(record):
    """SHA-256 of canonical v1 content, preserving array order."""
    # The batch gate can hash before checking presentation metadata.
    _require(type(record) is dict and ROOT - IGNORED <= record.keys() <= ROOT)
    return hashlib.sha256(_encode({k: v for k, v in record.items() if k not in IGNORED})).hexdigest()


def _unique(pairs):
    obj = {}
    for key, value in pairs:
        _require(key not in obj)
        obj[key] = value
    return obj


def _reject(_):
    raise ValueError("invalid number")


def loads(data):
    _require(type(data) is bytes and len(data) <= MAX_BYTES)
    try:
        record = json.loads(data.decode("utf-8"), object_pairs_hook=_unique,
                            parse_float=_reject, parse_constant=_reject)
        _validate(record)
        return record
    except (ValueError, RecursionError):
        raise ValueError("invalid synthetic JSON") from None


def deduplicate(records):
    """First occurrence wins. Conflicting uses of an ID invalidate the batch."""
    ids, by_content = {}, {}
    for record in records:
        dumps(record)
        key = fingerprint(record)
        _require(ids.setdefault(record["match_id"], key) == key)
        by_content.setdefault(key, record)
    return list(by_content.values())


def _plain(info):
    _require(not getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT
             and not stat.S_ISLNK(info.st_mode))


def _path(root, match_id):
    name = _id(match_id) + ".json"
    base = Path(root)
    _require(not base.drive.startswith("\\\\"))
    _require(base.is_absolute() and ".." not in base.parts and base != base.parent)
    for part in (*reversed(base.parents), base):
        info = part.lstat()
        _plain(info)
        _require(stat.S_ISDIR(info.st_mode))
    return base / name


def import_record(root, match_id):
    path = _path(root, match_id)
    info = path.lstat()
    _plain(info)
    _require(stat.S_ISREG(info.st_mode) and info.st_nlink == 1 and info.st_size <= MAX_BYTES)
    with path.open("rb") as stream:
        opened = os.fstat(stream.fileno())
        _require(os.path.samestat(info, opened) and opened.st_nlink == 1)
        record = loads(stream.read(MAX_BYTES + 1))
    _require(record["match_id"] == match_id)
    return record


def export_record(root, record):
    data = dumps(record)
    path = _path(root, record["match_id"])
    with path.open("xb") as stream:
        stream.write(data)
    return path
