# TASK-417 交接

REVIEW。features，dev/task-417，D:/MahjongCodex/.worktrees/feat-417。委托 management/orders/TASK-417.json。生产 1c8130977ab71191b6eef9ac960fcbb77f32eb3c，探针 884d9112799e7030ba8f1c5c4234cc4f64520b09。修改 QuantityPanel、PracticeNavigation 和 LayoutCheck，未改文案、字号或统计。

候选 scratch/art/bin/App/release/MahjongCodex.App.exe。离线构建与 --layout 通过，20组标题坐标、命令、改前比较、初次离屏失效与修正、定向图见 reports/TASK-417/README.md。未跑全测，无真实日志、实发或游戏。待路线和 visual、qa 同包复验及一级组织本地交付。

本树 scratch 共40,740,237逻辑字节。保留 art、base、三个 joint-* 的对照与合成证据，sdk、tmp、packages、local.config 为工具配置与缓存。未清理。保留 Batch34-Copy-Final-3 和 Batch33-Knowledge-M1-2，待正式候选 Batch35-ReviewTitle-1 验收后由一级决定轮换。

未提交内容无。下一步第一条命令 git status -sb。交接后停写，不合并、不发布、不推送。

## 功能线本地验收 DONE

- 三方已提交的决定均为 PASS，对应 TASK-417 e15bd2d15e48b17c6cf09d4a36677cf941e29a26，Batch35-ReviewTitle-1.zip SHA256 D336DECE6D34A95C79A02D52C2D5B24A2369A4889837A64D89FC09188025C4BD。委托、改前与修订样例、截图、管理复核证据全部保留。
- manage.py accept TASK-417 --sha e15bd2d15e48b17c6cf09d4a36677cf941e29a26 通过。以 --no-ff --no-commit 合入该完整 SHA，无冲突，合并后的业务、探针和报告与审核对象一致。
- 合并后加载本机 activate.ps1，按本线审核报告的离线 Release 参数构建 dotnet/src/App、tests/Joint，输出 scratch/title417/merge417，零警告零错误。CheckJoint --layout、--midpoint、--library 均通过。20/20组标题坐标同行，1120客户区与外窗对应内容在168 DPI原窗及120 DPI离屏均为 y=38.6。复盘筛选、查词返回、74词204关联、相邻数值单位、试打及模拟时序通过。证据 scratch/title417/merge417-*.txt，20张原图在 scratch/title417/scratch/joint-76d7fb52fe5446f8af8e54e981988667。
- 本线未模拟原生125%边框或执行整包回退。仅合成定向，未全测、读取真实日志、对局、实发、清理或推送。交一级本地整合，下一步先 git status -sb 并核实路线合并双亲。本线停工。
