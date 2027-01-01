# TASK-603 练习桌同巡参考证据与首显回执

状态 DONE
优先级 P0
模块 state
依赖 TASK-602
工作树 evidence603

## 归属与委托

第23批第六阶段 integration-game 子总控在 integration/integration-game 独立验收。按 management/orders/TASK-603.json 与 docs/batch23g.md 执行，无 UI 或跨线前置。

## 技术选型

生产和测试 C# / net10.0，dotnet/src/WebFlow 与 dotnet/tests/WebFlow.Tests。扩展 TASK-602，保留已有测试、接口与合法性保护，不改共享工程。

## 目标

新增 PracticeEvidence、与 Plays 同序的 Evidence 及 MarkDisplayed()。按第五阶段原逻辑撤销实时过期建议。按第六阶段契约区分普通、立直宣言及立直后舍牌，跟踪本人摸牌或吃碰至舍牌的合法首次绑定、首次显示与思考时间，拒绝迟到和跨巡引用，失同步清理。重放、结算与吃碰合法动作扩展归一级。

## 写入范围

仅 dotnet/src/WebFlow/PracticeFlow.cs、dotnet/tests/WebFlow.Tests/Task603/、本卡、progress/handoffs/TASK-603.md、tests/TASK-603/ 与 reports/TASK-603/。临时文件仅本树 scratch。仅合成，不读真实日志和存档，不启动 Akagi、实机、Steam、推理或网络，不碰账户额度和 070，不跨树修改或发布。共享契约冲突停报。

## 验收

锁定离线还原后 dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter "FullyQualifiedName~Task603|FullyQualifiedName~Task602"。覆盖时间边界、首次显示、无匹配、迟到、宣言与立直后、跨局和失同步。记录命令、结果、未测项，管理检查和 git diff --check。

## 进度

同巡证据与首显回执已实现。合成测试 24 项通过，详见 reports/TASK-603/README.md。已通过 audit、[路线复验](../management/reviews/integration-game/TASK-603/9fb385e889bb76e70c993e89827162653a0af3e8.md)及 accept。合并候选按本卡命令重跑 24 项，零失败零跳过。带建议的立直与吃碰组合及跨线整包待验。
