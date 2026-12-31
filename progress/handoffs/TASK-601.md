# TASK-601 交接

- REVIEW，dev/task-601，vision601，基线 55201fcc12a3b496fa7d05204ed469ceb2206fc9。开发提交用 git rev-parse dev/task-601 获取。
- 实现 TableAnalyser、TableLayout 和 Fixture，按合成 BGR 实际像素定位、匹配与拒识。源码限 dotnet/src/Vision/Validation/，测试限 dotnet/tests/Vision.Tests/Validation/，另有本卡、报告及交接。临时文件仅 scratch 和忽略的构建目录，无共享请求。
- 在 vision601 先运行 git status -sb，依 [定向报告](../../reports/TASK-601/README.md) 复测。16 通过、0 失败、0 跳过。使用现有 net10.0-windows 工程。首次还原 SDK 访问受限，报告提供显式属性与锁定离线配置。
- 仅合成字形和布局，未做实机校准、跨线集成或 UI 验证。实测依赖一级另行取得用户授权并提供脱敏标注。无窗口、进程或游戏探测，无推理、账户额度、070 账本操作，无推送发布。
- 对应 management/orders/TASK-601.json。原执行者提交后停工，由 integration-game 在开发 SHA 上审计并独立复测。保留工作树，合并前确认识别值域与结算语义。
