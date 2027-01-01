# TASK-404 练习复盘逐巡证据与局况存档

状态 DONE
优先级 P0
模块 replay
依赖 TASK-403
工作树 feat-evidence

## 归属与委托

第23批第六阶段，features 子总控在 integration/features 独立复验。见 management/orders/TASK-404.json 和 docs/batch23g.md。非 UI，一级另验装配与交叉复核。契约冲突停报。

## 技术选型和范围

生产 C# / .NET 10 net10.0，Windows x64，复用 Replay、Replay.Tests 与 TASK-403。仅写 dotnet/src/Replay/PracticeJournal.cs、dotnet/src/Replay/PracticeJournalV2.cs、dotnet/tests/Replay.Tests/PracticeJournalV2Tests.cs、本卡、progress/handoffs/TASK-404.md、reports/TASK-404/、tests/TASK-404/。旧测试和共享工程只读，不新增依赖。

## 目标与验收

严格实现 docs/batch23g.md 第404项，保留旧构造与 v1 格式，完整的两组数组才写 v2。逐巡与局数对齐，校验牌值、时序、参考及首显、座次、恢复次数、局况与结算，保留过期可信参考。两版同目录倒序，严格字段与摘要、原子追加、链接拒绝和坏槽隔离。记录限制与异常约定。
本树指定 feed 锁定还原，dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~PracticeJournal，合成覆盖旧版兼容、双版本混排、边界和非法拒绝。禁止全局测试、真实日志及存档、实机、Akagi、Steam、任何推理、账号额度、070、网络、再派单、推送发布。

## 进度

已完成 v1 兼容、v2 逐巡与局况记录，锁定还原和合成定向测试 11/11 通过。见 reports/TASK-404/verification.md 和 progress/handoffs/TASK-404.md，features 独立和合并候选各 11/11，双版本跨进程重开、20 个非法样本拒绝和坏槽隔离通过。见 [复验报告](../management/reviews/features/TASK-404/456f697b41b485ebf8d40a7c99ac434035385ec9.md)。跨线待一级复核。
