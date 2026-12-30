# TASK-027 交接

- REVIEW，dev/task-027，工作树 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\metrics，基线 101a1b8。
- 已完成按决策去重、分组耗时、最近秩 P95、质量比例和白名单诊断。复用 Request、Answer、Action.signature。按每次机会的结案快照采集，漏检由真值提供方显式上报。
- 提交范围为 src/metrics/__init__.py、tests/TASK-027/test_metrics.py、reports/TASK-027/README.md、tasks/TASK-027.md 和本交接。无共享接口修改、无额外依赖或计划外未提交文件。
- Windows 10.0.26100、Python 3.13.3 x64。python -B -m unittest discover -s tests/TASK-027 -v 通过 8 项。python scripts/manage.py check 和 git diff --check 通过。详见 [报告](../../reports/TASK-027/README.md)。
- 无离线验收阻塞。真实双端、计时与云端未联调。后续需接入真值机会清单、合法性及理由核验、单调时钟和实际展示回执。
- 在上述工作树先运行 git status -sb，再复跑测试。总控合并时注意每次跑测、构建和来源分别建实例。用脱敏编号摘要关联结果，云端超时切换用 fallback_reason，整体失败用 error。保留零展示单独验收。
