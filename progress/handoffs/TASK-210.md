# TASK-210 交接

- REVIEW，视觉待验。dev/task-210，cs-art，基线 10b4978。本卡提交以 git log -1 --oneline -- tasks/TASK-210.md 查询。
- Theme/ 内 TileFace.xaml、TileFace.xaml.cs、TileArtwork.cs、V31.xaml 实现 54×76 DIP 等比牌面、金蓝标记、主题和按钮。另有 Desktop.Tests/Restore/Task210/、本卡、报告和交接。无公共接口变更请求，无计划外待提交文件。
- Windows .NET SDK 10.0.405，dotnet 目录本树 scratch/packages 离线锁定还原。dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task210，合成无窗口 4/4 通过。完整命令、测试修正和十张原型对照清单见 reports/TASK-210/README.md。
- 构建产物 dotnet/src/Desktop/bin/Release/net10.0-windows/MahjongCodex.Desktop.dll 为组件，无独立运行入口。无实机、联网或推理。未启窗，未拍候选。小牌共用缩放阴影，字体回退、标记外溢与控件实际尺寸待查。
- 下次从 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-art 运行 git status -sb。子总控复验后仅合入候选。由 217 统一启动集成程序逐状态对照确认，注意手牌上方留白和候选标签裁剪。

## 组件功能入候选 DONE，视觉待 217 实窗验收
审核 cc26a81，开发树与集成树分别复验。Desktop Release 4/4，仅限任务卡范围。 仅离线，无实机或云端验证。
