# TASK-213 REVIEW

- dev/task-213，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-options，基线 10b4978。交接与实现同一提交，首条命令 `git status -sb`，再查 `git log -1 --oneline -- progress/handoffs/TASK-213.md`。
- 改动仅 Desktop/Preferences 下 PreferenceEditor.cs、PreferenceRules.cs、PreferencesView.xaml 及后台，Desktop.Tests/Restore/Task213、任务卡、报告和交接。白卡三字段、可折叠透明度与快捷键、状态和演示保存。无共享契约请求，无另留未提交实现。
- [报告及复验命令](../../reports/TASK-213/README.md)。本树 dotnet 下锁定离线还原，Release 定向 Task213 合成无窗口测试 9/9。真实测试未执行。
- 只合候选，视觉待验。217 接入 Demo 快照，SavePreferences 交给 DemoController.SetPreferences，DemoCommand("home") 切回首页。演示允许源与赛制为空，勿走真实配置保存。完整程序路径、实际截图及缩放、返回导航、焦点、快捷键生效与自动展开复核由 217 补齐。本卡不启窗、不打包。

## 组件功能入候选 DONE，视觉待 217 实窗验收
审核 b92e5ea，开发树与集成树分别复验。Desktop Release 9/9，仅限任务卡范围。 仅离线，无实机或云端验证。
