# TASK-214 逐巡复盘候选 · 视觉待验

基线 10b4978，dev/task-214，cs-review。仅 C# / WPF，.NET 10 Windows x64。组件提交以 git log -1 -- tasks/TASK-214.md 在开发树定位。

## 参考与改动

按 7bf0d53 的 AGENTS、工作流末节及 docs/17-desktop-ui.md 执行。已读 3980c50 的 prototypes/desktop/index.html，已用 view_image 打开 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/control/scratch/visual-v31/ 下的 html-home.png 和 html-history.png。1440×900 参考中复盘版心宽 1140，标题与返回按钮同排，外卡圆角 16、内边距横 21 纵 19，整行按钮最小高 80、间隔 12、内边距 17，左侧局巡和浅色理由，右侧实际动作和箭头。

相对静态三条示例，按正式卡增加播放场局、结算、每局小标题和选中行下方详情。列表独立滚动，手牌用共享 TileFace 等比缩放及换行。选中后留在复盘页，返回对局使用 DemoCommand("home")。未增加导航和播放条。主题沿用 V31 键，最终颜色、牌面取决于 210。211 提供宿主及共享 Playback。

## 接口

- HistoryView(DisplayCommands) 与 Present(DisplaySnapshot) 不变。History 由 216 提供当前场全部记录，以 Generation 和 HandInstance 分组，保留首次出现的局序，组内按 Turn 排序。按钮通过 SelectHistory 传完整 HistoryKey，宿主应在同一快照同步 SelectedHistory 与 Demo。
- 当前播放标题、局结算和全场终分仅用 Demo。未记录时显示未知，不从历史推算。合成模式不显示真实来源，批注与实际动作分开。播放批注要求选中键存在且 Turn 与 Demo.TurnNumber 相符。Demo 没有局键，跨局同巡对应关系依赖宿主原子发布。缺失选择不沿用上次详情。
- 组内手牌、实际动作、建议与理由来自该条 HistoryEntry。仅选中行创建手牌。无共享接口变更。

## 复现与结果

在 cs-review/dotnet 下执行 PowerShell。

```powershell
$env:NUGET_PACKAGES = (Join-Path (Get-Location).Path '../scratch/packages')
dotnet restore tests/Desktop.Tests --locked-mode --source D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/packages -p:NuGetAudit=false
dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task214
```

锁定离线还原成功。初版 WPF 本地类型解析 MC3074 已改为显式模板键及后台绑定，合成弃牌样本已补全 tsumogiri。最终 Release 构建成功，4 通过、0 失败、0 跳过。覆盖分组排序与同巡跨局命令、返主页、合成来源、结算刷新、选择撤销、切场清空、批注过滤及选中行匹配。VSTest 提示未设 VSTEST_ARTIFACTS_DIRECTORY，自动使用用户临时目录。未修改依赖。

组件产物为 dotnet/src/Desktop/bin/Release/net10.0-windows/MahjongCodex.Desktop.dll，无独立可运行入口。未启窗、未截图、未做整场联调或视觉验收。217 在整合应用中检查 1440×900、1120×760、窄屏、125% 缩放，重点核对标题与 Playback 是否重复、行宽与焦点、跳转后整行可见、长批注和手牌换行、切场切局清旧及返回。候选程序路径和实窗截图由 217 记录。
