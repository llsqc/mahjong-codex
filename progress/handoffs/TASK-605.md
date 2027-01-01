# TASK-605 交接

- REVIEW，dev/task-605，ops605，基线 787dc0c。完整开发 SHA 用 git rev-parse dev/task-605 获取。
- 修改 WebMatch/Mjai.cs、Matcher.cs 和 WebStream/Projection.cs，新增 WebMatch.Tests/Task605/OperationTests.cs、本卡、报告与交接。未改历史测试、共享工程和依赖。
- 在 ops605 先 git status -sb，按[定向报告](../../reports/TASK-605/README.md)复验。WebMatch 56、WebStream 24、WebFlow 36 项通过，零失败零跳过。注意合法集省略和牌牌值仍须用触发比对，立直和吃碰省略不得消除歧义。
- integration-game 按 management/orders/TASK-605.json 审计并复核。人工快照已验，规则启用、跨线装配及整包待一级。未接实机文件、界面、Steam、网络或推理，冻结项不变。开发者提交后停工，保留树，不推送。
