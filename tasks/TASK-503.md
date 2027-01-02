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

## 第四阶段完整交付续派

按 046da90 的 docs/full-delivery-scope.md 取代中期停点，原记录保留。原三级在原开发基线继续，先同步本卡说明单独提交，不合入管理树。以 integration/desktop 的 management/orders/TASK-503.json 为新委托。既有范围增补 dotnet/src/Desktop/MainPanel/，其他路径不扩大。沿用 C# WPF/MVVM 和现有依赖。允许合成自建候选窗口及仅该窗口定向截图。其余禁令不变。
覆盖本巡理由、分歧取舍、试打、三家风险、鸣牌与立直、缺证据、长文换行。去除底部重复试打区与重复标题，保留全部合法候选和返回首选。推荐理由、展开比较和风险依据等正文用宿主 TryFindResource 查找 MahjongCodex.TermText，类型 Func<string, FrameworkElement>，挂入视觉树后可发现，缺失回落原文，换巡撤销简释。无额外推理。保留中期和合成探针，适配新界面，覆盖离线回退、换巡、重复更新、主要视口和证据边界。按完整计划与文案规范交回 REVIEW，联合候选由一级组织 visual 和 qa 独立审核，未获协调不得合并。

## 完整候选进度

本卡已完成本地定向复测，合成离屏 22+15 项、自建窗 22+21 项通过。保留中期记录。见 reports/TASK-503/README.md 续派节。等待 desktop 复验及一级协调联合候选，未代签 visual、qa 或合并。
