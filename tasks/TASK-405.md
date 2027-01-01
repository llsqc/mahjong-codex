# TASK-405 练习复盘缺失原因与纯文本牌图

状态 DONE
优先级 P0
模块 replay
依赖 TASK-404
工作树 feat-tiles

## 归属与委托

第23批第七阶段，features 子总控在 integration/features 复验。见 management/orders/TASK-405.json 和 docs/batch23h.md。仅库与字符串输出，界面、控制台接入和整包由一级负责。契约冲突停报。

## 技术选型和范围

生产 C# / .NET 10 net10.0，Windows x64，复用 Replay、Replay.Tests 与 TASK-404。仅写 dotnet/src/Replay/PracticeJournalV2.cs、dotnet/src/Replay/PracticeTiles.cs、dotnet/tests/Replay.Tests/PracticeReviewTests.cs、本卡、progress/handoffs/TASK-405.md、reports/TASK-405/、tests/TASK-405/。既有测试和共享工程只读，不新增依赖。

## 目标与验收

按 docs/batch23h.md 新增 PracticeDetail.MissReason 的可选 init 属性、严格校验及存档读写，旧构造、缺字段旧档和既有行为不变。已匹配含过期只可为 null。实现 PracticeTiles.Render 等宽多行牌面，区分三门、字牌、赤五、实际与建议，重复同牌只标一次，普通控制台无需麻将字体。只返回字符串，不写终端。
本树指定 feed 锁定还原。dotnet test dotnet/tests/Replay.Tests --no-restore --filter "FullyQualifiedName~PracticeJournal|FullyQualifiedName~PracticeReviewTests"。合成覆盖新旧档、拒绝和坏槽隔离、标记、行宽与特殊输入。禁止全局测试、真实日志或存档、实机、Akagi、Steam、推理、账号额度、070、网络、再派单、推送发布。

## 进度

一级经 features 补充授权本卡增加同参 RenderChinese，保留 Render。已完成原因读写与两种牌图，定向合成 19/19。报告见 reports/TASK-405/verification.md，features 独立及候选各 19/19，跨进程原因读写、11 次拒绝、双语 37 种牌面与简中 71 列复验通过。见 [复验报告](../management/reviews/features/TASK-405/423bb266d3e462a24a83c78ea34f080c2e07fe4c.md)。集成由一级复核。
