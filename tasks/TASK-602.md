# TASK-602 练习桌事件处理与本人舍牌记录

状态 DONE
优先级 P0
模块 state
依赖 -
工作树 practice602

## 归属与委托

第23批第五阶段 integration-game 子总控在 integration/integration-game 独立验收，按 management/orders/TASK-602.json 和 docs/batch23e.md 执行。无 UI 或跨线前置。

## 技术选型

生产与测试 C# / net10.0，dotnet/src/WebFlow、dotnet/tests/WebFlow.Tests。复用已有 Guard、Tracker、Matcher，不增依赖，不改共享工程。

## 目标

按第五阶段契约实现 PracticeFlow 和 PracticePlay。只从新追加 start_game 记录，当前合法未过期参考随推进撤销。本人每次舍牌记录实际序号、局号、牌码、摸切及可信建议。合法终局保留完成结果，失同步撤销未完成记录，可信开局恢复。

## 写入范围

仅 dotnet/src/WebFlow/PracticeFlow.cs、dotnet/tests/WebFlow.Tests/Task602/、本卡、交接 progress/handoffs/TASK-602.md、tests/TASK-602/ 与 reports/TASK-602/。临时文件本树 scratch。只用合成事件，禁实机、真实日志、Steam、推理、账户额度、070 账本、网络、发布和跨树修改。共享契约冲突停报。

## 验收

本机锁定离线还原后 dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter FullyQualifiedName~Task602。覆盖双赛制、历史、过期与旧建议、重复同牌、跨局、终局、失同步及恢复。交接记录命令、结果、未验项。运行管理检查与 git diff --check。

## 进度

合成练习流与可复用夹具完成，12 项定向测试通过，见 reports/TASK-602/README.md。已通过 audit、[路线复验](../management/reviews/integration-game/TASK-602/eb238b69247c67f63472e2be54444fe59140516b.md)及 accept。合并候选按复验报告同一过滤器重跑 32 项，零失败零跳过。整包待一级。
