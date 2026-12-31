# TASK-208 桌面 V3.1 合成牌谱播放器

基线 bc0e09e035ec09f7689d796cceb0eec6cf248d64，Windows x64，SDK 10.0.405，net10.0-windows，xUnit 及 WPF 沿用锁文件。设计参照 3980c50 的 docs/17-desktop-ui.md，数据按 26789b7 的 docs/18-demo-records.md、tests/TASK-121/Program.cs 及 DemoModels.cs。

## 接入与行为

- 209 将 207 加载的不可变场次传入 `MahjongCodex.App.Demo.DemoWindow(ImmutableArray<DemoMatch> matches)`，订阅 `public event EventHandler? OpenAssistantRequested` 打开原 V3.1 三页。按钮先暂停，仅发空事件参数。宿主负责窗口生命周期和显式退出，关闭窗口会解绑计时器。
- 选择索引沿用输入顺序，局名加序号区分连庄。空库、空场或空局拒绝播放。场数及文件校验归 207。默认第一场第一局第一巡，手牌在上，窄屏双向滚动。每 2 秒前进一巡，到局末停止，再按重播回本局第一巡。拖动、手动步进、切场切局均暂停，切场回首局，切局回首巡。
- 本人固定座 0。V31 主题与 TileFace 用于手牌、牌河和副露，摸牌从手牌中仅分隔最后一个匹配项。按输入展示局结算和最终点数，无重算。本人实际动作只读 Entry.Played。模拟建议只读同 seq 的 Turn.Notes，全局注释放在本局折叠区，Actual 只标为动作注释。无证据时显示未知。无实时、悬浮窗或推理链调用。

## 复现

从 cs-player 根目录用 PowerShell 执行，包源只读。

```powershell
Set-Location dotnet
$env:NUGET_PACKAGES = Join-Path (Get-Location) '../scratch/packages'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
dotnet restore tests/App.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task208
Set-Location ..
python scripts/manage.py check
git diff --check
git diff --cached --check
```

## 结果与限制

锁定还原成功，Release 编译含 XAML。初轮 7/7，副露改为分组牌面时旧字符串断言编译失败，改验牌组、牌码并增加缺失结算场景后最终 8/8 通过，0 失败、0 跳过。VSTest 提示未设置 VSTEST_ARTIFACTS_DIRECTORY，使用临时目录。无新增依赖。

| 无窗口输入与预期 | 结果 |
|---|---|
| 20 个同名合成场次，逐场核对局、巡、标签、事件和两级点数，单巡禁播 | 通过 |
| 越界定位截断，非法选择忽略 | 通过 |
| 暂停、局末停止、重播、拖动和切场后停止 | 通过 |
| 假计时器停止、退订、重复释放及迟到回调 | 通过 |
| 赤五摸切不重复，碰牌含赤五、牌河、未知点数及切巡清空 | 通过 |
| 跨序号注释隔离，动作注释不能填补实际动作 | 通过 |
| 同局索引换场刷新、缺失结算和注释显示未知 | 通过 |
| 缺场、局或巡时拒绝且不订阅 | 通过 |

另对本树 scratch/demo-v1 的 demo-??.json 只读清点，20 场、13,826 事件、1,826 条各类注释。单测自建合成模型，无需该目录。未联调 207 全库投影和 209 宿主，未开窗、截图、验证 DPI、实际拖动、布局及 DispatcherTimer 实时调度。未使用真实数据、游戏、网络、账号、额度或推理，未全局测试、打包、推送或发布。
