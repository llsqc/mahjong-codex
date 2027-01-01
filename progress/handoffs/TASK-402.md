# TASK-402 交接

- REVIEW，dev/task-402，feat-history，基线 5cb50a35e78014aaf8a80f538e4b4bb021e7f780。
- 实现 JournalItem 与 MatchJournal.History、Open、Export、Import，复用 TASK-400 验证和保存。单条交换采用 MCJ/1 加 LF、v1 JSON 和 SHA-256，最多 64 KiB。Load 不回退，指定重开不可用返回 null。
- 改动限 MatchJournal.cs、JournalHistory.cs、JournalHistoryTests.cs、本卡、本交接及 reports/TASK-402/verification.md。无共享依赖请求。
- Windows x64 .NET 10 锁定离线还原及 15/15 定向合成测试通过。命令、限制与异常约定见报告。跨线装配、完整冻结库、跨进程、整包及掉电等未验。
- features 上级，委托 management/orders/TASK-402.json。提交后停工待复核。下一步由上级在 features 执行 git status -sb，核对 SHA、交接、独立复测及验收。装配方负责冻结库五项精确比对。维持全部冻结，不推送发布。
