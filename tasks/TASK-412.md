# TASK-412 练习按实际操作结束决策

状态 DONE
优先级 P0
模块 ui
依赖 -
工作树 feat-412

## 归属与委托

第30批 features 子总控在 integration/features 复验。见 management/orders/TASK-412.json，独立复核 visual。契约冲突停报。

## 技术选型与范围

生产 C# / .NET 10，Windows x64，net10.0-windows WPF 正式 App 与 tests/Joint，核心库 net10.0。复用 409、410。仅写 tools/Practice/Session.cs、tools/Practice/PracticeWindow.cs、tools/Practice/PracticeFrames.cs、tools/Practice/OperationLedger.cs、dotnet/src/App/Unified/、dotnet/src/GameState/、dotnet/src/Replay/、tests/Joint/WindowCheck.cs、dotnet/src/WebFlow/PracticeFlow.cs、dotnet/src/WebMatch/Matcher.cs、dotnet/src/WebStream/Guard.cs、dotnet/src/Domain/Table.cs、本卡、progress/handoffs/TASK-412.md、reports/TASK-412/、tests/TASK-412/。

## 目标与验收

本人未操作前持续显示有效建议，取消练习的固定匹配与高亮时限，保留重连、过期防护及历史兼容，实际舍牌轮换。只做离线模拟定向测试及屏幕外不激活 WPF 验收，禁止真实推理、账号额度、真实日志、联网、游戏、改动当前助手、发布、推送、再派单。

## 进度

完成按实际操作结束决策及长记录兼容。联合 TASK-411 离线验证通过，见 reports/TASK-412/check.md。交 features 与 visual 复核。

路线复验通过。核心功能审核见 management/reviews/features/TASK-412/7f4d6e66acce2e899f43c70e516dfbc776d570e2.md。正式实机待用户授权，本地验收不代表已同步主线。
