# TASK-068 交接

- REVIEW，dev/task-068，.worktrees/compact，基线 200d4ce。
- src/codex_client/compact/__init__.py 提供 serialize(request, legal_actions, compact=True)、restore(text, legal_actions)、verify(text, expected, legal_actions)。默认原文，独立枚举必传。共用列名，保留原 ID，无法保序或不缩短即回退。
- tests/TASK-068/bench.py、test_compact.py，reports/TASK-068/offline.md、本卡及交接一起提交。无公共接口修改或额外依赖。
- Windows 11，Python 3.13.3，复现命令和测量详见 [离线报告](../../reports/TASK-068/offline.md)。6 项通过，双赛制 6 个样本节省 8.06%–24.62%，本地编码耗时增加。
- 仅合成数据与模拟参考、答复。未测真实模型理解、延迟、额度、视觉或捕获。自由文本需可信上游，默认链路未接入。无本卡阻塞。
- 下次在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\compact 先运行 git status -sb。总控复核报告并按卡重跑。依赖 022 私有 _params，若其格式改变须重验。合并时保持显式离线选用，线上启用另行评估。
