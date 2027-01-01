# TASK-411 联合推理失败排查与持续接收

状态 DONE
优先级 P0
模块 decision
依赖 -
工作树 feat-411

## 归属与委托

第30批 features 子总控在 integration/features 复验。见 management/orders/TASK-411.json，独立复核 control。契约冲突停报。

## 技术选型与范围

生产 C# / .NET 10，Windows x64，net10.0-windows WPF 正式 App 与 tests/Joint，核心库 net10.0。复用 409、410。仅写 tools/Practice/JointAnalysis.cs、dotnet/src/Decision/Scheduler.cs、tests/Joint/Program.cs、tests/Joint/Cases.cs、dotnet/src/Codex/Protocol.cs、dotnet/src/Codex/DecisionClient.cs、dotnet/src/Codex/Transport/Subscription.cs、本卡、progress/handoffs/TASK-411.md、reports/TASK-411/、tests/TASK-411/。

## 目标与验收

检查协议、模型配置、失败原因，练习已匹配决策取消固定推理时限，双通道保留实际操作边界，安全合法性校验不变。只做离线模拟定向测试及屏幕外不激活 WPF 验收，禁止真实推理、账号额度、真实日志、联网、游戏、改动当前助手、发布、推送、再派单。

## 进度

双客户端预热提前就绪已离线复现并修复，接入 412 操作边界并透传脱敏失败分类。见 reports/TASK-411/verification.md，待 features 与 control 复验。

路线复验通过。核心功能审核见 management/reviews/features/TASK-411/a7d1bb2f0276804f511ebf85637adc9483f36cc3.md。正式实机待用户授权，本地验收不代表已同步主线。
