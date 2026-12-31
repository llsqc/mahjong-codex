# TASK-120 合成决策对比与复盘

Windows x64，CPython 3.13.3。仓库根目录运行以下命令，无新增依赖。

```powershell
python -B -m unittest discover -s tests/TASK-120 -v
python scripts/manage.py check
git diff --check
```

12 项通过，0 跳过。只运行本卡离线套件。

## 给 205 的接入示例

在仓库根目录运行。实际接入时将 sample() 替换为经 115 校验的单场合成对象。按场新建索引，展示时固定显示“模拟”，仅在实打事件已回放后展示 actual。逐步预览可以仅传截至当前行的 events 切片。禁止把完整复盘结果送给推荐端。

```python
from importlib import import_module

annotate = import_module("tests.TASK-120.notes").annotate
record = import_module("tests.TASK-120.test_reviewnotes").sample()
review = dict(record, annotations=annotate(record))
index = {(review["match_id"], n["seq"]): n for n in review["annotations"]}
print(index[("demo-01", 3)])
```

示例中 demo-01 仅为 044 转换样本的内存编号。第 3 行触发，模拟 Akagi 摸切四万后 6 向听，模拟 Codex 手切东后 5 向听，备选手切白。截到第 3 行时 actual 为空，第 4 行确认手切东。仅替换内存副本的 annotations，不改 117 文件。传输仅使用 v1 字段。

## 证据与边界

- 依据 docs/18-demo-records.md，使用 git show 只读核对 8c8abb0 下 Replay 的 SyntheticMatch、Simulation 和 GameState 的 Tracker、Transitions。源序号从 1 开始。逐事件喂入现有 src.web.state.Tracker，开局 highlight 标明局次、本场及本人点数。本人摸牌、吃、碰触发 decision。复用已有可见投影及合法动作枚举，不发起调度。
- 两个名称均为模拟。Akagi 优先摸切，吃碰后按动作名称排序。Codex 按舍后最低向听、保留赤牌、优先舍字牌、牌码与动作名称排序，次选写入 text。仅比较完整合法集合中的舍牌。向听来自 src.mahjong.shanten，未估算安全度、打点、胜率或模型质量。沿用 064、107、114 的合成证据边界和 110、111 的来源与动作分列。
- 无完整合法证据时保留 unknown 和两个 null。实打独立记载经跟踪器接受的本人动作，立直绑定舍牌，杠和补摸分巡。缺失或失步不向后搜索，触发处失步输出 unknown，其他失步输出 fault，随后停止。上游仍需校验完整性、可见性与结算。该工具不判断整场合规，也不制造恢复事件。
- 044 的 scenario 补 id=0 并累计一次 deltas 得到样本终分。东风 5 局 15 次、半庄 9 局 27 次，逐项核对序号、实打及连庄。20 份派生输入交替两赛制，改变本人起手与首摸，420 个独立决策键均有建议和实打。仅验证批处理隔离，未计作 117 精选库验收。
- 负对照覆盖换后续舍牌、截断、错座抢巡、缺摸、手外牌、注入他家暗手暗摸、旧注释和终分、错误版本与非合成来源。正例另含赤五、吃碰、立直、暗杠补摸与自摸和了。局部片段只验证注释行为。
- 基线未含 117 正式 20 场，未执行 .NET 桥。待 121 集成逐场比对 090 的触发位置、可用合法集合及实际回放。未测实机、抓窗、真实日志、网络、模型、账号额度或全局测试。

总控整合修订：特殊主题的完整本人自摸结局追加模拟丢摸恢复标记，关联和牌前摸牌。仅复盘副本演练，不改原始事件或推荐。前缀隔离等 13 项通过。
