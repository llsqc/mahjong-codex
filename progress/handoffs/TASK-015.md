# TASK-015 交接

- REVIEW，dev/task-015，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\match，基线 101a1b8。
- src/rules/match/__init__.py 提供 phase 和 resolve。复用 State，按完整 Rules 和局末 Outcome 判断顺位、供托、连庄、轮庄、延长和终局。缺依据返回 unknown。
- 仅实现文件、tests/TASK-015/test_match.py、reports/TASK-015/README.md、本卡与本交接随本地提交交付。无共享文件改动或依赖变更。
- Windows 11，Python 3.13.3，python -m unittest discover -s tests/TASK-015 -v 通过 9 项合成测试。管理和差异检查命令、样例与限制见报告。没有真实客户端或人工验证。
- 下次在上述目录先运行 git status -sb，再复跑报告命令。总控验收后合并。接入时需核实房间规则、同分优先序、分数是否已包含供托，避免重复派棒。局界独立于 Event，连庄也需新 hand_id。多家和牌等未建模情形传未知，待接入层提供真实结算样例再扩展。
