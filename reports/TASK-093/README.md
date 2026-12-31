# TASK-093 网页离线闭环验证

开发基线 c0b649a，Windows，SDK 10.0.405，net10.0 Release。沿用 079 集中依赖及锁文件。080 合成基线 a505fbf，经 082 Fixtures.Load 校验，取 match.repeated_east_only 和 match.repeated_hanchan 两组各 14 行的 data 写入本树 scratch/logs 下独立临时会话。用例结束清理各自文件。未运行旧 Python 测试。

## 复验

从 cs-web/dotnet 用 PowerShell 执行。

```powershell
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
dotnet restore tests/WebFlow.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/WebFlow.Tests --no-restore -c Release
```

初次 Join-Path 对 PathInfo 取 Parent 失败，首次还原使用默认包目录及指定离线源。修正后重新锁定还原，确认 project.assets.json 的 packageFolders 仅本树 scratch/packages。首次测试模拟模型清单遗漏 hidden=false 导致预检拒绝和等待超时，重建曾遇测试进程占用 DLL。等进程结束、补全模拟协议后通过。未修改生产校验。

## 结果

限定项目 20/20，0 跳过。真实 C# Tail、Guard、Tracker、Matcher、Scheduler、DecisionClient，只有 ISimulatedTransport 使用内存 Peer。测试时钟为 ManualClock，TimeProvider.System 提供异步超时保护。阶段按触发行 Seen 计，未做性能计时。

- 双赛制各两巡。第一巡发现后 250 ms 收到参考，Advice.Elapsed 等于 250 ms。合法参考 a1，模拟最终 a2，来源 Cloud。编号 web-1/1/2、web-1/1/10，前缀按旧 flow 的 match 命名替换夹具 synthetic。重复输入无二次展示，第二巡时间戳过早的同牌响应无请求。每种赛制各两次模拟 turn/start。
- 历史完整行及跨初始边界半行仅重建。实时半行拼接、先到参考可正常完成。缺开局、缺参考、误配、同批已经打牌均零请求零展示。错误决策编号只允许有效参考兜底。
- 沿用 Python web/flow 的 5 秒总限，传 Tracker.Deadline 为 Opportunity.GameDeadline，使 091 预留 1.5 秒。3500 ms 才到的参考不发请求，已发请求在该点超时返回 Akagi a1，5000 ms 起禁止展示。操作、乱序、截断、关闭、取消和过期撤销在途任务，延迟响应无展示。截断后新开局重建调度器，较小行号仍可正常给出 web-2/1/2。
- 跨局连续输入正确返回 web-1/2/6。另测在第二局触发和正确响应之间重放第一局原响应，084 Drop 后 092 看见序号跳跃，关闭匹配，正确响应也不给建议。首次按可恢复预期验证失败，核对 092 交接后拆分连续和重放用例，保留该保守漏报。未改序号或绕过上游去重。其余已测断言无未解释差异。

## 096 与 097 接线

```csharp
var timers = TimeProvider.System;
var clock = new MonotonicClock(timers);
using var client = new DecisionClient(connect, clock, timers, Scheduler.DeadlineFor);
await using var flow = new Flow(path, new TableSession(TableSourceKind.AkagiLog, generation),
    format, clock, timers, client,
    ex => ex is CodexFailure f ? f.Kind : AdapterFailure.Unavailable);
var advice = await flow.PollAsync(token);
```

类型位于 MahjongCodex.Domain、Decision、Codex、WebFlow。connect 为 Func<ISimulatedTransport>，每个源独立 client 和递增 generation。format 为 east_only 或 hanchan。path 只指合成 logs/<会话>/inspector.jsonl。创建时固定历史边界。串行反复 PollAsync，每批最多一个新结果，不等待云回复。IsPending 表示已提交尚未收取。097 可按 Snapshot、Sync、ActiveKey、Advice.Key 与 Elapsed 记录阶段，不记录原行或路径。096 展示前再核活动会话与 ActiveKey，键失效或不同立即清屏。空返回也要检查键。取消令牌只针对本次 Poll，切源先撤销显示权限、串行 DisposeAsync 再释放 client。禁止并发轮询或释放。

仅验证合成摸牌闭环，未全验副露、特殊按钮、宿主切源、真实操作倒计时、性能或完整 Python 逐字段对照。未用真实日志、实机、网络服务、账号、额度、推理、视觉、worker、全局测试或发布。
