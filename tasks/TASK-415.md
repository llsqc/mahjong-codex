# TASK-415 第33批 M1 麻将知识库与复盘文案

状态 ACTIVE
优先级 P0
模块 ui
依赖 TASK-414
工作树 feat-415

## 归属与委托

features 按 docs/knowledge-m1-scope.md 仅做 F1–F5 中期，visual 与 qa 独立复核。遵守 management/orders/TASK-415.json，六冻结不动。

## 技术选型与范围

沿用 C# / .NET 10 WPF x64 和统一客户端，按 7.4 计划、7.2 复审稿、7.3 样稿实现。只在 App/Unified、tools/Practice、tests/Joint 内改业务与探针。D1 用 TileFace 所在程序集固定类型与缓存强类型委托，无组件按组呈现文字。禁嵌入 HTML。

## 目标与验收

- 1–74 精确 74 条、204 条有向关联、10 类，现物全可达。查词、键盘、搜索、收藏、来源返回、窄宽布局、分组牌例及表格遵循约定。
- 附录 M1 正文逐项留证，尤其 09、10、14–17、40、41、55、60–70。两入口异常筛选仅实时段，全部舍牌保留重建段。
- 只做合成窗口、离线原型对照和定向截图及测试。禁真实日志、实发、游戏、对局、全测、推送发布、清理、全局改动。保留旧探针。交接后止于 REVIEW，待同包复核。

## 进度

第33批 M1 已从 ASSIGNED 转 ACTIVE，完成 F1–F5 范围并转 REVIEW。生产与定向探针 6445f0dd5f9cebd45ec588ef1ea03bcba3160a98。74 条、204 条有向关联、10 类，从现物可达全部。五项合成探针通过。详见 reports/TASK-415/README.md、catalog.md 和 progress/handoffs/TASK-415.md。等待同包视觉、QA 和本线复核，未合并。

26ad593 经视觉复核退回，本次只修目录可视区与键盘焦点，保留首轮证据。
