# TASK-090 回放与诊断 · REVIEW

dev/task-090，起点 110db30，089 验收实现 888ca849。Python 合成对照 a505fbfccfe48917462103a1d20c98828f910412。Windows x64，SDK 10.0.405，net10.0，xUnit。只读本树旧实现、080 固定合成样本。未改工程、依赖、锁文件或公共接口。

## 复验

从 cs-replay 根目录执行。只读指定离线源，本树独立包目录。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES=Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Replay.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Replay.Tests --no-restore -c Release
dotnet test tests/Replay.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原 7 工程成功。最终两次各 24 通过、0 失败、0 跳过。VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，回退用户临时目录。未改公共配置。

## 合成证据

| 测试 | 预期与实测 |
|---|---|
| OrderedWindows、PonUsesRealPostCallActions | 082 Fixtures.Load + ParityAssert，state 双赛制各 11 行逐行比较决策编号、末事件，4 个窗口完整 State 和有序动作。sources 两例仅取 AkagiLog 碰后完整状态和有序动作。4 例所比字段差异 0 |
| WholeMatchRepeatsWithSameSeed | 移植 044 的公开事件日程，补 089 所需座位和事件外层。东四、南四各连庄一次，共 5/9 局，15/27 个唯一窗口，42 次玩家出牌均可比较。每赛制新实例、种子 90、ManualClock 起点 10 秒复跑两次，动作 JSON 序列与完整报告序列化一致 |
| FutureAndHiddenDrawAreIsolated、HistoryAndDuplicatesDoNotTrigger | 更改他家暗摸仍不可见，建议不变。截断首窗后设置抛错哨兵，首条建议不预读。历史仅重建，重复决策只计一次 |
| ObservedPlayerAndReferenceAreIndependent | 构造参考与模拟答复。最终建议交付 2/2，云端与参考一致 0/1，实际改选 1/1，参考兜底超时原因 1/2。缺实际动作保持未知 |
| PercentilesRetainFailuresAndSeparateMisses | 1–20 ms 决策耗时含第 20 次缺答，另有 1 次明确漏检。成功 19/21，失败 2，决策样本 20，中位 10.5 ms，最近秩 P95 为 19 ms。无样本返回 null |
| 脱敏 | 注入合成路径型编号、异常文本、理由。序列化报告不含标记、事件原文或牌值。仅内部按 TableSession 和决策编号摘要去重，报告使用顺序号及合法列表下标 |

## 失败记录

以下为主动注入并断言通过的结果。所有有效机会按一次终态计入分母。

| 注入 | 实际保留结果 |
|---|---|
| 首窗缺答、异常、内部取消、抛超时、跨代答复、同 ID 非法牌、空理由 | 7 组各 2 窗，首窗依次 NoAnswer、Error、Cancelled、Timeout、Stale、Invalid、Invalid，均未交付，次窗均交付 |
| 首窗耗时恰好 5000 ms | 两窗同 Seen，首窗晚到、次窗开始已过期，Timeout 2/2，交付 0 |
| 调用方中途取消 | 记 Cancelled 1 次，向调用方传播取消 |
| 两次跨代参考 | Invalid 2/2，决策调用 0 |
| 两次缺答 | 首窗仍记下一条本人实打，改选未知，次窗无实打保持未知 |
| state.wrong_actor、缺行、未来 Seen | 每组 SourceFailures 1。错座首错即停，缺行前已记录的 1 窗保留。无合法窗口的源故障不虚构决策机会 |

## 接入与限制

MahjongCodex.Replay 中 Simulation(rows, session, matchId, format, clock) 实现 ITableSource，输入为连续的纯合成 MJAI WebRow，Seen 不晚于同一注入时钟。可用 SyntheticMatch.Rows(format, clock) 从开局生成到终局。089 Tracker 负责状态、事件投影与合法枚举。跨比赛使用新会话或唯一比赛编号。调用方负责释放源。

OfflineReplay(clock, decision, diagnostics, reference) 实现 081 IReplay。仅用 SeededDecision 或内存桩。可选 reference 回调只接收当前窗口。单写者，每批同版本同证据类型用独立 Diagnostics(version)，明确漏检用 Missed(key, format) 补录。Report() 返回不可变快照，按来源和赛制分组。只序列化报告，Advice 本身含业务编号与理由。状态耗时仅 Simulation 可得，总耗时从 Seen 起算，普通快照从接收起算。阶段缺测不填零，成功指离线合法且及时返回，理由仅查非空。调用方需配合取消，未模拟强制抢占。

080 无独立 replay、reviewlog、metrics 期望。044 的结算与局序是合成输入，未独立复算赛制结算。081 Advice 不含独立原始答复、理由修正或渲染信号，只比较可见终态，不推断未观察结果。无旧 Python 全量等价、实机性能或展示成功率结论。未运行其他卡测试、全局测试、真实日志、实机、账号、额度、网络、推理、推送或发布。
