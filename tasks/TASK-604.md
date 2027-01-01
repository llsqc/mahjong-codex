# TASK-604 练习桌当巡未匹配原因

状态 DONE
优先级 P0
模块 state
依赖 TASK-603
工作树 miss604

## 归属与委托

第23批第七阶段 integration-game 在 integration/integration-game 独立验收。按 management/orders/TASK-604.json 与 docs/batch23h.md 执行，无 UI 或跨线前置。

## 技术选型

生产和测试 C# / net10.0，复用 WebFlow 的 PracticeFlow 与 WebMatch 的 Matcher，不改共享工程或依赖。

## 目标

PracticeEvidence 新增 public string? MissReason { get; init; }。已匹配含过期均为 null。未匹配分 repeated_early、no_window 和 no_match。保留旧构造与行为，禁止跨巡、追认或降低现有时效与合法性保护。不涉及归档、显示或推理。

## 写入范围

仅 dotnet/src/WebFlow/PracticeFlow.cs、dotnet/src/WebMatch/Matcher.cs、dotnet/tests/WebFlow.Tests/Task604/、本卡、progress/handoffs/TASK-604.md、tests/TASK-604/、reports/TASK-604/。dotnet/tests/WebFlow.Tests/Task603/EvidenceTests.cs 仅允许为记录值相等断言补充新增字段预期，保留原断言。临时文件本树 scratch。只用合成，禁止真实日志、存档、游戏、Akagi、Steam、推理、网络、账户额度、070、跨树修改或发布。

## 验收

本机锁定离线还原，dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter "FullyQualifiedName~Task604|FullyQualifiedName~Task603|FullyQualifiedName~Task602" 及 WebMatch.Tests 定向复测。覆盖同局再次摸南响应早 2ms、首次提前、过期、清理、合法重复、无窗口和无匹配。记录命令、结果、未验项，管理检查与 git diff --check。

## 进度

合成定向复测 WebFlow 36 项、WebMatch 48 项通过，详见 reports/TASK-604/README.md。已通过 audit、[路线独立复验](../management/reviews/integration-game/TASK-604/044a79e91c2b14b9d5242e787312379b77aa87dd.md)及 accept。合并候选按本卡命令重跑 WebMatch 48 项、WebFlow 36 项，零失败零跳过。跨线整包待一级。
