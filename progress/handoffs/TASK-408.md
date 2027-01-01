# TASK-408 交接

- REVIEW，dev/task-408，feat-recovery，基线 d3cc210b47a00a25a33b1e5cd66a9b71acdd1833。
- PracticeJournal.SaveRecovered 核对同 id 检查点与重建，v4 保存 LivePlays / LiveOperations 原前缀计数。未闭合机会归重建，后缀不记首显。正式回读后清除。
- 修改 PracticeJournal.cs、PracticeJournalV2.cs、PracticeCheckpoints.cs，新增 PracticeChecks.cs、PracticeRecovery.cs、PracticeRecoveryTests.cs、本报告与交接，更新本卡。无需共享依赖。
- Windows x64 SDK 10.0.405 本机离线还原，合成定向 34/34。复现及调用见 reports/TASK-408/verification.md。
- 未验跨进程、掉电、恶意并发、整包及实机。全程离线合成，冻结不变。
- 上级 features，management/orders/TASK-408.json。提交后停工待复验。上级下一步在 features 运行 git status -sb，核对开发 SHA、交接并独立复验。
- 一级确认同源、统一序号及终局，先排空写入。保留正式目录 .recovered 凭据，清除受阻时用相同输入重试，不重复普通保存。
