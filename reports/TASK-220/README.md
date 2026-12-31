# TASK-220 标准流适配复验

基线 ea3867005bfdc09d09b9fd6a5e221606fce6a7e0，Windows x64，.NET SDK 10.0.405，net10.0 Release，Microsoft.NET.Test.Sdk 17.14.1，xUnit 2.9.3，runner 3.1.5。未改工程、依赖、旧 Python 或 086 接口。

## 生产边界和差异

- MahjongCodex.Codex.Transport.CodexLaunch(Executable, WorkingDirectory).CreateStartInfo() 默认抛 launch_denied。显式 authorized 参数仅代表可信宿主的授权决定。描述限定本地盘符绝对路径和 codex.exe 文件名，沿用 src/codex_client/probe.py 的 server_command 参数和十项禁用开关。使用 ArgumentList、无 shell、无窗口、三流重定向，环境清空后仅设 SystemRoot。只构造描述，生产代码无启动调用。路径校验不证明文件可信，宿主另行负责身份、隔离目录、授权与启动失败清理。禁止从用户设置自动启用。
- StdioTransport(Process) 成功构造后独占宿主已启动的进程和三流。模拟启动全部留在测试工程。与旧 Python 无界队列不同，按需逐帧读，保留同批下一帧，双向每行上限自定 1 MiB（不含 LF 或 CRLF），拒绝空帧、内嵌回车、半行 EOF、非法 UTF-8。完整 EOF 返回 null。JSON 结构与 RPC 校验交给原 Protocol。stderr 持续丢弃，无原文日志，无重试。
- 一个读和一个写可并行，同向重入拒绝。取消会废弃整个连接。Dispose 只调度一次后台终止、等待退出与释放，DisposeAsync 可等待同一任务。只接管直接子进程，宿主应保证管道不被后代继承。本卡未验证多级进程管理或真实 CLI 对最小环境的兼容性。

## TASK-221 接入

沿用 DecisionClient 的 Func<ISimulatedTransport> connect。工厂每次用 new StdioTransport(ownedProcess) 包装一只新启动的受控替身。当前批次不得启动真实服务。测试可复用 Task220.PeerFixture.Open，rpc 仅支持单轮固定脚本，silent 用于握手阻塞，drop 在收到 turn/start 后退出。多巡预热另用 086 内存模拟。

每桌隔离客户端，预热复用 Protocol.Initialize 等检查，不发 turn。连接失效后由 Drop 丢弃，保持 Reserve 账本，下一新决策才重连。绝对截止沿用原 token。需要确认退出时保留传输引用并在锁外等待 DisposeAsync。现有 IDisposable 契约不提供退出通知，空闲退出可在下一次 I/O 发现。无需修改共享接口。

## 限定复现

在 cs-pipe 根目录执行

```powershell
dotnet restore dotnet/tests/Codex.Tests/Codex.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/Codex.Tests -c Release --no-restore --filter FullyQualifiedName~Task220
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原成功。测试用已安装 SDK 的 csc 编译 tests/TASK-220/Peer.cs 至忽略的测试输出目录，使用固定 domain.legacy 合成夹具，不额外还原。首轮 15/16，替身默认代码页造成中文回显错误，显式 UTF-8 后 16/16。加入取消和超时后 19/19。按初审提取正式宿主注入接口和静态启动描述后，两次 23/23，零失败、零跳过。VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，回退临时目录，未调整依赖。

| 预期 | 实测 |
|---|---|
| 默认拒绝，参数和环境固定，非法路径与缺管道拒绝 | 6 项通过，仅静态检查正式描述 |
| 握手时截止或取消，均未发 turn | 2 项通过 |
| 跨字节 UTF-8、连续帧、CRLF、4 MiB stderr 背压、正常 EOF 和精确上限 | 2 项通过 |
| 半帧、非法编码、无换行超长，写入多行、超长和孤立代理项 | 6 项通过，错误短码符合预期 |
| 阻塞读写分别取消或释放 | 4 项通过，按替身自身 PID 确认退出 |
| 原客户端握手和提前通知、发送后断连、非法 JSON | 3 项通过，核对答案或错误及 TurnSent，同一编号拒绝再发 |

未启动真实 Codex、Akagi，未访问真实日志、账号、额度、游戏、网络或推理服务。未做全局、视觉、实机和发布验证。
