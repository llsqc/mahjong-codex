# TASK-218 正式运行模式与共享接口

基线 ea3867005bfdc09d09b9fd6a5e221606fce6a7e0，Windows x64，SDK 10.0.405，net10.0-windows，沿用项目锁文件，无新依赖。只做启动选择与 App 边界。

## 路由

- 无参数继续走 StartupPolicy.DemoDirectory。存在 demo-v1 时仍由原 DemoLibrary、ShowPlayback、ConfigureDemo 加载。普通目录缺库仍走 ShowAssistantAsync(null)，portable.flag 缺库仍报错。保留 R2 配置校验和故障提示。
- 本卡选用单独参数 --synthetic-log。仅向已注入的选择流程传递取消令牌，不传路径，不依赖设置。当前组合根传 null，拒绝并返回非零。任何未知、重复、附带路径或真实请求均拒绝，提示不回显参数。未添加真实适配器、自动发现、占位页或配置键。
- 仅 225 装配后提供选择流程。其异常应由选择流程在本地脱敏处理，取消后释放并正常结束，不能重入演示或读取默认目录。

## 219、223、225 装配示例

以下示例描述注入顺序。choose 由 225 等待用户选择，空选直接返回。makeSession 是 223 提供的工厂，connect 只允许模拟传输。每次打开选择流程构造独立对象，关闭时释放。由 225 将完整流程作为 StartupRouter.RunAsync 的 synthetic 参数传入。

```csharp
async Task SelectAsync(ISyntheticDiscovery discovery, string confirmedSyntheticRoot,
    Func<IReadOnlyList<LogCandidate>, Task<Guid?>> choose,
    Func<SessionServices, ISyntheticSession> makeSession, Func<ISimulatedTransport> connect,
    ISessionDisplay panel, string isolatedSettings, string confirmedFormat,
    Func<DesktopSession, CancellationToken, Task> showUntilClosed, CancellationToken token)
{
    var candidates = await discovery.DiscoverAsync(confirmedSyntheticRoot, token);
    if (await choose(candidates) is not Guid id) return;
    token.ThrowIfCancellationRequested();
    var time = TimeProvider.System;
    await using var session = makeSession(new(new MonotonicClock(time), time, connect));
    var desktop = session.AttachDisplay(isolatedSettings, panel);
    var binding = await discovery.BindAsync(id, token);
    var table = await session.StartAsync(binding, confirmedFormat, token);
    try { await showUntilClosed(desktop, token); }
    finally { await session.StopAsync(table); }
}
```

- 219 只接受显式合成根，候选 Guid 仅在本次清单有效，标签脱敏。BindAsync 拒绝过期、伪造或异根选择。VerifyPathAsync 在绑定和每轮读取前复核，路径只传给宿主，不得进入展示、诊断或持久化。SessionFile 是 WebStream 内部类，可在 219 的 WebStream/Discovery 内复用。
- 223 在同一 Dispatcher 上使用 new OfflineHost(model, services.Clock, services.Timers, services.Connect)，由 host.AttachDisplay 返回 DesktopSession 并 Attach 到 sink。StartAsync 接管绑定，失败也释放。按绑定复核、BindLogAsync、确认 Session 与 FocusAsync、串行 PollAsync 的顺序接线。换源先撤销旧代，旧 StopAsync 不得影响新代。取消、失效及退出须停读并释放绑定。复用同一宿主的代号和单调时钟，224 继续依赖 Domain.IClock。
- 225 使用独立设置文件，禁止复用 config/demo.json、手动指定真实目录或把来源写回演示。ISessionDisplay.Present 使用原 DisplaySnapshot，按当前 TableSession 和 DecisionKey 验证。Revoke 的空键表示清整代，迟到旧键无效，主面板和悬浮窗同步撤销。重建宿主须隔离旧订阅，代号仅在宿主内唯一。

## 接口风险与复验

SessionFile 要求 logs/<会话>/inspector.jsonl。Tail 按路径重开文件，单次路径复核不能保证后续打开仍是同一对象。219 应在绑定有效期保护目录与文件身份，223 在身份失效时先撤销并阻止继续读取。若需改动 Tail 或 SessionFile 的打开接口，请子总控协调，218 未越界修改。未验证文件竞争、轮换与真实装配。

```powershell
dotnet restore dotnet/tests/App.Tests/App.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task218
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原成功。首轮 8/9，合成文件目录缺 logs 层导致 Session 为空，改用本树 scratch 下规范路径后 9/9。补充损坏库分支及从有效配置注入来源的验证后 10/10，0 跳过。测试以回调验证路由，模拟加载失败，用最小合成牌谱验证便携配置，以空合成日志和 OfflineHost 验证东风切半庄、旧代停止无效、取消释放及再次启动。VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，使用默认临时目录。未运行 109 全矩阵、20 场回放、UI、实机、真实日志、账号额度、推理或外部服务。视觉待 225/227/228。
