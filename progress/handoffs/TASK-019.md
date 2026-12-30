# TASK-019 交接

- REVIEW，dev/task-019，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\scoring，基线 234b56d。
- src/mahjong/scoring/ 下 __init__.py、shapes.py、yaku.py 提供单家四麻终局拆解、计番符、含本场分差与独立资格查询。未和牌不估值。
- 随附 tests/TASK-019/test_score.py、reports/TASK-019/README.md、本卡和交接。无共享文件、依赖变更或额外待提交项。
- Windows 11，Python 3.13.3。python -m unittest discover -s tests/TASK-019 -v 通过 16 项合成测试，007、015、016 回归共 36 项通过。报告含复现、失败修正、手算依据及边界。
- 下次在该树先 git status -sb。总控验收后对接 018 的 has_yaku(state, action, events) 三态，未知时禁止宣称完整。015 仅接收加过 deltas 且保留 sticks 的快照，不再次加 pot。
- 无开发阻塞。未实测 Steam 房规、未联调 018。正式接入前核实事件与固定规则，包牌和多响等未支持情形须拦截。网页暂缓。
