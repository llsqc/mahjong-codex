# TASK-408 检查点核对与整场复盘合档

状态 DONE
优先级 P0
模块 replay
依赖 TASK-407
工作树 feat-recovery

## 归属与委托

第26批 features 子总控在 integration/features 独立复验。见 management/orders/TASK-408.json 与 docs/batch26.md。仅 Replay，一级负责同源、终局、接入和跨线复验。契约冲突停报。

## 技术选型与范围

生产 C# / .NET 10 net10.0，Windows x64，复用 Replay、Replay.Tests。仅写 dotnet/src/Replay/PracticeRecovery.cs、dotnet/src/Replay/PracticeChecks.cs、dotnet/src/Replay/PracticeCheckpoints.cs、dotnet/src/Replay/PracticeJournal.cs、dotnet/src/Replay/PracticeJournalV2.cs、新增 dotnet/tests/Replay.Tests/PracticeRecoveryTests.cs、本卡、progress/handoffs/TASK-408.md、reports/TASK-408/、tests/TASK-408/。既有测试、规则、共享工程和工具只读。

## 目标与验收

按 docs/batch26.md 实现 PracticeJournal.SaveRecovered 和可空 int 边界 PracticeGame.LivePlays / LiveOperations。检查同 id 合成检查点，严格比对完整前缀，未闭合末机会归重建。保留原匹配及首显，清除后缀首显。原子正式入档并回读，重复及并发同 id 不得重存，成功后才清除，失败保留。旧版本兼容，勿放宽校验。
指定离线 feed 锁定还原，dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~Practice。合成正反例、跨进程及恢复失败复测。禁全局测试、真实日志和用户档、实机、游戏、界面、Steam、网络、推理、账号额度、冻结卡、再派单、推送发布。

## 进度

已实现前缀核对、v4 证据分界、原子入档和回读后清理。离线定向 34/34。见 reports/TASK-408/verification.md 与 progress/handoffs/TASK-408.md，features 独立和合并候选各 34/34，四进程仅一槽，清除受阻可重试，14 个前缀冲突拒绝。见 [复验报告](../management/reviews/features/TASK-408/97fc7a8db18cf8e895d5bd6a6729dd566cdec487.md)。跨线待一级复核。
