# TASK-091 决策与校验 · REVIEW

cs-decision，dev/task-091，起点 110db3054fbc0220a3db9f9556eeada959a628a3。Windows x64，SDK 10.0.405，net10.0，xUnit 2.9.3，Test SDK 17.14.1。仅合成样本，固定 Python 对照 a505fbfccfe48917462103a1d20c98828f910412。081 契约和 082 Fixtures、ParityAssert、ManualClock 直接使用。

## 复验

从本树根目录执行。还原仅用指定缓存，8 个项目成功。最终连续两轮 Release 各 64/64，0 失败，0 跳过，无编译警告。VSTest 提示临时产物目录回退。

~~~powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Decision.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Decision.Tests --no-restore -c Release
dotnet test tests/Decision.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

可选复算增量合成基准，在根目录运行 `python -B tests/TASK-091/export.py`。两次 turns.json SHA-256 均为 3F3067DBCD445937163DA095409309F5F450567CD4BA5E9D11ABDFC1B6175AE0。C# 测试直接读已提交结果。导出仅用 080 state 的事件、局面与候选，调用只读 Python collect、contextual_comparison、for_discards 和当前牌形 _order。未运行旧测试或模型。

## 对照与故障注入

| 组 | 证据 |
|---|---|
| Delivery 10 | 东风、半庄各 5 条。089 Tracker 逐行消费合成事件，模拟已匹配 a1 或缺参考。精确比较 reference、request_count 和完整 delivered 数组。正常各 1 请求、1 云建议，4500 ms 各 1 请求、1 Akagi 兜底，125 ms 取消各 1 请求无建议，已过期和缺参考零请求零建议。081 无建议用 null，不比 Python 内部无动作 ticket.result |
| Verify 4 | 080 verify 全字段对齐，另拒绝篡改未见数。重建选择动作的事实，原回答不得直接展示，错局、非法动作、未知事实拒绝。计分证据只认内部本次计算 |
| EveryTurn、RealOfflineRank 各 2 | 两赛制各 11 行、2 个窗口。按序比对状态、完整动作、每巡 65 条事实，共 260 条。087 Rules 重枚举，088 Search.Rank 实搜并复用缓存。52 个排序位置一致，4 次离线首选 a4，逐项比对理由。模拟云可选参考子集以外的 a0，引用另一动作的理由由本地重建 |
| ContextMustMatchAfterCall 2、Reaction 4、EastFourth 2 | 两赛制碰后各 11 动作，已结束上下文拒绝。080 calls_red、clear 复算 7 和 2 动作，含赤牌消耗、过牌、过荣振听、和牌支付与顺位。东四局区分两赛制，立直风险标估计，未确认现物不能写为安全 |
| RejectBeforeSend 15、OnlyVisionUsesWorker 1 | 缺参考、换代、错来源、旧编号、非法排名、缺动作或编号错绑、历史、失同步、前缀缺失、预取消、过期、按钮及末事件错误均零请求。日志路径不调 worker，结构化合成 SteamVision 仅调用内存替身 |
| Failure 10、Absolute 8 | 同步及异步传输故障、非法或空回答、超时与适配器分类。取消不兜底。首次机会起算，4499/4500/5000 ms、游戏余量 1500 ms、短时 2999 与 3000 ms 边界 |
| IgnoredCancellationCannotLeak 2、TimerTests 2 | 同窗并发、换巡及主动取消使不配合客户端的旧回答无效。已耗 1800 ms 仅再等 2700 ms，手动触发定时器，返回一次兜底并取消传输。短时先提交一次、立即兜底、撤销后迟到无交付 |

以上比对未解释差异 0。初编译修正 TimeSpan 比较和未使用变量。扩展首轮 57/58，4499 ms 用例混用手动时钟和系统定时器，改为一致的手动定时器并独立验证挂起超时。扩展 63/64 时新建东四测试沿用半庄南场，显式设置东场后通过。未改 080 期望。

## 给 093、096 的接口

- MahjongCodex.Decision.Scheduler 实现 IDecision、IDisposable。按 TableSession 新建，注入同基准 IClock 和 TimeProvider。无 client 为离线，传 ICodexClient 为深度，可注入 ILocalWorker、IRules、ISearch。适配器由调用方持有和释放。086 构造时传 Scheduler.DeadlineFor 作为 deadline，调度器传 `classify: ex => ex is CodexFailure f ? f.Kind : AdapterFailure.Unavailable`。按本地 Request 实例关联时限，不进 v1。
- IDecision 标准入口按 Tracker 的 Deadline 减 5 秒还原 Seen，仅处理无特殊按钮的摸牌和吃碰后窗口。有倒计时、特殊按钮或 089 上下文时调用 `DecideAsync(turn, bound, new Opportunity(context.Window, seen, gameDeadline, Context: context), token)`，seen 为触发行首次机会，游戏绝对截止未知传 null。可显式传 Style 和 Endgame(目标, MatchRules)。Context 须来自同次 Feed，核对开局、事件、手牌及局况，缺 Context 时依赖上游可信快照。必须有完整非空前缀、同步实时窗口、至少两项完整合法动作。
- 每个窗口只提交一次。网页先等待 092 匹配，再传 BoundReference，缺失作为终态。新序号取代旧任务。失同步、失焦、操作、截止缩短或换代主动 Cancel 或取消外部 token，清屏并在展示前再核活动 Key 和时限。拒绝、取消、过期返回 null。AdviceSource.Akagi 对应旧 fallback，完整动作只从本轮集合取。短时余量不足 3 秒仍发有效请求但不等待结果。
- 离线优先已确认和牌，其余用 088 的舍牌和立直顺序，纯鸣牌选择无可用效用排序时不猜。终局实现目标边界、同分、立直供托、现物、过荣、荣和支付与局界。088 只提供风险文本，保留完整估计，未从中文反解析点数。未复刻旧假设放铳损失、等基本点换家对比及本地策略文案。081 不含观察器和复盘票据，未移植 Python CLI 或审计状态。
- 无共享签名或依赖变更。仅 ICodexClient、ILocalWorker 内存模拟，未接 086 传输、092 匹配、093 全链路。未做实机、真实日志、网络、账号、额度、推理、全局测试、性能验收或发布。
