# TASK-085 本地引擎适配 · REVIEW

dev/task-085，cs-worker，起点 677a114。Windows x64，SDK 10.0.405，net10.0，xUnit 2.9.3，Test SDK 17.14.1。生产只依赖 Domain 与标准库。合成样本基线 a505fbfccfe48917462103a1d20c98828f910412。只读对照 src/akagi/__init__.py、resident.py、worker.rs、codec.rs。

## 复验

在 cs-worker 根目录开始。锁定还原 Akagi.Tests 及其引用成功。最后两次 Release 各 27 通过、0 失败、0 跳过。无编译警告。VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，回退到用户临时目录。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
dotnet restore tests/Akagi.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Akagi.Tests --no-restore -c Release
dotnet test tests/Akagi.Tests --no-restore -c Release
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

## 协议与接入

领域契约 v1，081 的 ILocalWorker 与 BoundReference 不变。私有协议采用 TASK-066 常驻 JSON Lines，版本依据为 [worker.rs](../../src/akagi/worker.rs) 最近提交 50a6e14，Cargo 包 akagi-probe 0.1.0。线上帧没有版本字段或握手，不增添字段。只实现 --resident。UTF-8 每行一帧，响应含换行最多 65536 字节。

- 请求为 serial、request，后者含 decision_id、seat、events。每巡从 start_game、start_kyoku 重放，其他三家起手及暗摸填问号。保留内部牌码，Rust codec 转换赤五和字牌。Rust 每次 decide 重置引擎。C# 串行发出，换代更换子进程，序号持续递增。
- 响应为 serial、reply。成功体仅 decision_id、first、ranked，首项必须与 first 一致且唯一匹配本次合法动作。1–3 项，跳过空或不匹配的次选，按序去重。错误体仅 error。错误、错序、取消或超时放弃当前进程，本巡不重发。排队取消不打断占用者。标准错误排空丢弃。
- MahjongCodex.Akagi.LocalWorker 的构造参数为明确的可执行文件绝对路径、共享 IClock 和 Func<TableSnapshot, ReplayContext?>。仅实时、已同步、未超时、有完整前缀与完整合法集的 SteamVision 窗口可进入，否则返回 null。预算含排队、启动和管道，取剩余截止时间与旧默认 1500 ms 的较小值。WorkerException.Failure 使用 AdapterFailure，调用方取消抛 OperationCanceledException，关闭后调用抛 ObjectDisposedException。
- TableSnapshot.State 是当前局面，Event 不含开局或独立标记。089/095 与 096 组装时须保留可信开局 State 和按原顺序的 Marker(AfterEvents, Kind, Actor, Tile)，按同一 DecisionKey 提供 ReplayContext。AfterEvents 是已发生的领域事件数，支持 dora、reach、reach_accepted。缺资料返回 null 给解析委托的调用方时，适配器报 Unsupported，错代或标记不符报 Invalid。不得用当前手牌猜开局。同步、事件真实性、决策序号与源行的绑定由上游保证。切源或旧窗口失效须取消，展示前按活动快照再次检查。无公共签名改动。

## 合成证据

| 测试范围 | 数量 | 结果 |
|---|---:|---|
| 082 Fixtures、ParityAssert，sources.pon_east_only 和 sources.pon_hanchan | 2 | 每例使用导出状态和 11 个动作，另构造可见开局与三事件。比对完整请求帧、赤五首选和去重后的两项 Reference，差异 0 |
| 跨局、换代、入口过滤、缺失或错误开局资料 | 5 | 同进程新手局从头重放，同编号换代重启。网页、历史、失同步、过期、不完整输入均无启动 |
| 传输和回复故障注入 | 13 | 错序、旧编号、重复键、超长、半行、多行、非法首选、首项不符、错误体、退出、EOF、断管、1500 ms 迟到均按预期拒绝，下一巡新进程成功 |
| 阻塞、队列、启动、关闭 | 5 | 注入定时器验证 300 ms 截止、取消、释放、启动失败脱敏及迟到启动回收 |
| 标记及次选 | 2 | 立直与接受顺序正确，保留开局分数和供托。空及非法次选不覆盖首选 |

080 无专用 worker 输出。上述帧与模拟响应期望按旧实现及合成动作构造，未解释差异 0。021/066 的边界用例由上述测试覆盖主要路径，独立规则枚举、吃法歧义与立直唯一匹配沿用 Domain，未逐项重跑旧测试。未单独覆盖所有杠和加宝牌组合。仅内存假进程，未启动 Rust、检查权重、验证系统管道、实测性能或端到端组装。未使用实机、真实日志、网络、账号、额度、推理、全局测试或发布。
