# TASK-042 交接

- REVIEW，dev/task-042，基线 1d1ea44。目录 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\offline，先运行 git status -sb。
- 交付 src/decision/offline/__init__.py、tests/TASK-042/test_offline.py、reports/TASK-042/README.md、本卡及本交接。无公共修改、新依赖或计划外文件。
- Windows 11、Python 3.13.3，运行 ..\env\.venv\Scripts\python.exe -B -m unittest discover -s tests/TASK-042 -v。16 项合成测试通过，详见[报告](../../reports/TASK-042/README.md)。无离线阻塞。真实服务、实际 024、性能和实机未测，视觉与捕获暂停。
- 每场在单一控制线程建 Offline(match_id, reference, client, executor, verify=verify)。reference(prefix, legal, *, deadline, cancel) 返回 Reference 或 None，client.decide 遵循 022 的 Outcome。时间为绝对单调秒。外层负责线程池生命周期。
- 逐条 update(prefix)，传入已同步的可见前缀。可在摸前 prepare(state, rules)，实摸后 start(state, window, rules, started=..., passed=..., match_rules=...) 取 Run。只从 run.local 消费 P1，按时 poll(run) 取唯一终态，失去状态调用 cancel()，结束 close()。记忆断档后需重建并重放。metrics.report() 提供脱敏诊断。
- 总控验收 024 后将其 verify(Request, Answer) 传为构造关键字 verify。返回同编号同动作的核验或修复 Answer，不能保证则返回 None。023 在回调前后校验编号和引用，拒绝时走本地参考，未接时使用本地短句。请复测真实回调对假现物、进张差及点差的处理。
- 合并时留意离线子类依赖 023 内部 _reference、_lock、_current 及 Ticket 阶段结构。若以后开放参考注入和终态快照，可替换对应适配。未更改 v1，未依赖同批实现。下一步由总控复跑编号测试、审核合并。
