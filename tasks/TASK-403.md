# TASK-403 练习桌本人舍牌与参考复盘

状态 DONE
优先级 P0
模块 replay
依赖 TASK-402
工作树 feat-practice

## 归属与委托

第23批第五阶段，features 子总控在 integration/features 独立复验。见 management/orders/TASK-403.json 与 docs/batch23e.md。非 UI，一级另验跨线和整包。接口冲突停报。

## 技术选型与范围

生产 C# / .NET 10 net10.0，Windows x64，Replay 与 Replay.Tests。旧档只读，不改共享契约或工程，不新增依赖。仅写 dotnet/src/Replay/PracticeJournal.cs、dotnet/tests/Replay.Tests/PracticeJournalTests.cs、本卡、progress/handoffs/TASK-403.md、reports/TASK-403/、tests/TASK-403/。

## 目标与验收

严格实现 docs/batch23e.md 第403项的三个记录和 PracticeJournal 三方法。只在独立目录保存本人舍牌与可空参考。校验赛制、手数、正递增序号、允许跳局、Domain.Tile.Code、参考成对、长度和字段。原子追加、完整性检查、倒序原槽、链接拒绝与坏槽隔离。记录上限、故障与异常约定。仅调用方确认完赛后保存非空记录。
仅离线合成，指定本地 feed 锁定还原。dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~PracticeJournalTests。覆盖双赛制、异常拒绝、跨进程、旧档及历史隔离。禁止全局测试、实机、真实日志、Steam、真实推理、账号额度、070、网络、再派单、推送和发布。

## 进度

已完成独立练习复盘，定向 6/6，合成跨进程往返通过。见 reports/TASK-403/verification.md 与 progress/handoffs/TASK-403.md，features 独立及候选复测各 6/6。独立跨进程 76 条舍牌一致，候选探针 6a6c7159593b458e9981b7eaec309c9b 写读均通过。见 [复验报告](../management/reviews/features/TASK-403/574f99ea8a42733127c932c2fa90bfb4a5ef0a68.md)。跨线由一级协调。
