# TASK-221 预热复用与故障恢复

基线 9d00087e59a68d8177ca1316491c0427acd8d2b6，Windows x64，SDK 10.0.405，net10.0 Release。全程仅使用 domain.legacy 合成夹具、内存模拟和 TASK-220 的本地 C# 管道替身。

## 接入与接口边界

每个 TableSession 单独创建 DecisionClient，connect 每次提供新的独占传输。显式调用具体类的 await client.WarmupAsync(absoluteDeadline, token)，截止取注入 IClock 的单调绝对时间。换桌、换源或停止时 Dispose 客户端。未修改 ICodexClient、构造器、协议、工程或依赖。仅持有 ICodexClient 的调用方需由装配层保留具体实例，若需共享预热端口请子总控协调。本卡未接入宿主，无自动启动。

- 复用 086 的 Initialize 和 CheckAccess。首次预热执行初始化、配置隔离、模拟账号和额度校验及模型发现。重复预热再查模拟账号与额度。预热不取决策截止、不占编号、不开线程、不发 turn。预热和决策共享互斥保护，重入立即返回 busy，不排队、不改在途指标。Elapsed、FirstMessage、TurnSent 描述最近一次进入操作。
- AskAsync 保持调度端的绝对截止和逐巡检查，退订前一线程，创建隔离新线程并检查工具。Reserve 账本属于实例，丢弃连接时保留。写 turn 前即标记尝试，发送不明也不重试。同编号拒绝，新编号可冷连。没有持久化或跨实例防重发。104 中按赛制限制次数属于实验约束，未引入生产，未接触 070。
- 活动阶段失败、取消或超时均丢弃连接。预检已过期或已取消不启动 I/O。Dispose 终止实例，220 的 StdioTransport 后台清理。宿主需要确认清理完成时可保留传输引用并在锁外等待 DisposeAsync。同步连接工厂应快速返回，阻塞工厂无法被 token 抢占。传输无空闲退出通知，下一次 I/O 检出，无后台探测。

## 限定复验

在 cs-warm 根执行

```powershell
dotnet restore dotnet/tests/Codex.Tests/Codex.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/Codex.Tests -c Release --no-restore --filter FullyQualifiedName~Task221
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原成功。初轮 27/27，补充复检失败保留账本、预热恰到截止后 29/29，零失败、零跳过。VSTest 提示未设 VSTEST_ARTIFACTS_DIRECTORY，使用私有临时目录。未调整依赖。

| 模拟场景 | 结果 |
| --- | --- |
| 重复预热、逐巡重查、跨实例、并发 | 单连接、预热零 turn，决策线程 t1 和 t2，另一会话独立初始化，双向重入均拒绝 |
| 非法帧、配置、身份、额度未知或耗尽、模型隐藏 | 预热拒绝并关闭，随后冷决策成功 |
| 暖连接检查失败、危险线程、工具分页、写失败、EOF、在途取消或超时 | 同编号不重发，下一编号重连成功 |
| 220 stall 阻塞子进程 | 关闭、超时、取消三例均先等待替身 PID 退出，再等待 DisposeAsync 完成进程和流句柄清理 |
| 220 rpc 单轮替身 | 首次预热成功，复检时替身遇到脚本外方法退出，报告 disconnected，后续新决策使用内存替身成功 |

## 与 104 的时序对照

虚拟毫秒，按 104 注入初始化 150、配置 50、账号 3906、额度 300、模型 50、线程 30、推理 100、核验 20。决策前另耗参考等待 100，计入窗口。预热独立耗时 4456。测试在写入阶段推进整段虚拟时间，超时时断言失败阶段，未像 Python 模拟器那样将阶段耗时截到截止点。

| 窗口 | 冷决策 | 暖决策 |
| --- | --- | --- |
| 4500 | 额度阶段超时，零发送 | 总计 4456，模拟一次发送，余 44 |
| 3500 | 账号阶段超时 | 账号阶段超时 |

核验改为 64 时恰达 4500，丢弃结果。预热截止为 4456 时也拒绝复用。以上均为合成计时，无实机延迟或成功率结论。未测多级进程、真实服务、真实日志、游戏、视觉、账号额度或推理。未运行其他套件、全局测试或发布。
