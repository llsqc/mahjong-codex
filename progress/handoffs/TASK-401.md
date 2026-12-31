# TASK-401 交接

- REVIEW，dev/task-401，feat-validation，基线 d8f02d5710373e5f1cec1ae4deaccae3f1f5837c。
- 第 23 批第二阶段 Replay 库按约定记录合成会话，支持脱敏关键帧、异常前后有限缓冲、中文事件、性能与摘要，静态 Replay 离线重读可在新会话重建状态。
- 仅改 dotnet/src/Replay/Validation/、dotnet/tests/Replay.Tests/ValidationJournalTests.cs、本卡、本交接和 reports/TASK-401/verification.md。无需新增依赖或共享改动。
- 复现和格式见 reports/TASK-401/verification.md。Windows x64 SDK 10.0.405 本地锁定还原，合成定向 9/9。未验实机、窗口、跨线装配、真实重绘器、文件符号链接、恶意并发、掉电及性能指标。
- 上级 features，委托 management/orders/TASK-401.json。提交后停工待复核。上级下一步在 features 运行 git status -sb，核对 SHA 并独立复验。管理树不由开发者改动。
- 装配方仅提供一级脱敏重绘 RGB8 PNG 或 null。先 Finish 再离线重读，故障时以完整识别行为准。保留实机、真实推理、账号及所有冻结项限制，不推送发布。
