"""Import one uninterrupted, masked draw/discard prefix for offline practice."""
import json
from time import monotonic

from src import akagi
from src.domain import Action, State
from src.mahjong.actions import PassedWin, Window, enumerate_actions
from src.mahjong.actions.eligibility import scoring_eligibility
from src.mahjong.scoring import Events
from src.replay import Replay

from . import _RULES, _rank_discards
from .snapshot import FORMATS, InputError, _local, _unique, match_format


def example(fmt):
    opening = dict(type="start_kyoku", seq=0, bakaze="E" if fmt == "east_only" else "S",
                   kyoku=1, oya=0, honba=0, kyotaku=0, scores=[25000]*4,
                   dora_marker="2p", tehais=["1m 2m 3m 4m 5mr 7m 3p 4p 5p 6s 7s P P".split(),
                                            *[["?"]*13 for _ in range(3)]])
    rows = [opening]
    for actor, tile in enumerate(["9m", "8p", "8s", "E"]):
        rows.append(dict(seq=len(rows), type="tsumo", actor=actor, pai="?" if actor else tile))
        rows.append(dict(seq=len(rows), type="dahai", actor=actor, pai=tile, tsumogiri=True))
    rows.append(dict(seq=len(rows), type="tsumo", actor=0, pai="9m"))
    return dict(version="turn-v1", match_format=fmt, seat=0, rows=rows, buttons=[])


def _read(name):
    path = _local(name)
    if not path.is_file():
        raise InputError("找不到本地逐巡文件。")
    with path.open("rb") as stream:
        raw = stream.read(65537)
    if len(raw) > 65536:
        raise InputError("逐巡文件超过 64 KiB。")
    return json.loads(raw.decode("utf-8-sig"), object_pairs_hook=_unique)


def _check(ok):
    if not ok:
        raise InputError("请检查开局、连续序号、摸舍顺序和对手遮蔽。")


