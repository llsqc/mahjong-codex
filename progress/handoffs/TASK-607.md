# TASK-607 交接

- REVIEW，dev/task-607，between607，基线 61975dc9952199070720de6114998d6debcce8a9。开发提交用 git rev-parse dev/task-607。
- WebFlow/PracticeBoundary.cs 增加 BetweenHandsResume，BetweenHands.cs 校验直接跨局结算，另有 WebFlow.Tests/Task607/BetweenTests.cs、本卡、交接及报告。无共享依赖请求，未改 tools。
- 在 between607 先 git status -sb，再依[定向报告](../../reports/TASK-607/README.md)复测。38 项新旧边界测试通过，含旧练习和模拟回归共 94 通过。另测 291 行双赛制合成输入 2/2。
- 仅合成，未验证跨线补配、实机、界面、推理、高负载与整包。缺证、途中流局或多响拒绝直接恢复。早到响应补配与装配由一级负责。
- integration-game 按 management/orders/TASK-607.json 审计并独立复验，保留工作树。冻结项不变，未推送。开发者提交后停工。
