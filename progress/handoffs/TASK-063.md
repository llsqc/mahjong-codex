# TASK-063 交接

- REVIEW，dev/task-063，.worktrees/localai，基线 212af43。
- src/manual/__init__.py 和 turns.py 增加 --turn-demo、--turn-template、--turn-file 与显式 --akagi-worker。沿用 008/018/019/021，拒绝残缺前缀，不由快照推造历史。
- tests/TASK-063/ 含合成 JSON 和测试，另含任务卡、本交接与报告。无共享接口请求，无待提交外部依赖。
- [复现命令、格式、环境及验证记录](../../reports/TASK-063/README.md)。Windows x64，Python 3.13.3。主树真实 CPU 双赛制、导入和超时回退符合预期。063/050/057 共 25 项通过，非法回复为模拟。
- 仅支持无鸣牌、无杠、未立直的摸舍历史至本人摸牌。上游模型不接收赛制长度。未测游戏、视觉、捕获、云端与打包。无本卡阻塞。
- 在 .worktrees/localai 先执行 git status -sb，再按报告复测。总控合并后重打包并验证新入口，保持默认关闭，不随包提供 worker、权重或机器路径。
