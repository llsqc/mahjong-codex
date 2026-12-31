"""Import one uninterrupted, masked draw/discard prefix for offline practice."""
import json
from time import monotonic

from src import akagi
from src.akagi.resident import ResidentClient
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


def prepare(doc, match_id="practice"):
    _check(type(doc) is dict and doc.keys() == {"version", "match_format", "seat", "rows", "buttons"})
    fmt, me, rows = doc["match_format"], doc["seat"], doc["rows"]
    _check(doc["version"] == "turn-v1" and fmt in FORMATS)
    replay = Replay(match_id, me, fmt)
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


class _Worker:
    def __init__(self, name, timeout, resident):
        self.name = name
        self.timeout = timeout
        self.resident = resident
        self.client = None

    def close(self):
        if self.client is not None:
            self.client.close()
            self.client = None

    def __call__(self, prefix, legal, *, deadline, cancel):
        """Reference provider for a single-owner unified decision session."""
        remaining = int((deadline - monotonic()) * 1000)
        if cancel is not None and cancel.is_set():
            raise akagi.AdapterError("cancelled")
        if remaining <= 0:
            raise akagi.AdapterError("timeout")
        return self.decide(prefix, legal, timeout_ms=min(self.timeout, remaining), cancel=cancel)

    def decide(self, p, legal, **options):
        options.setdefault("timeout_ms", self.timeout)
        args = p, p.decision_id, legal
        if self.client is None:
            path = _local(self.name)
            if path.name.lower() not in ("akagi-worker.exe", "akagi-worker") or not path.is_file():
                raise akagi.AdapterError("unavailable")
            if not self.resident:
                return akagi.decide(*args, worker=path, **options)
            self.client = ResidentClient(worker=path)
        return self.client.decide(*args, **options)


def _reference(p, legal, worker):
    started = monotonic()
    try:
        ref = worker.decide(p, legal)
        actions = {a.id: a for a in legal.require_complete()}
        if ref.decision_id != p.decision_id or ref.action_id not in actions:
            raise akagi.AdapterError("invalid")
        message = _describe(actions[ref.action_id])
    except (akagi.AdapterError, OSError, ValueError) as exc:
        code = exc.code if isinstance(exc, akagi.AdapterError) else "unavailable"
        message = f"不可用（{code}），回退至本地牌效。"
        if worker.resident:
            message += " 请检查路径、时限和常驻支持，旧版可用 --turn-file 单次运行。"
    print(f"【Akagi 参考 · 本机 CPU】{message} ｜ {(monotonic()-started)*1000:.0f} ms")


def _turn(demo, value, worker, match_id="practice"):
    try:
        doc = example(match_format(value)) if demo else _read(value)
        start = monotonic()
        p, state, legal = prepare(doc, match_id)
    except InputError:
        raise
    except (ValueError, OSError, TypeError, RecursionError, OverflowError) as exc:
        raise InputError("逐巡输入无效，请核对模板、牌码、序号及摸切标记。") from exc
    print("合成示例" if demo else "本人视角导入", FORMATS[state.match_format], p.decision_id,
          f"摸牌 {state.draw} ｜ 合法动作 {len(legal.actions)} 项 ｜ 校验 {(monotonic()-start)*1000:.0f} ms")
    _local_choice(state, legal.require_complete())
    if worker:
        _reference(p, legal, worker)
    else:
        print("Akagi 未启用。")


def _session(worker):
    print("多轮逐巡 ｜", "本机 Akagi 常驻，首次有效输入后启动" if worker else "Akagi 未启用")
    print('每轮提供完整历史。输入 file "逐巡.json"、demo east_only、demo hanchan、reset 重置或 q 退出。')
    serial = 0
    try:
        while True:
            line = input("逐巡 > ").strip()
            if line.lower() in ("q", "quit", "exit", "退出"):
                break
            if line.lower() == "reset":
                if worker:
                    worker.close()
                print("已重置。")
                continue
            command, _, value = line.partition(" ")
            value = value.strip()
            if command == "file" and len(value) >= 2 and value[0] == value[-1] == '"':
                value = value[1:-1]
            if command not in ("demo", "file") or not value:
                print("请输入 file 路径、demo 赛制、reset 或 q。")
                continue
            serial += 1
            try:
                _turn(command == "demo", value, worker, f"practice-{serial}")
            except InputError as exc:
                print(f"输入错误，{exc} 请提供从开局开始的完整逐巡记录。")
    except (EOFError, KeyboardInterrupt):
        pass
    finally:
        if worker:
            worker.close()
    print("已退出逐巡。")


def run(argv):
    session = argv[0] == "--turn-session"
    options = argv[1 if session else 2:]
    if (not session and len(argv) < 2 or len(options) not in (0, 2, 4)
            or options and options[0] != "--akagi-worker"
            or len(options) == 4 and options[2] != "--timeout-ms"):
        raise InputError("请检查逐巡参数顺序。")
    try:
        timeout = int(options[3]) if len(options) == 4 else 5000
    except ValueError:
        raise InputError("超时须为整数毫秒。") from None
    if not 1 <= timeout <= 60000:
        raise InputError("超时须为 1–60000 毫秒。")
    worker = _Worker(options[1], timeout, session) if options else None
    if session:
        _session(worker)
    elif argv[0] == "--turn-template":
        if worker:
            raise InputError("模板只需指定赛制。")
        print(json.dumps(example(match_format(argv[1])), indent=2))
    else:
        _turn(argv[0] == "--turn-demo", argv[1], worker)
    return 0
