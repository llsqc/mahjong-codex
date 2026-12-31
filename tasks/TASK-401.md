# TASK-401 验证中心合成会话记录与重放

状态 DONE
优先级 P0
模块 replay
依赖 TASK-400
工作树 feat-validation

## 归属与委托

第23批第二阶段 features 子总控在 integration/features 独立复验。见 management/orders/TASK-401.json、docs/batch23b.md。仅库层，无界面，整包与跨线复验由一级协调。接口冲突停报。

## 选型与范围

生产 C# / .NET 10 net10.0，Windows x64，复用 Replay 和 Replay.Tests，不新增依赖。仅写 dotnet/src/Replay/Validation/、dotnet/tests/Replay.Tests/ValidationJournalTests.cs、本卡、progress/handoffs/TASK-401.md、reports/TASK-401/、tests/TASK-401/。既有 MatchJournal、Domain、工程与共享契约只读。

## 目标与验收

按 docs/batch23b.md 实现 ValidationJournal 与静态 Replay。每次新会话，白名单校验与路径防护，按序追加 Sample、事件和性能，安全关键帧、有限缓冲的异常前后约两秒、结束摘要与离线状态恢复。无图不写图，非牌桌拒绝保存画面，严禁原始像素。报告写明文件格式、事件和异常定义、缓冲限制、调用约定。
仅合成离线，在本树指定 feed 锁定还原，dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~ValidationJournalTests。覆盖正常重放、时序和状态变化、非法字段、异常片段、链接越界、损坏文件、结束及资源释放。遵守批次禁令，禁止探测真实进程与窗口、采集、真实输入、推理、账号、网络、推送、发布、全局测试及再派单。

## 进度

已实现 ValidationJournal，Windows x64 离线定向 9/9 通过，features 独立复验与合并候选各 9/9，101 帧回放与 41 帧异常片段、一级白名单边界通过。见 [复验报告](../management/reviews/features/TASK-401/b0957a8cd1d9cfc12a121225c4fb14804d7fbce6.md)。跨线复验待一级协调。调用约定、限制与复测见 reports/TASK-401/verification.md。
