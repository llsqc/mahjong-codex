# TASK-020 交接

- REVIEW，dev/task-020，工作树 defense，基线 234b56d。
- src/mahjong/defense/__init__.py 提供逐家现物证据、实体可见数和候选 Fact。保留被鸣来源及赤五牌码，按同种牌判断荣和安全。未知时序不推断，筋与壁不作保证。
- 同批提交 tests/TASK-020/test_defense.py、reports/TASK-020/README.md、本交接和 tasks/TASK-020.md。无共享修改或新增依赖，无其他计划外文件。
- Windows 10.0.26100，Python 3.13.3。python -m unittest discover -s tests/TASK-020 -v 通过 11 项，TASK-007 通过 18 项。管理及空白检查通过。命令和预期详见报告。
- 仅合成验证。Steam 实局和端到端需后续集成环境，网页暂缓，无云端请求。无本卡阻塞。
- 下次进入 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\defense，先运行 git status -sb。总控复验后合并。接入时核对局标识，传入同一快照可见事件前缀，缺失则用快照模式。
