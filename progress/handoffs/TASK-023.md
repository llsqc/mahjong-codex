# TASK-023 交接

- REVIEW，dev/task-023，.worktrees/scheduler，基线 1dd1f22。仅本地提交，待总控验收。
- src/decision/__init__.py 提供 Scheduler、Ticket、Decision 和 Verifier，facts.py 汇集 017、019、020。另改 tests/TASK-023/test_scheduler.py、reports/TASK-023/README.md、任务卡和本交接。无公共接口变更请求。
- 在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\scheduler 先运行 git status -sb。复现用 & '..\env\.venv\Scripts\python.exe' -B -m unittest discover -s tests/TASK-023 -v。Windows 11、Python 3.13.3，23 项通过。详见 [离线报告](../../reports/TASK-023/README.md)。
- 使用真实 021 Python 适配层、022 离线失败路径，模拟工作进程和成功推理。未测真实服务、额度、视觉或真实环境。无需打开游戏。无本卡阻塞。

## 集成约定

调用方持有 DecisionClient 和至少两个工作线程的 ThreadPoolExecutor，按有序流创建 Scheduler(client, executor, verify=...)。start(prefix, state, legal, started=t0, deadline=游戏绝对截止时刻) 返回 Ticket。时间均为单调秒，不明截止传 None。传同一快照的 Prefix、State、完整 Result，已确认计点事件才传 scoring_events。相同编号复用并只收紧期限。换局使用新手局实例，状态失效、操作或失焦调用 cancel(ticket) 并清除旧建议。

每次事件循环及 cutoff、end 时调用 poll(ticket)，只消费一次非空返回。source 为 cloud、fallback 或 none，fallback 应标注“本地 · Akagi”。none 无动作，仅缺参考时有提示。短时兜底后保持后台请求到期限或取消。Ticket.result 仅供审计，勿用于重新展示。stages 是相对 t0 的起止毫秒，另保留 warm、client_code、reference_error、late。不要记录原始请求和回复。

TASK-024 在 src/decision/verify/ 提供 (Request, Answer) -> Answer | None 并注入 verify。只接受同轮同动作、引用有效的修正结果，拒绝或异常走本地兜底。缺省用本地事实重写理由，无法计点时省略对应事实。语义核验和风格应用仍待后续任务，applied_style 保持空。总控验收合并后可安排 024。
