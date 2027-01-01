# TASK-407 练习桌未完成对局独立检查点

状态 DONE
优先级 P0
模块 replay
依赖 TASK-405
工作树 feat-checkpoint

## 归属与委托

第25批 features 子总控在 integration/features 独立复验。见 management/orders/TASK-407.json 与 docs/batch25.md。仅 Replay，一级负责接入与最终复验。接口冲突停报。

## 技术选型与范围

生产 C# / .NET 10 net10.0，Windows x64，复用 Replay、Replay.Tests 和正式 v1–3 编解码。仅写 dotnet/src/Replay/PracticeCheckpoints.cs、dotnet/src/Replay/PracticeJournal.cs、dotnet/src/Replay/PracticeJournalV2.cs、新增 dotnet/tests/Replay.Tests/PracticeCheckpointTests.cs、本卡、progress/handoffs/TASK-407.md、reports/TASK-407/、tests/TASK-407/。既有测试、规则、共享工程和外部接入只读。

## 目标与验收

实现 docs/batch25.md 指定 PracticeJournal 四个公开静态方法。独立目录按 Guid 隔离，原子替换、完整性校验、路径和链接防护，单个坏档隔离，清除不误伤。允许最后一局 unknown 和开局零动作。仅安全结构，不存原始事件、路径、身份。保持正式 v1–3 历史和原有校验不变。
指定离线 feed 锁定还原。dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~Practice，覆盖合成混合版本、失败保留、隔离、跨进程恢复与清除。禁止全局测试、真实日志及用户存档、实机、游戏、界面、Steam、模型推理、账号额度、冻结卡、网络、再派单、推送和发布。

## 进度

完成独立检查点、正式历史隔离和失败保留，锁定还原与合成定向 25/25 通过。见 reports/TASK-407/verification.md 和 progress/handoffs/TASK-407.md，features 独立和合并候选均 25/25，跨进程中断后旧记录完整，三版正式档字节未变。见 [复验报告](../management/reviews/features/TASK-407/8aebddb007e9031382c35f3e18fecaaeaf0af897.md)。跨线装配待一级复验。
