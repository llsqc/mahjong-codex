# TASK-414 交接

- REVIEW，dev/task-414，D:/MahjongCodex/.worktrees/feat-414。基线 983d8d640827c009f0aa57a925b15fe344bee3ac，生产候选 c15ff93ca4d8b2dc04f3de4417c155776df0c59d。
- 上级 features，委托 management/orders/TASK-414.json。保留 C# / .NET 10 WPF 与原查词工厂。PracticeDesk 区分页首与卡标题，PracticeTerms 与 QuantityPanel 在正文拆分数字和单位时按原行坐标重排，保留链接和原文。未动 Desktop、模型与导航，无共享接口请求。
- tests/Joint 的 LayoutCheck、Program、WindowCheck 增加合成实窗探针入口与断言。报告 reports/TASK-414/layout.md 记录构建命令、五项定向复验、改前改后坐标和本机证据。旧版外窗 1120 DIP 的“多10张”纵差 18.6 DIP，候选为 0。极窄或超长值有自然断行边界。
- 本树 scratch 合计 20,608,426 字节，含 art、sdk、tmp、local.config 与 15 个 joint-* 合成目录。仅本机保留，未清理、未提交二进制或截图。没有待提交的业务改动。
- 未测真实对局、真实服务或全测，六冻结保持。未改系统设置，未覆盖 120 DPI。原 TASK-413 已停，本卡交接后停工。复核从本树 git status -sb 开始，由 features 复测，等一级组织 desktop、visual、qa 对同一便携包的独立决定。未代签、未合并或发布，保留 Batch31-Readability-2。
