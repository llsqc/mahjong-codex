# TASK-089 事件和牌局状态

开发基线 dev/task-089 的 d11622b，固定 Python 对照 a505fbfccfe48917462103a1d20c98828f910412。Windows，SDK 10.0.405，net10.0，xUnit 2.9.3，Test SDK 17.14.1。只读本树 migration/fixtures 合成数据及 008、032、050、074 等旧实现和用例。无新增包、公共契约或工程修改。

## 复现

在 cs-state 根目录 PowerShell 执行。包源仅为子总控现有只读缓存。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES="$PWD/../scratch/packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet restore tests/GameState.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/GameState.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原六个工程成功。仅 GameState.Tests，29 通过、0 失败、0 跳过。VSTest 提示未设 VSTEST_ARTIFACTS_DIRECTORY，使用默认用户临时目录，未修改公共测试配置。

| 证据 | 数量 | 比较内容 |
|---|---:|---|
| ParityTests.EveryRow | 3 | 080 state 东风 11 行、半庄 11 行、错座 4 行。082 严格比较每行 source_seq、末事件、决策编号、决策快照、完整合法结果及两次错误码 |
| ParityTests.BothSources | 2 | 080 sources 两赛制各 5 行网页事件与独立模拟观测。碰后手牌、赤牌、called_by、副露来源、分数等全 State 及逐项有序 Action |
| StateTests | 24 | 四座轮转、跨局和同牌新巡、历史、隐牌、70 摸、吃碰明暗加杠、迟到指示牌、立直与记忆、多人荣和、手动输入及失效路径 |

固定 5 例最终差异 0，未改期望。首轮测试投影的 Select(...).Last() 被 LINQ 优化跳过前序 Feed，双来源 2 例报 web_state_invalid，改为完整枚举后通过。080 未导出记忆及手动输入逐字段基准，另用合成断言，未声称旧测试全量等价。

## 下游接入

命名空间 MahjongCodex.GameState。081 ITracker 未改。每个实例仅处理一场比赛，单写者。

```csharp
var tracker = new Tracker(session, matchId, matchFormat);
TableSnapshot turn = tracker.Feed(row);
DecisionContext? context = tracker.Context;
HandPrefix? prefix = tracker.Prefix;
Summary? memory = tracker.Memory;
```

- **093** 构造签名 Tracker(TableSession session, string matchId, string matchFormat)，要求 AkagiLog、无斜杠的非空唯一比赛名和 east_only 或 hanchan。每次可信 start_game 新建实例。先让 084 Guard 检查所有行的连续性和重放，只将 Apply 的 MjaiEvent 交给 Feed(WebRow row)，可传 row with { Live = row.Live && guardResult.Allow }。Drop 不推进，Reset 清空并取消。外层 Sequence 严格递增，可被响应或去重行占号。可选内层 event.seq 连续校验，缺省从 start_game 的 0 开始按事件行递增。没有内层序号时，整段缺失且轮转仍成立只能依赖外层 Guard。首错 ContractException.Code 为 web_state_invalid，清除前缀、窗口和记忆，后续为 desynchronized。调用 Guard.Desync() 并丢弃跟踪器，等待新开局。
- **092** 仅 turn.Key 非空时建立窗口，编号为 matchId/局实例/SourceSeq，Deadline 为触发行 Seen 加 5 秒。按 081 IMatcher.Feed(WebRow row, TableSnapshot? turn, TimeSpan now) 传入同窗触发行和后续响应，下一事件撤销旧窗。非决策可有 State 和 Prefix，Key 与 Legal 同为空，历史只重建。保留响应先到匹配职责，bot_reaction 不送 Tracker。
- **091** 使用 turn.State、turn.Prefix、turn.Legal 和 turn.IsCurrent，参考再核验 Accepts。Tracker.Context 为同次 Feed 的不可变 DecisionContext(DecisionKey Key, HandPrefix Prefix, ActionWindow Window, PassedWin Passed, WinEvents Scoring, Summary Memory)，进入异步前一起保存和核对 Key。087 Rules 默认 web/strict/waits，经 Inspect 保守筛选本人摸牌和吃碰后无特殊按钮窗口。缺指示牌、可能存在特殊选择、规则差异或过和未知时不发建议。Summary 只含本局估算和变化项，按宣言舍牌记威胁，真实 State 等 reach_accepted 扣分并加供托。局终清空记忆。点数为普通非赤自摸假设区间，不作为真实摸牌或可行动作。
- **090/096** HandPrefix 保存 MatchId、HandId、SourceSeq、Opening、Events、Markers、Ended。Opening 为独立的 13 张局初 State。跨局重置，局终结果不推算结算点数。仅保存 085 所需三种额外标记，按输入顺序保留 AfterEvents（已发生领域事件数）、Kind、Actor、Tile，含同位置标记。096 在有可信完整前缀时用同一 context.Key、context.Prefix.Opening 及逐项映射的 Marker(AfterEvents, Kind, Actor, Tile) 构造 085 ReplayContext，禁用当前牌倒推。GameState 不引用 Akagi。网页只用匹配响应，禁止调本地 worker。视觉来源需 095 独立提供可信前缀与开局，不能借网页补齐。
- **手动与模拟观测** Snapshots.Manual(IReadOnlyDictionary<string,string> options, string profile) 返回 State，沿用 --hand、--draw、--format、--round、--scores、--dora、--riichi、--rivers、--melds，未给的信息保留未知，HistoryComplete=false。Snapshots.Observe(TableSession session, long sequence, bool live, State state, string decisionId, ActionWindow window, TimeSpan deadline, IRules rules) 返回 TableSnapshot，仅供 SteamVision 结构化观测，未知关键字段停用，单帧 PrefixComplete=false。

## 限制

未做真实视觉、日志、账号、额度、网络、外部服务、推理、跨项目运行联调、全局回归、性能验收或发布。无文件导入导出、控制台或配置持久化，手动输入仅负责快照构造。090/093/095/096 各自验证回放、调度、观测和组装。无需共享变更。
