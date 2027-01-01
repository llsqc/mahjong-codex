# TASK-407 交接

- REVIEW，dev/task-407，feat-checkpoint，基线 08ccdab90aa3f1210f3a0d0d01439dc7890c9859。
- PracticeJournal 新增 SaveCheckpoint、OpenCheckpoint、Checkpoints 与 ClearCheckpoint，按非空 Guid 隔离未完成记录，兼容正式 v1–3 和开局零动作。正式校验不放宽。
- 仅修改 PracticeJournal.cs，新增 PracticeCheckpoints.cs、PracticeCheckpointTests.cs、本报告与交接并更新本卡。无共享依赖请求。
- Windows x64 / .NET 10 离线锁定还原，定向合成 25/25 通过。命令和异常约定见 reports/TASK-407/verification.md。未测真实强杀或掉电、恶意并发替换、文件符号链接、跨进程与整包装配。
- 上级 features，management/orders/TASK-407.json。提交后停工待复验。下一步在 features 运行 git status -sb，核对 SHA 与交接，复测跨进程恢复。未联网，未接触实机及用户数据，不推送发布。
- 由一级提供可写根、管理会话 Guid 和同会话写入顺序。正式保存成功后再清除对应检查点，清除不自动提交或重建。
