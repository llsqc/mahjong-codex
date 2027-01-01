# TASK-410 当前与上一巡建议并存

状态 DONE
优先级 P0
模块 ui
依赖 -
工作树 feat-410

## 归属与委托

第30批 features 子总控在 integration/features 复验。见 management/orders/TASK-410.json，独立复核 visual。契约冲突停报。

## 技术选型与范围

生产 C# / .NET 10，Windows x64，net10.0-windows WPF 正式 App 与 tests/Joint，决策库 net10.0。复用现有日志练习链路。仅写 tools/Practice/Session.cs、tools/Practice/PracticeWindow.cs、tools/Practice/PracticeFrames.cs、dotnet/src/App/Unified/PracticeDesk.cs、dotnet/src/App/Unified/LivePanel.cs、tests/Joint/WindowCheck.cs、本卡、progress/handoffs/TASK-410.md、reports/TASK-410/、tests/TASK-410/。

## 目标与验收

Akagi 即显，已过操作期仅文字，Codex 迟到结果只匹配原决策，下一巡本人舍牌前保留上一巡。新局、断线、停止清空。屏幕外合成窗口验证，不影响前台。共同接口 JointAnalysis.PreviousResult（Advice?），Result 保持实时有效。仅离线定向测试，禁止真实推理、账号额度、真实日志、网络、游戏、改动当前助手、发布、推送、再派单。

## 进度

已实现两巡展示和迟到文字更新。合并 TASK-409 在独立 scratch 构建并通过离屏合成测试，详见 reports/TASK-410/check.md。提交复验，独立视觉与实机未验。

路线复验通过。核心功能审核见 management/reviews/features/TASK-410/c99d74dd9348797bb91ed4a22d14762ec20538d8.md。正式实机待用户授权，本地验收不代表已同步主线。
