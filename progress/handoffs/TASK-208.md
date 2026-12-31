# TASK-208 交接

- REVIEW，dev/task-208，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-player，基线 bc0e09e035ec09f7689d796cceb0eec6cf248d64。提交可用 `git log -1 --oneline -- tasks/TASK-208.md` 定位。
- dotnet/src/App/DemoPlayer/ 实现 DemoWindow、无窗口 DemoPlayer 和 DemoFrame。复用 V31 与 TileFace，按序号隔离建议，实际动作只取 Played，局末停播。dotnet/tests/App.Tests/Demo/Task208/ 为合成测试。其余仅卡、报告、交接，无共享接口变更或待提交源文件。
- [验证报告、环境和命令](../../reports/TASK-208/README.md)。本树 dotnet 下离线锁定还原，Release 仅 FullyQualifiedName~Task208，8/8 通过。根目录管理检查及空白检查见提交前记录。
- 无卡内阻塞。未开窗或测实际计时、滚动和交互，未做真实、网络、推理、全局测试或发布。20 场选择用合成模型验证，scratch 仅清点，未联调 207/209。
- 请 integration/csharp 在上述树先运行 `git status -sb`，按报告复验后合并。209 用 207 数据构造 DemoWindow，接 OpenAssistantRequested 打开原三页，处理关闭与退出。演示数据留在播放器内。

## C# 路线验收 DONE
审核 2fdcd51c，开发树与集成树分别复验。App Release 8/8，仅限任务卡范围。 仅离线，无实机或云端验证。
