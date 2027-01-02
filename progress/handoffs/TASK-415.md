# TASK-415 交接

- REVIEW，dev/task-415，D:/MahjongCodex/.worktrees/feat-415。基线 0ff04a2ae9667d4b9cc196f238b1321e15858a46，生产代码与探针 6445f0dd5f9cebd45ec588ef1ea03bcba3160a98。上级 features，委托 management/orders/TASK-415.json。
- 实施仅到 M1。App/Unified 下 MahjongTerms、TermCatalog、KnowledgeExamples、PracticeLibrary、PracticeTerms 负责 74 词、图表接口、搜索阅读与回退。ClientPages、JournalCommands、PracticeCopy、PracticeDesk、ReviewPages 与 tools/Practice 下 PracticeNavigation、PracticeReview 负责设置、动作、分析和异常筛选。tests/Joint 保留旧版并扩充定向探针。没有共享工程修改或未提交业务文件。
- 见 reports/TASK-415/README.md 与 catalog.md。复用 .NET 10.0.405 WPF、Python 3.13、离线 feed，五项合成探针通过。首次复盘返回未恢复焦点，改为视觉树挂载后恢复，两档回归通过。未使用真实对局、日志、程序启动或实发服务。设置启动失败仅触发非法路径校验。
- 本树 scratch 共 31,272,237 逻辑字节，art 是隔离 Release 产物，sdk、tmp、local.config 为本地配置和缓存，20 个 joint-* 为本卡合成运行。最终证据目录见报告，基线在 joint-8ee1b3e8ca82430987f9abb18a40ecbd 与 joint-ca94b77edd1c4ca6bd6dc044447f1916。未清理。保留 Batch32-Layout-1 及上版 Batch31-Readability-2，不改动其目录。
- 下一步从本树 git status -sb 开始。等 features 独立复验及一级指定联合包。须核实 TASK-504 固定类型 Groups、Table 实际装配和改版比较文案、DPI、读屏与同包回退。当前仅复测单线文字回退和旧桌面。visual、qa 独立复核，六冻结不动。三级交接后停工，不 accept、不合并、不推送。

## 退回后交接

26ad593 原证据保留。当前 REVIEW，生产修正 7561e575af6dd69669a2da582d3852f68dab52c5，探针 2e3a5ac8b23b6fc22dfff3dd2d6219dc8a8a01fd。仅 PracticeLibrary、LibraryWindow、WindowCheck 和本卡证据。四档坐标、并发双份结果见 reports/TASK-415/README.md 末节。scratch 更新为 31,290,695 字节、24 个 joint-* 目录，未清理。下一步由 features 复测，等新版同包复核，不沿用旧决定。交回后停工。

## 路线 DONE

第34批授权收妥 M1。03ea6b4ae9280ed991230856835ad74acf8bb0ff 通过 features、visual、qa 三线同包复核及 accept。合入后单线离线 Release 构建成功，--library、--midpoint、--library-window 三项均通过，见本树 scratch/m1415/accepted415-*.txt。保留旧证据，后续文案另卡。
