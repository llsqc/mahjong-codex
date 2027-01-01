# TASK-606 交接

- REVIEW，dev/task-606，reconnect606，基线 e9a6e660f1b3530d7982388b76c745a2cf2e2ea4。完整 SHA 用 git rev-parse dev/task-606。
- 新增 WebFlow/PracticeBoundary.cs，修改 WebMatch/Matcher.cs，两测试工程 Task606/、本卡、报告与交接。无共享依赖请求，没改 tools。
- 在 reconnect606 先 git status -sb，依 [报告](../../reports/TASK-606/README.md) 锁定本地源复测。WebFlow 70 项、WebMatch 69 项通过，零失败零跳过。一级按原 Session 顺序切换 PracticeBoundary，严格只记已接受事件。
- 仅合成。未验实机、真实日志、推理、界面、一级装配及跨线长局。冻结项不变。提交后停工，保留树，不推送。
- 上级 integration-game 按 management/orders/TASK-606.json 独立复验。关注短前缀与全场歧义、截断静默、同局重复、早到及来源保护。
