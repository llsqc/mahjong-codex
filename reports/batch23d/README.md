# 第 23 批第四阶段 · 离线复盘和可靠性

仅启用 features 和 qa 两个既有二级，各建一个三级。两线的任务和证据见 [402](../TASK-402/verification.md)、[702](../TASK-702/README.md)。一级在 integration/control 装配独立命令行工具，复用 DemoLibrary、DemoEvidence 和 HistoryViewModel。保留现有 WPF 入口，不动实机及真实推理的冻结状态。

## 交付与验收

基于 e0665b8 构建 Batch23D-87506d7c.zip。SHA-256 为 2D0A5016FF5170666A1E24C6F8AE28FFC35CCD8A3F924BCB163A8EFDA7CE7E76。ZIP 校验 CRC、大小写重名、逐项字节与清单，通过 529 个文件，含 479 个私有运行时及许可文件。再次核对解压交付副本，无会话、存档和用户设置。原 228、首轮及第三阶段旧包哈希不变。使用方法见[历史工具](../../docs/history.md)。

- Windows x64、.NET 10 Release，Replay 的 JournalHistoryTests、MatchJournalTests、ValidationJournalTests 共 24 项通过。App 的 Batch23、Task225、Task227、V31、Tests.Demo 共 53 项通过。首次自定义输出目录深度不匹配使固定相对路径失效，32 项失败。按原工程目录重建后原筛选 53 项全部通过，无跳过。
- 一级用 TASK-702 开发提交 b54ff55 的 candidate 对本包复验。20 场、140 局、13826 个事件和 1498 个决策。重复、缺失、乱序和截断共 80 个错误流都被拒绝。中断子进程按预期退出 72，新进程重开第 20 场核对 87 巡后退出 0，无额外写入。两种筛选、两条损坏记录隔离、两次跨目录交换、四类拒绝导入通过。
- 另在隔离的包副本只用系统 PATH、移除 DOTNET_ROOT 类变量后，实际运行 History.exe 和 TASK-700 留存的 20 条合成旧档。按赛制各 10 场。1498 巡中 902 巡与模拟建议不同，0 巡证据不足。这是合成对照统计，不代表错误率。指定局巡、差异筛选、导出再导入通过，原 20 条记录字节不变。
- 未覆盖突然断电、写盘瞬间崩溃、净机和新实窗人工验证。中断恢复仅重开已完成场，不续打。没有实机采集、读取真实日志或调用真实联合推理。未放行 TASK-014、040、099。无推送或发布。

## 复现

从总控工作树根运行，使用本机激活环境和仅本地的 feed。下列变量分别为新包名、本地依赖目录和已有的 TASK-700 candidate 合成夹具根目录（含 20 条按序保存的记录）。不要传入外部程序或用户存档。

~~~powershell
pwsh -NoProfile -File migration/package/Build.ps1 -Name $name -Task228 -History -Feed $feed -DotNetHome $env:DOTNET_ROOT
dotnet restore tests/TASK-702/Check702.csproj --source $feed --locked-mode -p:NuGetAudit=false
dotnet run --project tests/TASK-702/Check702.csproj -c Release --no-restore -- candidate "scratch/$name"
python -B scripts/check_history.py "scratch/$name" $fixture
~~~
