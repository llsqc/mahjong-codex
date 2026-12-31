# TASK-211 交接

- REVIEW，视觉待验。dev/task-211，cs-home，基线 10b4978。本卡提交用 git log -1 --format=%H -- progress/handoffs/TASK-211.md 定位。
- MainPanelWindow.xaml 与后台、PanelModel.cs、HomeModel.cs 实现正式助手首页、导航、插槽、局况、回合与试打。另含 Restore/Task211 测试、正式卡、本报告和交接。无公共接口变更请求，无其他待提交内容。
- Windows x64 SDK 10.0.405，dotnet 目录内离线锁定还原后执行 dotnet test tests/Desktop.Tests --no-restore -c Release --filter FullyQualifiedName~Task211，合成无窗口 8/8。命令、DLL 路径、参考图、偏差与复验项见 reports/TASK-211/README.md。
- 未启窗或运行真实测试，无独立 EXE。仅供候选集成。217 组装 210 牌面、215 双栏和 216 Playback，绑定 DemoCommand 与 ShowAssistant()，复核常驻条额外高度、三页轮转、缩放与撤销。浮窗显隐和模拟耗时无对应元数据，未构造状态。
- 下次在 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-home 先执行 git status -sb。子总控核对提交和测试后合入候选，待 217 实窗逐页复验。

## 组件功能入候选 DONE，视觉待 217 实窗验收
审核 c0f3789，开发树与集成树分别复验。Desktop Release 8/8，仅限任务卡范围。 仅离线，无实机或云端验证。
