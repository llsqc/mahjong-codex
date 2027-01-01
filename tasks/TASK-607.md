# TASK-607 练习桌局间恢复与结算连续性

状态 DONE
优先级 P0
模块 state
依赖 TASK-606
工作树 between607

## 归属与委托

第26批 integration-game 在 integration/integration-game 独立验收，按 management/orders/TASK-607.json 与 docs/batch26.md 执行，无 UI 或跨线前置。

## 技术选型

C# / net10.0，复用 WebFlow 的 PracticeBoundary 及 WebStream 投影事件，不改旧测试、共享工程或依赖。

## 目标

保留 Forward、Remember、Muted、Recoveries 和严格全场、局内前缀校验。新增 public bool BetweenHandsResume，仅本次放行重连后直接下一局时为真。严格核对本人、结算、场风局号、庄家、连轮庄、本场、供托与分数含立直扣棒。缺证冲突拒绝。隔离局间响应，不缓存、不改 tools。东一 70 摸耗尽、无人立直、零增减后同座重连进入东二庄 1、本场 1、供托 0，按本线 scratch/contract26.md 联测。

## 写入范围

仅 dotnet/src/WebFlow/PracticeBoundary.cs、dotnet/src/WebFlow/BetweenHands.cs、dotnet/tests/WebFlow.Tests/Task607/、本卡、progress/handoffs/TASK-607.md、tests/TASK-607/、reports/TASK-607/。临时文件本树 scratch。仅离线合成，禁止真实日志或存档、游戏、Akagi、界面、Steam、推理、网络、账户额度、070、跨树修改和发布。

## 验收

锁定离线还原，dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter "FullyQualifiedName~Task607|FullyQualifiedName~Task606"。覆盖 QA 约定、轮庄及连庄、跨风、立直扣棒与供托、分数冲突和缺证、换座、直接终局、旧前缀和响应隔离。记录命令、结果、未测项，管理检查与 git diff --check。

## 进度

局间恢复实现完成。WebFlow 定向 94 项通过，另测合成双赛制 2 项通过。见 reports/TASK-607/README.md，已通过 audit、[路线独立复验](../management/reviews/integration-game/TASK-607/433de9e138a0a66136f769b7e2e2e3491988ca82.md)及 accept。合并候选 WebFlow 94 项通过，零失败零跳过。一级补配及整包待验。
