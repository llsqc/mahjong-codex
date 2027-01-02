# TASK-414 交接

- REVIEW，dev/task-414，D:/MahjongCodex/.worktrees/feat-414。基线 983d8d640827c009f0aa57a925b15fe344bee3ac，生产候选 c15ff93ca4d8b2dc04f3de4417c155776df0c59d。
- 上级 features，委托 management/orders/TASK-414.json。保留 C# / .NET 10 WPF 与原查词工厂。PracticeDesk 区分页首与卡标题，PracticeTerms 与 QuantityPanel 在正文拆分数字和单位时按原行坐标重排，保留链接和原文。未动 Desktop、模型与导航，无共享接口请求。
- tests/Joint 的 LayoutCheck、Program、WindowCheck 增加合成实窗探针入口与断言。报告 reports/TASK-414/layout.md 记录构建命令、五项定向复验、改前改后坐标和本机证据。旧版外窗 1120 DIP 的“多10张”纵差 18.6 DIP，候选为 0。极窄或超长值有自然断行边界。
- 本树 scratch 合计 20,608,426 字节，含 art、sdk、tmp、local.config 与 15 个 joint-* 合成目录。仅本机保留，未清理、未提交二进制或截图。没有待提交的业务改动。
- 未测真实对局、真实服务或全测，六冻结保持。未改系统设置，未覆盖 120 DPI。原 TASK-413 已停，本卡交接后停工。复核从本树 git status -sb 开始，由 features 复测，等一级组织 desktop、visual、qa 对同一便携包的独立决定。未代签、未合并或发布，保留 Batch31-Readability-2。

## features 路线验收完成

- DONE 限 integration/features。核实 features、desktop、visual、qa 均签署 ad530136098f3f532ce0787957c0e4b5663fe72f 的 Batch32-Layout-1.zip，SHA256 A5DA9ADD40A9ADBC7BEBA3EE18D6B35257FB28B09BB295364297778BCC44CCE8。管理 accept TASK-414 --sha ad530136098f3f532ce0787957c0e4b5663fe72f 成功。以 git merge --no-ff --no-commit 合入该 SHA，无冲突。业务、测试、开发报告与审核提交一致，未合入其他分支。
- 在 features 合并工作树按 reports/TASK-414/layout.md 的锁定离线参数重建 Release 日志版 App 和 CheckJoint，产物 scratch/layout414/merged，CandidateDir 为其 bin/App/release。两工程均零警告零错误。以 scratch/layout414 为工作目录执行 dotnet merged/bin/CheckJoint/release/CheckJoint.dll 并分别指定 --layout、--library、--midpoint、--library-window、--window，5/5 通过，失败 0。
- 168 DPI 外窗 1120×760，客户区 1936×1266 像素，“多10张。”各字符 Y 均为 18.6 DIP。等待联合与分歧阶段概览、建议各一次，试打时概览、候选分析各一次，模拟请求 1 次。原文、查词、键盘焦点、混排、双巡、冷开、复盘及舍牌撤销复验通过。合并后未另测系统 125%、物理输入或实机。
- 保留本树 scratch/layout414/merged-*.txt 和 scratch/joint-* 合成证据，排版图为该目录下 scratch/joint-8578cf3236c14eb9b245f0bb3c7a6042/outer1120.png。merged/bin 与 merged/obj 是构建产物，未清理。保留 Batch31-Readability-2。未推送、未发布，后续整合由一级协调。