def prepare(doc):
    _check(type(doc) is dict and doc.keys() == {"version", "match_format", "seat", "rows", "buttons"})
    fmt, me, rows = doc["match_format"], doc["seat"], doc["rows"]
    _check(doc["version"] == "turn-v1" and fmt in FORMATS)
    replay = Replay("practice", me, fmt)
    _check(type(rows) is list and 2 <= len(rows) <= 140 and len(rows) % 2 == 0)
    first = rows[0]
    _check(type(first) is dict and first.keys() == {
        "seq", "type", "bakaze", "kyoku", "oya", "honba", "kyotaku", "scores", "dora_marker", "tehais"
    } and first["seq"] == 0 and first["type"] == "start_kyoku")
    p = replay.append(first)
    s = p.opening
    _check(all(h == ["?"]*13 for i, h in enumerate(first["tehais"]) if i != me))
    _check(None not in (*s.hand, *s.scores, s.dealer, s.round_number, s.round_wind,
                        s.honba, s.sticks, *s.dora_indicators))
    _check(all(abs(v) <= 2**31 - 1 for v in (*s.scores, s.honba, s.sticks)))
    data = s.to_dict()
    data.update(remaining=70, riichi=[False]*4, rule_profile=_RULES.profile)
    for seq, row in enumerate(rows[1:], 1):
        drawing = seq % 2 == 1
        actor = (s.dealer + (seq - 1)//2) % 4
        keys = {"type", "seq", "actor", "pai"}
        if not drawing:
            keys.add("tsumogiri")
        _check(type(row) is dict and row.keys() == keys and row["actor"] == actor
               and row["type"] == ("tsumo" if drawing else "dahai"))
        if drawing:
            _check((actor == me and row["pai"] not in (None, "?"))
                   or (actor != me and row["pai"] == "?"))
        p = replay.append(row)
        payload = p.events[-1].to_dict()["payload"]
        if drawing:
            data["remaining"] -= 1
            if actor == me:
                data["draw"] = payload["tile"]
                data["hand"].append(data["draw"])
        else:
            if actor == me:
                State(data).validate_action(Action(dict(id="previous", kind="discard", **payload)))
                data["hand"].remove(payload["tile"])
                data["draw"] = None
            data["discards"][actor].append(payload)
    _check(p.events[-1].actor == me)
    state = State(dict(data, history_complete=True))
    buttons = doc["buttons"]
    _check(type(buttons) is list and len(set(buttons)) == len(buttons))
    events = Events(last=state.remaining == 0, first_draw=not state.discards[me])
    legal = enumerate_actions(state, Window("draw", frozenset(buttons)), _RULES,
                              passed=PassedWin.CLEAR, eligible=scoring_eligibility(events))
    if not legal.complete:
        raise InputError("动作不完整，请核对本人摸牌后的 buttons 与规则。")
    return p, state, legal


def _describe(a):
    if a.kind in ("discard", "riichi"):
        return ("立直打 " if a.kind == "riichi" else "打 ") + a.tile + (
            "（摸切）" if a.tsumogiri else "（手切）")
    if a.kind == "ankan":
        return "暗杠 " + " ".join(a.consumed)
    return "自摸 " + a.tile if a.kind == "tsumo" else "过"


def _local_choice(state, actions):
    if any(a.kind == "tsumo" for a in actions):
        print("【本地牌效】可自摸，停止舍牌比较。")
        return
    discards = [a for a in actions if a.kind == "discard"]
    facts = _rank_discards(state, discards)
    best = discards[0]
    u = facts[best.id]
    print(f"【本地牌效】仅比较普通舍牌，{_describe(best)}，"
          f"{u.shanten.minimum} 向听，进张未见上限 {u.total_unseen} 张。")


def _reference(p, legal, worker, timeout):
    started = monotonic()
    try:
        path = _local(worker)
        if path.name.lower() not in ("akagi-worker.exe", "akagi-worker") or not path.is_file():
            raise akagi.AdapterError("unavailable")
        ref = akagi.decide(p, p.decision_id, legal, worker=path, timeout_ms=timeout)
        actions = {a.id: a for a in legal.require_complete()}
        if ref.decision_id != p.decision_id or ref.action_id not in actions:
            raise akagi.AdapterError("invalid")
        message = _describe(actions[ref.action_id])
    except (akagi.AdapterError, OSError, ValueError) as exc:
        code = exc.code if isinstance(exc, akagi.AdapterError) else "unavailable"
        message = f"不可用（{code}），回退至本地牌效。"
    print(f"【Akagi 参考 · 本机 CPU】{message} ｜ {(monotonic()-started)*1000:.0f} ms")


def run(argv):
    if len(argv) not in (2, 4, 6) or (len(argv) >= 4 and argv[2] != "--akagi-worker"
                                     or len(argv) == 6 and argv[4] != "--timeout-ms"):
        raise InputError("请检查逐巡参数顺序。")
    try:
        timeout = int(argv[5]) if len(argv) == 6 else 5000
        if not 1 <= timeout <= 60000:
            raise InputError("超时须为 1–60000 毫秒。")
        if argv[0] == "--turn-template":
            if len(argv) != 2:
                raise InputError("模板只需指定赛制。")
            print(json.dumps(example(match_format(argv[1])), indent=2))
            return 0
        demo = argv[0] == "--turn-demo"
        doc = example(match_format(argv[1])) if demo else _read(argv[1])
        start = monotonic()
        p, state, legal = prepare(doc)
    except InputError:
        raise
    except (ValueError, OSError, TypeError, RecursionError, OverflowError) as exc:
        raise InputError("逐巡输入无效，请核对模板、牌码、序号及摸切标记。") from exc
    print("合成示例" if demo else "本人视角导入", FORMATS[state.match_format], p.decision_id,
          f"摸牌 {state.draw} ｜ 合法动作 {len(legal.actions)} 项 ｜ 校验 {(monotonic()-start)*1000:.0f} ms")
    _local_choice(state, legal.require_complete())
    if len(argv) >= 4:
        _reference(p, legal, argv[3], timeout)
    else:
        print("Akagi 未启用。")
    return 0
