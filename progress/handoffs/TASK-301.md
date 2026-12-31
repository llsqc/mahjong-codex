# TASK-301 交接

- REVIEW，dev/task-301，vis-dpi，基线 9c5dff010b1973146fe00ab204da80d9eb50ce5d。
- 已交付 tests/TASK-301/ 下 check_layout.py、example.json、test_layout.py，[报告和复验方案](../../reports/TASK-301/README.md)、本卡与交接。只验证显式合成几何数据，未改产品、依赖或共享契约。无其他待提交文件。
- Windows x64，Python 3.13.9。在 .worktrees/vis-dpi 先 git status -sb，点加载 . D:/MahjongCodex/scratch/activate.ps1 后运行 python -B tests/TASK-301/check_layout.py tests/TASK-301/example.json 和 python -B -m unittest discover -s tests/TASK-301 -v。示例及 6 项自测通过，含九种合成尺寸与 DPI 组合。
- 所属 visual，委托 management/orders/TASK-301.json。提交后执行者停工，子总控按完整 SHA 独立复验工具与清单，仅合入本卡路径。无阻塞。
- 未启窗、采集、枚举、访问真实数据或验证实测指标。desktop 实际候选、系统 DPI、交付包及跨线复核另待一级通知。旧 011–013 和 070、078、099 仍冻结。
