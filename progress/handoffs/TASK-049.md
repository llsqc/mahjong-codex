# TASK-049 交接

- REVIEW，dev/task-049，.worktrees/faults，基线 c5bfafa。
- 已完成模拟故障、取消、时限、唯一交付、子进程回收及下一轮恢复验证。沿用已有调度器，无生产代码或公共接口修改请求。
- 本次提交包含任务卡、本交接、reports/TASK-049/README.md、tests/TASK-049/test_recovery.py 及 worker.py。无其他待交付文件。
- Windows 11、Python 3.13.3，模拟测试 049 通过 13 项，回归 023 和 042 分别通过 24、17 项。命令和证据见 [报告](../../reports/TASK-049/README.md)。
- 仅合成数据和测试子进程。未测真实常驻服务重连及真实时延，未执行额度、云端、游戏或视觉验证。无本卡阻塞。
- 总控在 .worktrees/faults 先执行 git status -sb，再执行 python -B -W error::ResourceWarning -m unittest discover -s tests/TASK-049 -v。复核测试对 TASK-022 私有管道解析接口的依赖后验收。本分支不合并、不推送。
