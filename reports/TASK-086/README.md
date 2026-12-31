# TASK-086 云端客户端 · REVIEW

cs-client，dev/task-086，起点 677a114。Windows x64，SDK 10.0.405，net10.0，xUnit 2.9.3、Test SDK 17.14.1。只使用合成数据与内存模拟。对照 080 的 a505fbfccfe48917462103a1d20c98828f910412、只读 src/codex_client/client.py、compact 和 probe.py 的协议常量。采用 081 的 Domain 及 082 的 Fixtures、ParityAssert、ManualClock。

## 复验

在本树根目录执行。包仅从指定只读目录还原。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Codex.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Codex.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

锁定还原 4 项成功。Release 51/51，失败 0、跳过 0。无编译警告，VSTest 沿用用户临时产物目录提示。开发中修复 Timeout 名称冲突、断连后跨连接误拒同名线程（首轮 43/44）、压缩副露 consumed 数组恢复失败（扩展测试 48/49）。

## 离线证据

| 检验 | 结果 |
|---|---|
| 080 夹具实际使用 6 条 | domain.legacy、unknown 的模拟 turn/start 输入与最终回答对齐，bad_id 拒绝码一致。sources.pon_east_only、pon_hanchan 各 11 个动作及 actions.calls_red 的 7 个动作按序往返，无未解释差异。后 3 条复用导出的状态与动作构造请求，无重新枚举或计分 |
| 068 编码 | 默认 v1，仅白名单八字段。显式 compact 且 UTF-8 更短才用列式，混合列序回退。覆盖赤牌消耗、补空列、旧字符串、结构事实的 null、部分排名、未排序的合法回答、空事实 schema。拒绝版本、重键、列名、宽度、额外字段、事实篡改、错局与不完整动作集 |
| 022 协议模拟 | 单飞、逐次检查模拟订阅和限额、同连接新线程、隔离与工具检查。初始化失败、非 JSON、错误 RPC 编号、审批、工具、改道、账户变化、额度耗尽均终止。初始额度未知或布尔值时 turn/start 为零。允许早到通知，忽略他线程、他轮及 commentary，匹配完成且最终回答唯一才返回。错误决策、动作、事实均拒绝 |
| 本地时限 | 首次机会起 5 秒示例，已耗 2 秒则只设剩余 3 秒。4999 ms 接受，5000/5001 ms 拒绝。取消、释放、初始化读写阻塞及已发模拟请求等待中断均无建议。断连不重发，拒绝同号、前导零同号、旧号。新决策可新建连接，同连接复用线程被拒 |

## 交给 091、093 的边界

- MahjongCodex.Codex.DecisionClient 实现 ICodexClient 和 IDisposable。每个 TableSession 独立创建，注入非阻塞 ISimulatedTransport 工厂、IClock、同时间基准的 TimeProvider 和按 Request 读取本地绝对截止点的函数。调度层传入各阶段与总时限的较早者，换源取消并释放。仅模拟传输，实例见 dotnet/tests/Codex.Tests/Simulation.cs。无默认连接、进程、凭据或真实预检入口。
- 按 081 分工，调用前由 091 核对活动快照、有效参考、可信可见事实与独立完整枚举 Request.ValidateComplete，回包仍需检查活动代号及截止。CompactRequest.Serialize、Restore、Verify 可单独传入独立动作集做离线核验。传输只收 Request 与取消信号，不发送本地截止、来源和 answer。
- 失败抛 CodexFailure，Kind 为 AdapterFailure 五类之一，Code 为短码，包括 cancelled 和 timeout。TurnSent 从尝试写入开始保守计数，FirstMessage 为模拟轮开始至首个匹配增量或答案，Elapsed 为总耗时。无真实延迟结论。
- 差异与限制：沿用 022 的模拟消息顺序，未移植 CLI 启动、warmup、MCP 重启或真实探针。模拟配置启用 MCP 直接拒绝。RPC 错误仅保留白名单错误码，其余归 rpc_rejected，不拼接错误文本。080 无完整客户端录制样本，协议路径按旧代码与测试场景合成，未做真实服务兼容性验证。跨模块链路留给 093。
- 未运行其他卡或全局测试，未触及实机、日志、账号、额度、网络、推理、发布。无工程、锁文件或共享接口变更请求。
