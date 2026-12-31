# TASK-207 合成演示牌谱加载验收

Windows x64，.NET SDK 10.0.405，net10.0-windows，现有锁定依赖。基线 bc0e09e。仅使用子总控置于本树 scratch/demo-v1 的固定 20 场，按 26789b7 的 docs/18-demo-records.md、tests/TASK-121/Program.cs 和 reports/TASK-121 集成统计对照。未提交数据或构建产物。

## 复现

在 cs-library 根目录运行以下 PowerShell。需要预置原始字节，不能重新格式化文件。

~~~powershell
1..20 | ForEach-Object { (Get-FileHash ('scratch/demo-v1/demo-{0:00}.json' -f $_) -Algorithm SHA256).Hash }
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ../scratch) packages
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1
dotnet restore tests/App.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task207
~~~

## 结果

锁定还原成功。Release 无窗口 8/8 通过，失败 0，跳过 0，测试约 5 秒。VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，使用默认临时目录。首次摸牌断言把 MJAI 红中 C 与领域码 7z 直接比较而失败，测试按 089 约定转换字牌与赤五后重跑通过。

| 对照 | 预期与实测 |
| --- | --- |
| 固定编号、独立回放会话 | 20 场，东风和半庄各 10 |
| 按局、事件、完整决策窗口 | 140、13826、1498 |
| 模拟注释 | 1826 条全部逐字段比对，每巡仅同场同 seq |
| 手牌 | 1498 个窗口独立按起手、摸打和吃碰消耗重建，牌集合一致 |
| 结算 | 140 局四家与下一局起分或终场分一致，20 场终分逐座相符 |

目录必须专用，精确匹配 20 个文件名。Manifest.cs 固定上述命令所得顺序摘要，读取后在同一字节数组上验 SHA256 和解析。缺件、多件、交换文件、改 schema、开局错序、追加空格均拒绝，预取消抛取消异常。内容变体在摘要层被拒，未绕过白名单单独测试内部解析器。

ReplayIndex 调用 Simulation，只有事件进入回放。实际动作沿用索引核验结果，已识别弃牌对照下一事件。注释不补动作或建议，未命中窗口的文本仅在局内保留。四次立直成立各扣 1000 点，自摸 deltas 含返还供托，只加一次。此版仅覆盖固定自摸样本，未扩展荣和、杠、流局及其他库。未开窗、截图、接实时系统、读真实日志、联网、访问账号或额度、调用推理、全局测试、推送或发布。
