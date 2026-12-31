# TASK-090 交接

- REVIEW，dev/task-090，D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-replay，基线 110db30。提交用 git log -1 --oneline -- tasks/TASK-090.md 定位。
- 仅 dotnet/src/Replay 下 Diagnostics、OfflineReplay、Simulation、SyntheticMatch，dotnet/tests/Replay.Tests/ReplayTests.cs，本卡、报告和交接。081 IReplay 接入 089 Tracker，082 仅测试引用。无共享变更请求。
- SDK 10.0.405。在本树 dotnet 按[报告](../../reports/TASK-090/README.md)设置独立缓存并锁定离线还原，dotnet test tests/Replay.Tests --no-restore -c Release 连续两次各 24/24。双赛制共 42 窗复跑一致，4 组固定样本所比字段差异 0。失败与漏检记录见报告。
- 仅合成事件及模拟决策。未实机、推理、全局测试或发布。合成结算作为输入，未复算。无独立原答复及展示信号，不能外推线上指标。无阻塞。
- 子总控在 cs-replay 先 git status -sb，按报告复验后审核合并。096 如使用请按版本与证据类型分开 Diagnostics，使用同一单调时钟，仅导出 Report()。提交后停写。

## C# 路线验收 DONE
审核 63d5eaa，开发树与集成树分别复验。Replay Release 24/24，仅限任务卡范围。 仅离线，无实机或云端验证。
