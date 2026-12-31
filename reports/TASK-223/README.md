# TASK-223 合成牌局会话

基线 cc34c9d0f320630de6f4d8880d500a39ee017669。Windows x64，SDK 10.0.405，net10.0-windows 与 net10.0。无新依赖。

## 给 225 / 227 的装配

在已有 Dispatcher 上调用，选择取消时直接结束。注入独占模拟传输工厂，配置文件与演示隔离。以下函数可放在装配类中。可执行的内存装配见 dotnet/tests/App.Tests/Task223/LifecycleTests.cs 的 Create、SelectAsync、WarmupIsOptionalAndReused 和 SameDecisionDifferentGeneration。

```csharp
using MahjongCodex.App.Runtime.Contracts;
using MahjongCodex.App.Runtime.Discovery;
using MahjongCodex.App.Runtime.Sessions;
using MahjongCodex.App.UI;
using MahjongCodex.Codex;
using MahjongCodex.Domain;

static async Task RunSelectedAsync(string confirmedSyntheticLogs, string isolatedSettings,
    string format, Func<IReadOnlyList<LogCandidate>, Task<Guid?>> choose,
    Func<ISimulatedTransport> connect, ISessionDisplay sink,
    Func<DesktopSession, CancellationToken, Task> untilClosed, CancellationToken lifetime)
{
    var discovery = new SyntheticDiscovery();
    var choices = await discovery.DiscoverAsync(confirmedSyntheticLogs, lifetime);
    if (await choose(choices) is not Guid id) return;
    var timers = TimeProvider.System;
    var services = new SessionServices(new MonotonicClock(timers), timers, connect);
    await using ISyntheticSession session = new SyntheticSession(services, warmup: true);
    var desktop = session.AttachDisplay(isolatedSettings, sink);
    var binding = await discovery.BindAsync(id, lifetime);
    var table = await session.StartAsync(binding, format, lifetime);
    try { await untilClosed(desktop, lifetime); }
    finally { await session.StopAsync(table); }
}
```

- StartAsync 接管绑定，失败也释放。只接受 219 的 SyntheticDiscovery.OpenTail。切桌在同一实例上重新选择并 StartAsync，旧代完全退出后才接新代。绑定代号仅在该实例内唯一。切换前端实例时一并隔离订阅。停止命令、生命周期取消和 DisposeAsync 都会停读。失焦由 225 调 StopAsync 并清屏。
- 每次串行轮询结束后按注入计时器等待 50 ms。后台复核、读取和推进，返回原上下文发布。每次打开均由 219 校验句柄。截断、替换或失读注销绑定，整代 Disconnected 后需重选。内容损坏沿用 Guard 去重和失步恢复，等可信 start_game。历史及跨边界半行只重建。局终等下一场，沿用递增 web-N 和独立的展示序号。
- ISessionDisplay.Present 接收 DesktopSession 快照及“参考未确认”状态，225 以该回调为准。Matcher 只返回唯一命中或空，缺失及歧义同样不提交推理。Revoke 按代与键撤销，空键清整代。接收方需忽略旧代，不能保留旧建议。回调应短小，避免阻塞 Dispatcher。
- Flow 新增 Tail 构造、Budget 和 Unconfirmed 只读属性。新链路复用触发时的 ResponseBudget，3500 ms 截止等参考，未确认传空集合，交付前按同一预算、键和取消状态复核，超过 4500 ms 撤销。DesktopSession 对 Cloud 另有严格的 3500 ms 截止。保留路径构造和原宿主入口。
- 221 预热默认关闭，示例显式开启，单代一次异步预热，上限 1 秒，失败允许下次决策冷连。请求等待预热计入本巡预算。工厂须快速返回并只提供模拟传输。宿主释放 DecisionClient 并等在途调用退出。227 使用 220 子进程时由组合根另持传输引用，按 221 报告等待 DisposeAsync 完成进程清理。本卡未启进程。

## 定向复验

```powershell
dotnet restore dotnet/tests/App.Tests/App.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task223
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原成功。添加用例前筛选无匹配，随后 12/12、两轮 15/15、最终两轮 17/17，无失败或跳过。首轮 xUnit1013 已改为显式接口实现。VSTest 提示使用用户私有临时目录。覆盖东风与半庄乱序响应、局终再开、历史整行与半行、同巡换代和过期撤销、歧义、挂起时舍牌、损坏重同步、轮换与截断重选、取消与关闭、预热复用和挂起释放、模拟连接故障降级及下一巡重连。使用合成夹具、内存传输、手动单调时钟和系统轮询计时器。未验证实机、真实服务、真实日志、进程、视觉、全局回归或发布。
