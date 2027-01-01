# TASK-603 交接

- REVIEW，dev/task-603，evidence603，基线 1ef816587cb9fac3ffc95d5bd2a1203ba3a3226c。开发提交用 git rev-parse dev/task-603 查看。
- 在 dotnet/src/WebFlow/PracticeFlow.cs 增加 PracticeEvidence、Evidence 和 MarkDisplayed，保留旧实时过期行为。另有 dotnet/tests/WebFlow.Tests/Task603/EvidenceTests.cs、本卡、报告与交接，无共享改动。
- 在 evidence603 先运行 git status -sb，按[定向报告](../../reports/TASK-603/README.md)复验。合成测试 24 通过，0 失败，0 跳过。未验带建议的立直或吃碰，既有合法性保护未放宽。一级负责跨线装配和首显调用。
- integration-game 按 management/orders/TASK-603.json 独立验收。真实日志、存档、实机、推理、账户额度、070 继续冻结。未联网或发布，开发者提交后停工。
