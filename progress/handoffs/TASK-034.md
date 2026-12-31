# TASK-034 交接

- REVIEW，dev/task-034，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\risk，基线 1dd1f22。
- src/mahjong/risk/__init__.py 的 assess 返回逐家 Evidence 和 Estimate，risk_facts 返回分精度的 v1 Fact。按舍牌后已知现物实体计储备。危险度为启发式档位，参考打点按条件情景计算。
- 同提交含 tests/TASK-034/test_risk.py、reports/TASK-034/README.md、本卡及本交接。无其他待提交项或共享改动。
- Windows 11、Python 3.13.3，python -B -m unittest discover -s tests/TASK-034 -v 合成测试 10 项通过。手算样例和限制见报告。无真实验证，无视觉、捕获或云端请求。
- 无开发阻塞。未校准实战表现。总控接入时传同局可见事件与独立合法候选，勿将区间当实际损失。复用了 TASK-019 内部 _basic、_next 及 shapes，若后续重构请保留兼容或提供公共等价函数。
- 下次在上述目录先运行 git status -sb，再由总控复测 TASK-034 并验收。无需新增依赖。
