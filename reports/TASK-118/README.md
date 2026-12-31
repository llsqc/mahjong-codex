# TASK-118 特殊牌型与攻守片段

东风战、半庄战各 9 段，共 125 条合成事件、31 个检查点。每段从独立局面开始，末尾停在待讲解的动作窗口。无结算、无对局结束事件，不计入 TASK-117 的 20 场。

## 复验

在本树根目录用 Python 3.13.3 标准库运行。第一条只读复验，第二条按需重建本卡 JSON。

```powershell
python -B -m unittest discover -s tests/TASK-118 -v
python -B -m tests.TASK-118.situations118
```

10 项通过，0 跳过。生成时逐个窗口调用规则枚举，核对按钮是否完整、动作种类和关键牌。测试重新生成并比较所有文件，检查重复键、可见性、索引与前缀。另用独立 Tracker 从头回放每个前缀。缺摸、非庄起摸、错误副露来源、消耗未持有的牌、错误立直接受者、未杠翻宝均在内存注入，六项均返回 web_state_invalid。拒绝错误副露同时受来源、牌形及手牌检查保护，统一错误码不细分内部原因。

## 给 205 的展示入口

从 [partial/index.json](../../tests/TASK-118/partial/index.json) 读取 clips，按 format 过滤，在同目录打开 file。索引及片段均要求 partial 为 true。以 (clip_id, seq) 定位，seq 从 1 起，triggers 对应 checkpoints。每段新建会话，只向回放器传 events，展示到 events[:seq] 再揭示该点 text 和 expected。expected 是动作种类，空数组表示规则无可选动作。按钮、过荣选择和抢杠条件由合成脚本提供。禁止将说明或未来事件送入决策输入。

| 文件后缀 | 演示重点 |
| --- | --- |
| pressure | 两家立直，手切共同现物，第三家仍有风险 |
| chi / seat | 上家可吃赤五或普通五，吃后限制食替。对家同牌不能吃 |
| pon | 两张役牌可碰，不能大明杠，碰后直接打牌 |
| kan | 东风碰杠选择，半庄暗杠，翻宝与补摸 |
| pass | 八筒过荣，同巡赤五筒不能荣。自摸一巡后比较临时振听解除和立直振听持续 |
| pairs | 六不能补对，赤五完成七对，验证 25 符和一枚赤宝 |
| orphans | 缺一种幺九牌的国士抢暗杠，核对役满 |
| placement | 庄家打二筒可吃、荣或过。按荣和直击 1300 点推算东四第二升第一、南四第四升第三，未写入结算 |

## 来源与边界

本卡手工构造可见牌、分数和事件。复用 TASK-046 的 Hand 投影与探针、TASK-100 的网页状态跟踪方式，沿用 TASK-105 的手标预期与顺位对照思路。规则采用 synthetic、严格食替，未校验隐藏手牌、完整牌山、此前轮庄或最优策略。对手起手与暗摸均以 ? 隐藏。过荣通过已核实的荣和窗口及 PassedWin 表示，裸 MJAI 没有 pass 行。

按 docs/18-demo-records.md 只读核对 8c8abb0 的 Replay/SyntheticMatch.cs、Simulation.cs 和 GameState/Tracker.cs、Transitions.cs。保留 start_game.id=0、四家起手、赤五牌码、宣言及接受顺序、杠后翻宝补摸。接入 090 时每段独立使用 AkagiLog 会话、模拟时钟、从 1 连续递增的 WebRow，data 仅含 kind=mjai_event 与 event，片段结束即停止枚举。090 的本人摸牌及副露后决策窗口不能代替旁路荣和与过荣证据。仅核对源码和 Python 离线回放，未执行 C#、整场门禁或真实联测。完整场次由 117 提供、121 逐场复验。
