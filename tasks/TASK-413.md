# TASK-413 第四阶段中期三词查阅与双巡联通

状态 DONE
优先级 P0
模块 ui
依赖 TASK-412
工作树 feat-413

## 归属与委托

依据 046da90 的 docs/full-delivery-scope.md 和本路线 management/orders/TASK-413.json 退回原卡继续。中期停点已解除，原三级、原树及原证据保留。开发树从 f863d43 延续，禁止合入管理树。沿用 C# / .NET 10 WPF x64，原 App、Practice、CheckJoint。只写 dotnet/src/App/Unified/、tools/Practice/ 的相关展示、tests/Joint/ 合成探针、本卡、progress/handoffs/TASK-413.md、reports/TASK-413/、tests/TASK-413/。不改推理、真实调用、日志、共享契约、其他路线或第三方依赖。

## 目标与验收

执行 docs/readability-delivery-plan.md、docs/mahjong-library-draft.md、docs/analysis-copy-draft.md 和 046da90 放行全文。方案 A 七类49项知识库、牌例与校对、别名搜索、分类、宽窄适配、键盘与输入法、收藏、关联返回、原位简释及复盘保位。ClientPages 的 window.Resources 注册 MahjongCodex.TermText，类型 System.Func<string,System.Windows.FrameworkElement>。纯文本输入，返回可换行、可查词控件。换巡关闭，忙碌不跳页，故障保留原文。移除固定三词按钮及重复局况。完成摘要、回看、复盘、引导、设置、异常与授权提示文案。维护既有合成探针，适配新界面且保留时序、安全、真实按钮和失效校验。

仅合成，可测自建候选窗口及窗口内定向截图。禁真实日志与对局、推理实发、游戏、账号额度、冻结卡、联网、全测、再分派、清理、推送发布、改全局设置。按空间规则记录，标识、截图和二进制不入仓。开发交回 REVIEW，features 按 SHA 独立复验，待 visual、qa 在共同候选上正式复核及一级协调。不得提前合并。

## 进度

中期候选 f863d43 保留。完整阶段退回原卡继续。

已完成三词、双巡和复盘最小联通。离屏模拟通过，见 reports/TASK-413/midpoint.md 和 progress/handoffs/TASK-413.md。待 features 复验、visual 和 qa 跨线复核。

原卡退回整改完成。本巡摘要去除重复牌效，保留回看依据，常用术语改名。补充试打五万与手切东的数值隔离、迟返、失效及未知格式离屏检查并重新送审。

二次退回补齐正式试打与返回首选命令。经离屏 WPF 按钮验证试打、返回、跨巡拒绝、到期和停止清除，重新送审。

完整阶段已交回 REVIEW。七类 49 词、正文工厂、查询收藏、复盘往返、文案及合成检查已完成，代码 ac0fb5e。见 reports/TASK-413/full.md 和 progress/handoffs/TASK-413.md。等待路线独立复验与同一联合候选的正式跨线复核。

按视觉复核退回原卡，处理冷启动、重新查询与返回时的滚动和焦点。

修复目录自动定位卷走页首与首次焦点未生效问题。--library-window 和原三项定向验证通过。由原路线复验，旧候选的审核结论不得移用。

完整交付阶段在 integration/features 验收完成。开发提交 13ce902cf448e5c98326aae04c77eb40110ace59，三方对第二版审核通过，accept 成功。合并工作树重建和四组定向复验均通过。证据见交接及 management/reviews/features/TASK-413/13ce902cf448e5c98326aae04c77eb40110ace59.md。
