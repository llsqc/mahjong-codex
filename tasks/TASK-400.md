# TASK-400 完整离线对局存档与复盘重开

状态 DONE
优先级 P0
模块 replay
依赖 TASK-228
工作树 feat-journal

## 归属与委托

第23批 features 子总控在 integration/features 复验。见 management/orders/TASK-400.json 与 docs/batch23.md。纯 Replay 库，无可见变更，独立集成由一级协调。接口或范围冲突停报。

## 技术选型与范围

生产 C# / .NET 10 net10.0，Windows x64，复用 Replay 与 Replay.Tests，沿用 228 离线库，不加依赖。仅写 dotnet/src/Replay/MatchJournal.cs、dotnet/tests/Replay.Tests/MatchJournalTests.cs、本卡、progress/handoffs/TASK-400.md、reports/TASK-400/、tests/TASK-400/。禁止改动其他工程、公共契约、配置或冻结库。

## 目标与验收

严格遵循 docs/batch23.md 第400项 Save / Load 签名。独立目录原子保存，保留重复完成及历史，最近记录经回调核对冻结库后返回。只存引用、必要元数据与积分，不存原文、建议或未来信息。无记录、非法 ID/赛制、事件数、序号边界与顺序、四家积分、坏数据、回调不通过、链接、写失败和 228 配置隔离均须覆盖或注明未测。给出调用方可用的异常约定。
仅合成离线，在本树以指定 feed 锁定还原，dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~MatchJournalTests。禁止全局测试、联网、实机、日志采集、真实推理、账户额度、070 账本、派单、发布和推送。

## 进度

已实现独立存档与重开，定向合成 10/10，features 独立复验与合并候选定向测试均 10/10，冻结库 20 场 1498 个决策、21 次往返通过。见 [复验报告](../management/reviews/features/TASK-400/5cebc37dc050edbd1907deb5f54029651c204f06.md)。整包装配待一级验收。异常约定、命令、未测项见 reports/TASK-400/verification.md 与 progress/handoffs/TASK-400.md。
