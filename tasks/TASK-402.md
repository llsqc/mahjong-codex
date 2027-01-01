# TASK-402 离线对局历史、指定重开与单条交换

状态 DONE
优先级 P0
模块 replay
依赖 TASK-400
工作树 feat-history

## 归属与委托

第23批第四阶段，features 子总控在 integration/features 独立复验。见 management/orders/TASK-402.json 与 docs/batch23d.md。无 UI，一级另行组织交叉复验。契约或范围冲突停报。

## 技术选型与写入范围

生产 C# / .NET 10 net10.0，Windows x64，沿用 Replay、Replay.Tests 与 TASK-400 的本地 v1 记录，不新增依赖。只写 dotnet/src/Replay/MatchJournal.cs、dotnet/src/Replay/JournalHistory.cs、dotnet/tests/Replay.Tests/JournalHistoryTests.cs、本卡、progress/handoffs/TASK-402.md、reports/TASK-402/、tests/TASK-402/。共享工程、既有测试、冻结库与 WPF 只读。

## 目标与验收

严格实现 docs/batch23d.md 指定的四个静态方法和 JournalItem。历史原槽倒序、赛制筛选、坏条隔离，精确重开不替代，保持旧 Load 最新场语义。单条导出导入严格限长、版本、完整性、结构及回调校验，成功才原子追加。复用原路径和链接防护，不信任外部文件名，不修改旧记录。报告写明返回与异常约定、交换格式及未测项。
仅冻结合成数据，指定本地 feed 锁定还原，dotnet test dotnet/tests/Replay.Tests --no-restore --filter "FullyQualifiedName~JournalHistoryTests|FullyQualifiedName~MatchJournalTests"。覆盖旧档兼容、筛选、缺失、损坏、回调拒绝、篡改、跨根往返、失败不追加。禁止全局测试、实机、采集、真实数据或推理、账号额度、070 账本、网络、再派单、推送及发布。

## 进度

四接口完成，锁定还原和定向合成 15/15 通过，features 独立与合并候选复测各 15/15，20 场冻结库、21 条旧档跨进程往返和 7 次拒绝不落盘通过。见 [复验报告](../management/reviews/features/TASK-402/ede9c98995bb7f7d850f972f939d05a1082a5d58.md)。交叉复验由一级协调。见 reports/TASK-402/verification.md 及 progress/handoffs/TASK-402.md。
