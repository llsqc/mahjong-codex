# TASK-212 交接

- REVIEW，视觉待验。dev/task-212，cs-float，基线 10b4978。提交取本分支 git log -1 --oneline。
- OverlayWindow.xaml 及后台、Overlay/OverlayBounds.cs、OverlayPanel.cs、FloatContent.cs、OverlayPresenter.cs 完成独立浮窗候选。只增加 Restore/Task212 专测、报告、任务卡和交接，无工程、锁文件、看板或共享接口变更，无计划外待提交文件。
- Windows .NET 10 WPF，dotnet 目录离线锁定还原和 Release 专测 10/10。命令、组件路径、原型对照、已知偏差、定位与接线见[报告](../../reports/TASK-212/README.md)。未启窗，未运行其他测试或真实链路。
- 下次进入 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-float，先 git status -sb。子总控只合入路线候选，217 负责接线 overlay 命令、Changed 重发、退出 Close 和目标窗口截图。浮窗无需 ComparisonView。实窗交互、跨 DPI、遮挡、210 牌面和 216 快照联动仍未验。无其他阻塞。

## 组件功能入候选 DONE，视觉待 217 实窗验收
审核 4c7df87，开发树与集成树分别复验。Desktop Release 10/10，仅限任务卡范围。 仅离线，无实机或云端验证。
