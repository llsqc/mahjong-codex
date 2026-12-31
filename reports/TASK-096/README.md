# TASK-096 Windows 应用组装

dev/task-096，cs-host，基线 50ac0aa5d753d88318889fd9691822c0fad31cca。Windows x64，SDK 10.0.405，net10.0-windows，xUnit 2.9.3，Test SDK 17.14.1。沿用 080/082 基线 a505fbf 的 match.repeated_east_only 与 090 SyntheticMatch。项目、包版本、锁文件均未改动。

## 复现与结果

在 cs-host/dotnet 下执行 PowerShell。还原只读指定离线源，包落入本树。仅编译 WPF，测试不创建 Application、窗口或真实进程。

```powershell
$env:NUGET_PACKAGES = Join-Path (Split-Path (Get-Location)) 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet restore tests/App.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/App.Tests --no-restore -c Release
```

锁定还原成功。最终两次各 17 通过、0 失败、0 跳过。仓库根执行 python scripts/manage.py check 和 git diff --check。未运行全局测试。

|无窗口场景|例数|预期与实得|
|---|---:|---|
|启动策略|1|非 x64 拒绝，来源未选，两路未就绪|
|双向切换、日志截断及过期、在途模拟传输切换|3|同编号 web-1/1/2 的旧端口投递两次均未显示，新代仅展示本轮模拟 Codex。空轮询也清屏。挂起请求收到取消且传输关闭|
|失窗、空帧、跨代上下文、换巡、缺上下文与失同步|5|无像素假句柄各释放一次，失效后暂停解绑。旧参考与缺失参考均不调假引擎。新快照取消前一巡|
|退出及释放|4|挂起传输、排队句柄、切源或退出时并行在读与假 worker 均收尾，假进程无遗留|
|释放异常、部分初始化失败|2|清理其余资源，释放失败锁定后续绑定。初始化异常不显示原文，可重新显式绑定|
|独立回放|2|东风 15、半庄 27 个机会，失败及源错误均为零，仅种子决策|

开发时修复了启动类型名与 WPF 事件冲突。初轮 6 个结构化用例因 LINQ Last 优化跳过开局失败，改为顺序物化三行。扩测时一例在假 worker 异步清理前读取布尔值，改为等待取消完成信号，并让假 worker 释放等待收尾。最终没有未解释差异。此次依据 sources.md 校验宿主行为，未重跑 Python 或宣称跨语言全量一致。

## 接线与 097 入口

- 入口位于 MahjongCodex.App.OfflineHost，仅供显式合成输入。使用同一 IClock 构造 ShellViewModel 和宿主，注入 UI 排队函数、TimeProvider、每连接新建的 ISimulatedTransport。测试见 HostTests 与改编自 093 的 Transport。ManualClock 决定业务时间，TimeProvider.System 用于超时保护。所有协议应答均为内存桩。
- 单个宿主在同一调度线程调用。先 BindLogAsync(合成 logs/会话/inspector.jsonl, format) 或 BindVisionAsync(假 WindowId, format, 订阅, 假 worker 工厂, 可选 SteamRegions)。format 用 east_only 或 hanchan。核对 Error 和 Session，按该代 FocusAsync(session, true) 后才能提交。失焦、失窗和无效观测要求显式重新绑定。StopAsync 或 await DisposeAsync 回收。先解绑清屏，再取消、停订阅、清缓存、等待操作结束并释放。释放失败保持暂停。
- 网页串行 PollAsync(session)，读取 Pending、ActiveKey、Snapshot，排空 UI 队列后检查 Panel。093 Flow 独占文件与匹配，使用独立 086 DecisionClient 和 091 调度，不调本地 worker。空结果也比较有效键，文件轮换后用独立展示序号。仅用 scratch 合成文件，调用者负责输入来源。计时建议用 MonotonicClock，分离冷暖轮次。需要原始 Advice.Elapsed 用 093 Flow.PollAsync，宿主只向 094 端口投递。不得由模拟推算真实延迟。
- Steam 用 CheckFrameAsync(session) 消费 095 状态，ObserveAsync(turn, context, seen) 独立接收可信结构化合成输入。测试用 090 合成行和 089 Tracker 在夹具中单独构造同编号场景，不取活动日志补牌。091 复核完整前缀及合法集，按当前快照和键将 089 Opening、有序标记映射为 085 ReplayContext。只注入 ILocalWorker 假实现。单帧无完整前缀不能开启深度。无识别器或真实事件生产者，不能据此启用 Steam。
- 独立 OfflineHost.ReplayAsync(format, version, seed, clock, token) 走 090 Simulation、SeededDecision、OfflineReplay，逐批新建 Diagnostics，仅返回 ReplayReport。不可混作全链结果。宿主无基准 CLI。

## 098 入口与限制

dotnet/src/App/App.csproj 为 WPF WinExe，入口 App.xaml / App.OnStartup。仅检查进程架构、打开 094 默认设置、提示未验证来源关闭并显式退出。未注册实机外设或离线测试后门，无自动恢复目标、配置读写和命令行开关。候选配置迁移与回退需独立副本。保留 win-x64 限制，不带测试桩、合成文件、包缓存、worker、模型、凭据或 Python。打包和净机验证另行安排。

未启动主程序、窗口或悬浮窗，未用真实日志、像素、实机、网络、账号、额度、推理、真实 worker 或发布。焦点、穿透、DPI、配置持久化、实际进程退出、性能与 028 完整联调未验，需后续分卡和明确授权。
