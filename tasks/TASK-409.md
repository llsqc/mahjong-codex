# TASK-409 Codex 双通道异步推理与过期控制

状态 DONE
优先级 P0
模块 decision
依赖 -
工作树 feat-409

## 归属与委托

第30批 features 子总控在 integration/features 复验。见 management/orders/TASK-409.json，独立复核 control。契约冲突停报。

## 技术选型与范围

生产 C# / .NET 10，Windows x64，net10.0-windows WPF 正式 App 与 tests/Joint，决策库 net10.0。复用现有日志练习链路。仅写 tools/Practice/JointAnalysis.cs、dotnet/src/Decision/、tests/Joint/Program.cs、tests/Joint/Cases.cs、本卡、progress/handoffs/TASK-409.md、reports/TASK-409/、tests/TASK-409/。

## 目标与验收

定位旧结果缺失原因。按会话、局、本人实际舍牌计数和决策键隔离，第二次本人舍牌取消该请求，允许上一巡异步回看。双独立客户端，不重试，保留安全与合法性检查，模拟验证并行、取消、迟到与乱序。共同接口 JointAnalysis.PreviousResult（Advice?），Result 保持实时有效。仅离线定向测试，禁止真实推理、账号额度、真实日志、网络、游戏、改动当前助手、发布、推送、再派单。

## 进度

已实现两通道、本人舍牌边界、实时与延迟结果分离及定向模拟测试，见 reports/TASK-409/verification.md。真实联测未执行，交 features 及 control 复验。

路线复验通过。核心功能审核见 management/reviews/features/TASK-409/909681d0af966b63804b3b635ce747dec7480934.md。正式实机待用户授权，本地验收不代表已同步主线。
