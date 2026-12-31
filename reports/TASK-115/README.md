# TASK-115 展示牌谱校验与索引

在 recordschema 的 c164f2c 基线上，使用 Windows x64、Python 3.13.3 和仓库已有的 src.domain.state.validate_move、src.mahjong.shanten.calculate。无新增依赖。在仓库根目录运行

```powershell
python -B -m unittest discover -s tests/TASK-115 -v
python scripts/manage.py check
git diff --check
```

实测 12 项通过，0 失败、0 跳过。管理检查通过，差异检查无输出。测试使用本树 scratch 临时目录，不需要预置牌谱。

## 接入

合入 117 后运行 `python -B tests/TASK-115/schema.py tests/TASK-117/matches`。按文件名排序，仅检查指定目录直接包含的 JSON。成功输出 JSON 数组，每项含 match_id、format、hands、events、decisions。空目录、重名 ID、文件名与 ID 不符、相同事件主体或任何坏记录均非零退出，不输出部分索引。相同事件主体忽略 JSON 键顺序与顶层展示信息，近似换皮和整库配额交 121 复核。

```python
from importlib.util import module_from_spec, spec_from_file_location
from pathlib import Path

spec = spec_from_file_location("demo115", Path("tests/TASK-115/schema.py").resolve())
schema = module_from_spec(spec)
spec.loader.exec_module(schema)
record = schema.load_record(path)
assert schema.validate(record) is None
```

path 指向单份合成 JSON。load_record 在解码阶段拒绝 BOM、非 UTF-8 和嵌套重复键。已解码字典无法恢复丢失的重复键。validate 只读，失败抛 ValueError，局内错误附 1 起事件序号。annotations 可以为空，不要求 117 提供 120 的内容。标题及动作检查中文，拒绝常见路径、账号和控制符，无法在自由文本中识别任意人名，仍需审核来源。

## 离线证据

- 044 的 src/replay/simulation/scenarios.py 仅补 start_game.id=0、包装及末次结算。东风 5 局 15 次、半庄 9 局 27 次，覆盖末局连庄。校验前后深比较一致。
- 测试临时生成 20 份自造短局，调用 CLI 检查，东风和半庄各 10 份，共 120 局，首条 4 局 34 事件 4 次。它们仅用于目录规模和传输测试，未覆盖精选主题。
- 正例另含赤五、手切、吃碰、暗杠翻宝牌、宣言牌放铳、立直扣款、双响、自摸牌形、70 摸流局、可空注释动作。反例含错序、缺界、错座、泄漏暗牌、超张、伪摸切、错误消费、错误连庄、重复和牌、非守恒支付、供托重复入账、提前流局、越界注释、混入身份字段、编码及批量冲突。
- 首局四家各 25000，立直成立扣 1000。和牌 deltas 若已含供托则直接应用，若按仓库计分模块只列零和支付，则供托一次给首位和家。可选结算 scores 仅核对，后局 scores 和最终 final_scores 必须吻合。末局流局剩棒沿用 044 的首位收取、同分座次优先。荒牌支持标准听牌支付，暗手听牌未公开时允许连庄或轮庄。未模拟流局满贯、包牌及地区特殊结算。

## 090 对照与限制

用 git show 只读核对 8c8abb0 的 dotnet/src/Replay/SyntheticMatch.cs、Simulation.cs 及 GameState/Tracker.cs、Transitions.cs。事件保持裸对象，外部 WebRow 连号从 1 起，不向事件注入 seq。decisions 统计自家 tsumo、chi、pon 候选，扣除立直锁定、未翻杠宝牌、末张岭上及首巡九种九牌等明确关闭条件。未重建 C# 的过和记忆、完整动作枚举或吃碰后禁打判定，实开窗口以 090 输出为准。

只检查可见牌、动作与账目。无法由公开流证明暗手、牌山、役种与符番、每次流局原因或所有终局条件。未读取 117 的正式 20 场，未执行 C#，需 121 在集成树逐场回放。未做实机、抓窗、真实日志、模型、账号额度、网络、全局测试、推送或发布。
