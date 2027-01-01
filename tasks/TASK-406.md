# TASK-406 练习桌完整操作窗口与规则状态

状态 DONE
优先级 P0
模块 state
依赖 -
工作树 feat-operations

## 归属与委托

第24批 features 子总控在 integration/features 复验。见 management/orders/TASK-406.json 与 docs/batch24.md。仅核心规则，无 UI，一级另验装配与交叉回归。接口冲突停报。

## 技术选型与范围

生产 C# / .NET 10 net10.0，Windows x64，复用现有 GameState、Scoring 与对应测试。仅写 dotnet/src/GameState/ 和 dotnet/src/Scoring/ 内 .cs 源文件、新增 dotnet/tests/GameState.Tests/PracticeOperationsTests.cs 与 dotnet/tests/Scoring.Tests/PracticeOperationsTests.cs、本卡、progress/handoffs/TASK-406.md、reports/TASK-406/、tests/TASK-406/。原测试与基线、共享工程、依赖及 Domain 只读。

## 目标与验收

完整执行 docs/batch24.md 核心段。Tracker.PracticeOperations 默认关闭，启用后从可信可见事件推导完整操作集及 Key、Context。覆盖多吃法、碰杠、食替、立直限制、荣和自摸、过和振听、抢杠、实际动作推进，纯过不建窗口，未知和九种九牌候选保守拒绝。不声称真实按钮。双赛制合成回归，保留旧行为。
指定 feed 锁定还原，分别定向运行 dotnet test dotnet/tests/GameState.Tests --no-restore 和 dotnet test dotnet/tests/Scoring.Tests --no-restore，记录覆盖、限制、异常。禁止全局测试、实机文件、游戏、界面、Steam、模型或推理、账号额度、冻结卡、网络、再派单、推送和发布。

## 进度

已实现默认关闭的练习桌规则推导，GameState 48/48、Scoring 68/68。见 reports/TASK-406/verification.md 和 progress/handoffs/TASK-406.md，features 独立及合并候选复测均 116/116，独立场景 440 次断言及合成 20 场 13826 条事件通过。见 [复验报告](../management/reviews/features/TASK-406/33d18b0853b8d99ab975f5d047ea1211c160efad.md)。跨线装配待一级复核。
