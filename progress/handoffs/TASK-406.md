# TASK-406 交接

- REVIEW，dev/task-406，feat-operations，基线 8914472828f2582daaa177bdb7b14de25f457a2c。
- 完成 Tracker.PracticeOperations 可选规则窗口、实际动作核对和过和状态推进。默认关闭，保留旧行为。Context.Window.Buttons 为空，调用方从 Snapshot.Legal 取规则推导结果。
- 修改 Tracker.cs、Transitions.cs、Rules.cs，新增 GameState/PracticeOperations.cs 与两个工程的 PracticeOperationsTests.cs，以及本卡、交接和 reports/TASK-406/verification.md。无共享依赖请求。
- Windows x64 .NET 10，本机 feed 锁定还原。定向 GameState 48/48、Scoring 68/68，命令和边界见报告。
- 未验跨线装配、整包、实机或真实按钮。首巡九种九牌和缺少必要指示牌保守不发窗。仅合成，维持全部冻结，不联网、不推理、不发布。
- 上级 features，management/orders/TASK-406.json。开发提交后停工。上级下一步在 features 先 git status -sb，核对开发 SHA 和交接，独立复测与验收。一级负责装配及最终复验。
