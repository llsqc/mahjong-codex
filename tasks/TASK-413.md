# TASK-413 第四阶段中期三词查阅与双巡联通

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-412
工作树 feat-413

## 归属与委托

features 子总控在 integration/features 复验。见 management/orders/TASK-413.json 与 docs/midpoint-scope.md。可见改动，visual、qa 独立复核。仅到 REVIEW，不合入或签署视觉通过。

## 技术选型与范围

第30批后第四阶段中期步骤 0–1。C# / .NET 10 WPF x64，沿用 App、Practice 和 CheckJoint。仅写 dotnet/src/App/Unified/、tools/Practice/ 内相关展示 .cs、tests/Joint/ 内合成离屏测试 .cs、本卡、progress/handoffs/TASK-413.md、reports/TASK-413/、tests/TASK-413/。共享工程、依赖、推理和日志、Desktop、App/UI 只读。不要改跨线契约或旧测试断言。

## 目标与验收

遵循 docs/readability-delivery-plan.md、analysis-copy-draft.md、mahjong-library-draft.md。正式入口方案 A，现物、筋、两面三词最小阅读页与原位简释，关联词返回、实战锁定、换巡清除、复盘保留原位置与筛选。当前和上一巡文案、复盘按证据成句。复用已有控件与牌面，保留三页导航。不扩词、不启动后续步骤。
先记录相同 Joint 合成手牌改前文字、首显依据与次数，再定向验证改后参考先到、分歧、试打、出牌回填、查词和复盘。仅模拟、离屏无窗口，禁止 Show、真实输入、实发、游戏、日志、账号额度、冻结卡、联网、全测、再派单、删除、推送发布。按空间规则记录产物，标识不入仓。

## 进度

已完成三词、双巡和复盘最小联通。离屏模拟通过，见 reports/TASK-413/midpoint.md 和 progress/handoffs/TASK-413.md。待 features 复验、visual 和 qa 跨线复核。

原卡退回整改完成。本巡摘要去除重复牌效，保留回看依据，常用术语改名。补充试打五万与手切东的数值隔离、迟返、失效及未知格式离屏检查并重新送审。

二次退回补齐正式试打与返回首选命令。经离屏 WPF 按钮验证试打、返回、跨巡拒绝、到期和停止清除，重新送审。
