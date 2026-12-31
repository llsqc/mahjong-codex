# TASK-033 交接

- REVIEW，dev/task-033，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\rank，基线 1dd1f22。
- src/mahjong/rank/__init__.py 提供 settle 与 scenarios。接入 019 单家计分和 015 局界，区分即时顺位与终局目标，覆盖自摸、直击、旁家荣和、放铳和守位。供托只由 015 发放。
- 仅上述实现、tests/TASK-033/test_rank.py、reports/TASK-033/README.md、任务卡与本交接随本地提交交付，无其他待提交文件。不需公共改动。建议总控后续评估将 019 的 _basic 和 _payments 公开，现依赖其内部签名。
- Windows 11，Python 3.13.3，python -m unittest discover -s tests/TASK-033 -v 通过 11 项合成测试。管理及差异检查、复现与接口详见 [报告](../../reports/TASK-033/README.md)。
- 无开发阻塞。未测实机、视觉、真实房规或云端。接入前核实同分优先序、房规及已扣棒未结算快照。假设档位只用于支付分析，多响、包牌等不支持场景须在上游拦截。
- 下次在上述目录先运行 git status -sb，再复跑报告命令。总控验收后合并。
