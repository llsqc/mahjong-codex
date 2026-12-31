# TASK-024 交接

- REVIEW，dev/task-024，.worktrees/verifier，基线 1d1ea44。无阻塞，待总控验收。
- 改动为 src/decision/verify/__init__.py、tests/TASK-024/test_verify.py、reports/TASK-024/README.md、本交接与任务卡。无共享文件变更或接口请求，以上一并提交。
- 在 `D:\tools\MahjongCopilot\MahjongCodex\.worktrees\verifier` 先运行 `git status -sb`，再运行 `& '..\env\.venv\Scripts\python.exe' -B -m unittest discover -s tests/TASK-024 -v`。Windows 11、Python 3.13.3，11 项通过，见[报告](../../reports/TASK-024/README.md)。真实调度与模拟推理，未测在线及游戏相关流程，恢复需用户授权。
- 总控合并后在调用端使用 `from src.decision.verify import verify` 和 `Scheduler(client, executor, verify=verify)`。调度器负责完整合法集、时限与轮次。回调只采用 collect 提供的同动作、同归属精确事实，替换时同步缩减引用。无可靠事实返回 None，由调度器走 invalid 兜底。新增事实类型需同步扩展来源清单，当前不保留自由解释或推算差值。
