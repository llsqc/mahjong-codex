# TASK-503 中期对比区建议、分歧、试打与风险说明

状态 REVIEW
优先级 P0
模块 ui
依赖 -
工作树 desktop503

## 归属与委托

desktop 子总控 integration/desktop 复验，management/orders/TASK-503.json，ui=true，visual 与 qa 独立复核。按 docs/midpoint-scope.md、readability-delivery-plan.md 步骤 0–1、analysis-copy-draft.md，止于 REVIEW，不签 PASS 或合入。

## 技术选型与范围

第四阶段中期，C# WPF/MVVM net10.0-windows x64，dotnet/src/Desktop/Desktop.csproj，复用现有证据与 V3.1。仅写 dotnet/src/Desktop/Comparison/、tests/TASK-503/、reports/TASK-503/、本卡和 progress/handoffs/TASK-503.md。临时产物本树 scratch。禁止改 Unified、Joint、契约、依赖、词库及其他任务，不记录会话标识。

## 目标与验收

按同巡可信证据写专业完整句。建议首显不等待详情，来源不能充当理由，分歧讲清取舍，不重复，不编造，试打不挪用首选证据，风险按对手与依据区分，换巡不残留。仅合成离屏，尽量复用现有 Joint 同一手牌。先留基线，再记录前后实际文本、首显依据、调用次数及未覆盖项。覆盖 Akagi 先到、分歧、一致、试打、缺证据、失效、换巡等，提供可展示证据和定向复跑命令。禁止开窗、游戏、真实日志、实发、账号、额度、070、全测、网络、推送、删除、改全局及再派单。按管理 check 与 git diff --check 后交接提交。

## 进度

控件级中期候选已提交复验。22 项合成离屏检查通过。基线、文本、复现步骤见 reports/TASK-503/README.md。待 desktop、visual 和 qa 复核，未实窗验收，不合入。
