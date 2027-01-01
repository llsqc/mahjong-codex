# TASK-605 练习桌 MJAI 操作匹配与投影

状态 REVIEW
优先级 P0
模块 state
依赖 TASK-604
工作树 ops605

## 归属与委托

第24批 integration-game 在 integration/integration-game 独立验收。按 management/orders/TASK-605.json 与 docs/batch24.md 执行，无 UI 或跨线前置。

## 技术选型

生产和测试 C# / net10.0，复用 WebMatch、WebFlow 与 WebStream，保留既有测试，不改共享工程或依赖。

## 目标

在可信人工合法快照上绑定他家舍牌和杠、本人摸牌及吃碰后响应。核对 none、hora、reach、chi、pon、各杠和舍牌语义，含消费牌、目标、赤五。仅唯一确定时允许省略，拒绝歧义、错误参数和串巡。保留来源、时效、重复、重放和乱序保护。检查 WebStream 投影。Tracker、新开关、装配和账本不在本卡。

## 写入范围

仅 dotnet/src/WebMatch/ 下 Matcher.cs、Mjai.cs、Operations.cs，dotnet/src/WebFlow/PracticeFlow.cs、dotnet/src/WebStream/Projection.cs，以及 dotnet/tests 下 WebMatch.Tests、WebStream.Tests、WebFlow.Tests 各自 Task605/，本卡、progress/handoffs/TASK-605.md、tests/TASK-605/、reports/TASK-605/。临时文件本树 scratch。仅离线合成，禁真实文件、游戏、Akagi、界面、Steam、推理、网络、账户额度、070、跨树修改或发布。

## 验收

锁定本机离线还原，dotnet test dotnet/tests/WebMatch.Tests --no-restore，按实际改动定向复测 WebStream.Tests 与 WebFlow.Tests。覆盖各操作正反例、投影、非法来源、迟到、乱序与重复。记录命令、结果、未测项，管理检查与 git diff --check。

## 进度

MJAI 语义匹配与投影完成。合成定向测试 116 项通过，见 reports/TASK-605/README.md。待路线独立复验与一级跨线装配。
