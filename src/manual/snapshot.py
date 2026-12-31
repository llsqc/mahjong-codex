"""Manual snapshot input. Saved data uses the same whitelist as console input."""
import json
import os
import re
from collections import Counter
from pathlib import Path, PureWindowsPath

from src.domain import State, Tile

FORMATS = {"east_only": "东风战", "hanchan": "半庄战"}
FIELDS = {
    "--rivers": "牌河按自己/下家/对家/上家，如 -/1z 6m@2/-/-（- 留空，@2 表示被对家鸣走）",
    "--melds": "他家副露，如 2:pon:1:6m:66m（座位:类型:来源:来牌:消耗，多组用分号隔开）",
    "--dora": "宝牌指示牌，如 3m7z",
    "--scores": "四家点数，如 25000,24000,?,26000",
    "--round": "场次，如 E1 或 S2,1,0,3（场风局次,本场,供托,庄家座位）",
    "--riichi": "下家、对家、上家立直，如 1,0,?（是、否、未知）",
}
OPTIONS = {"--hand", "--draw", "--format", *FIELDS}


class InputError(ValueError):
    pass


def tiles(text, count=None, hand=()):
    result = []
    for chunk in text.lower().split():
        if not re.fullmatch(r"(?:[0-9]+[mps]|[1-7]+z)+", chunk):
            raise InputError("牌码无效，请检查花色、数字及字牌范围。")
        for ranks, suit in re.findall(r"([0-9]+)([mpsz])", chunk):
            result.extend(rank + suit for rank in ranks)
    if count is not None and len(result) != count:
        name = "手牌" if count == 13 else "摸牌"
        raise InputError(f"{name}应为 {count} 张，实际 {len(result)} 张。")
    if any(n > 4 for n in Counter(Tile(t).base for t in (*hand, *result)).values()):
        raise InputError("同种牌不能超过四张，赤五与普通五合计。")
    return result


def match_format(value):
    for index, (key, label) in enumerate(FORMATS.items(), 1):
        if value in (str(index), key, label):
            return key
    raise InputError("请选择 1 东风战或 2 半庄战。")


def _river(row):
    entries = []
    if row.strip() == "-":
        return entries
    for token in row.split():
        if "@" in token:
            code, caller = token.split("@")
            entries.append(dict(tile=tiles(code, 1)[0], called_by=int(caller)))
        else:
            entries.extend(tiles(token))
    return entries


def _groups(value):
    groups = [[] for _ in range(4)]
    for item in value.split(";"):
        actor, kind, *parts = item.strip().split(":")
        if actor not in ("1", "2", "3"):
            raise InputError("副露座位仅支持 1、2、3。")
        if kind == "ankan":
            consumed, = parts
            group = dict(kind=kind, consumed=tiles(consumed))
        else:
            target, tile, consumed = parts
            group = dict(kind=kind, target=int(target), tile=tiles(tile, 1)[0],
                         consumed=tiles(consumed))
        groups[int(actor)].append(group)
    return groups


def _number(text):
    return None if text.strip() == "?" else int(text)


def snapshot(options, profile):
    if any(not value.isprintable() for value in options.values()):
        raise InputError("牌局参数含无效字符。")
    if not {"--hand", "--draw"} <= options.keys():
        raise InputError("请同时提供 --hand 和 --draw。")
    fmt = match_format(options.get("--format", "east_only"))
    hand = tiles(options["--hand"], 13)
    draw = tiles(options["--draw"], 1, hand)[0]
    try:
        wind = number = honba = sticks = dealer = None
        if "--round" in options:
            label, *details = options["--round"].upper().split(",")
            if not re.fullmatch("[ESWN][1-4]", label):
                raise InputError("场次应为 E1 至 N4，如 S2。")
            wind, number = label[0], int(label[1])
            if details:
                honba, sticks, dealer = map(_number, details)
        scores = list(map(_number, options.get("--scores", "?,?,?,?").split(",")))
        flags = [False] + [{"1": True, "0": False, "?": None}[s.strip()]
                           for s in options.get("--riichi", "?,?,?").split(",")]
        rivers = [_river(row) for row in options.get("--rivers", "-/-/-/-").split("/")]
        groups = _groups(options["--melds"]) if "--melds" in options else [[] for _ in range(4)]
        state = State(dict(
            match_format=fmt, round_wind=wind, round_number=number, honba=honba, sticks=sticks,
            self=0, dealer=dealer, scores=scores, hand=[*hand, draw], draw=draw,
            discards=rivers, melds=groups, dora_indicators=tiles(options.get("--dora", "")),
            rule_profile=profile, riichi=flags, history_complete=False, remaining=None,
        ))
        if sum(g["kind"] in ("ankan", "daiminkan", "kakan") for row in groups for g in row) > 4:
            raise InputError("全场杠数不能超过四组。")
        for flag, row in zip(flags, groups):
            if flag and any(g["kind"] != "ankan" for g in row):
                raise InputError("明副露与立直冲突。")
        return state
    except InputError:
        raise
    except (KeyError, ValueError) as exc:
        if str(exc) == "tile_count":
            raise InputError("已知牌合计超过四张，请核对赤五和被鸣标记。") from exc
        raise InputError("请核对场次、点数、立直、指示牌、牌河及副露来源和被鸣标记。") from exc


_LIMIT = 16384


def _local(name):
    path = PureWindowsPath(name)
    reserved = os.path.isreserved(name) if hasattr(os.path, "isreserved") else path.is_reserved()
    if (not name.strip() or name.replace("\\", "/").startswith("//") or ":" in name[len(path.drive):]
            or any(ord(c) < 32 for c in name) or reserved):
        raise InputError("请指定本地普通文件路径。")
    local = Path(name).absolute()
    if os.name == "nt":
        from ctypes import windll
        # A drive letter can also point to a network share.
        if windll.kernel32.GetDriveTypeW(local.anchor) not in (2, 3, 5, 6):
            raise InputError("请选择本地磁盘。")
    return local


def _unique(items):
    obj = dict(items)
    if len(obj) != len(items):
        raise ValueError
    return obj


def load(name):
    try:
        path = _local(name)
        if not path.is_file():
            raise InputError("找不到本地牌局文件。")
        with path.open("rb") as stream:
            data = stream.read(_LIMIT + 1)
        if len(data) > _LIMIT:
            raise ValueError
        doc = json.loads(data.decode("utf-8"), object_pairs_hook=_unique)
        if not isinstance(doc, dict) or doc.keys() != {"manual-v1"}:
            raise ValueError
        values = doc["manual-v1"]
        if (not isinstance(values, dict) or not values.keys() <= OPTIONS
                or not all(isinstance(v, str) for v in values.values())):
            raise ValueError
        return values
    except InputError:
        raise
    except (OSError, ValueError, RecursionError) as exc:
        raise InputError("读取失败，牌局文件损坏、过大或版本不支持。") from exc


def save(name, options):
    try:
        data = json.dumps({"manual-v1": options}, ensure_ascii=False, indent=2).encode("utf-8")
        if len(data) > _LIMIT:
            raise InputError("牌局文件过大。")
        with _local(name).open("xb") as stream:
            stream.write(data)
    except FileExistsError as exc:
        raise InputError("文件已存在，请指定新路径。") from exc
    except (OSError, UnicodeError) as exc:
        raise InputError("保存失败，请检查本地路径及写入权限。") from exc
