# TASK-018 交接

- REVIEW，dev/task-018，actions，基线 234b56d。
- src/mahjong/actions/__init__.py 实现局内动作、规则与按钮核对、过水状态及和牌资格注入。tests/TASK-018/test_actions.py 提供合成金标。其余修改为本交接、任务卡与 reports/TASK-018/README.md。无共享文件改动。
- 下次从 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\actions 先运行 git status -sb，再运行 python -m unittest discover -s tests/TASK-018 -v。Windows 11、Python 3.13.3 下本任务 18 项、关联回归 36 项通过。完整命令和接口假设见报告。
- 未进行真实 Steam 或 019 联调。总控需在确认房规和按钮映射后传入 ActionRules、Window、分局保存的 PassedWin，并接入 019 的三态 eligible。未知历史或资格时检查 reasons，禁止直接将 actions 当作完整集合。使用 require_complete() 对接 007。
- 合并需保留 016 的 calculate 接口。015 仅负责局间处理。无公共依赖变更请求，无其他待提交文件。未推送或合并。
