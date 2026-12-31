# TASK-049 离线故障注入报告

在 Windows 11（10.0.26100，AMD64）、CPython 3.13.3、基线 c5bfafa 上运行。仅使用标准库和本仓库代码。输入为手写东风战起手、摸牌、局结束及连庄事件。每例共用一个 Offline、线程池和模拟客户端，第二局重新生成合法动作及参考。未使用真实牌局或账号。

## 复现

在 .worktrees/faults 执行以下命令。

~~~powershell
python -B -W error::ResourceWarning -m unittest discover -s tests/TASK-049 -v
python -B -m unittest discover -s tests/TASK-023
python -B -m unittest discover -s tests/TASK-042
~~~

| 套件 | 实际结果 |
| --- | --- |
| 049 | 13/13 OK，2.036 秒，无资源警告 |
| 023 | 24/24 OK，0.384 秒 |
| 042 | 17/17 OK，2.915 秒 |

## 预期与实测

| 故障 | 验收预期 | 实测 |
| --- | --- | --- |
| 空参考、适配器超时、异常、截止后才返回 | 无动作，不构造推理请求 | 4 例均为 missing_reference，错误码依次为 invalid、timeout、unavailable、timeout，首轮请求数为零 |
| 不完整 JSON、错误轮次、非法动作 | 拒绝回复，使用当轮合法首选 | 3 例均为 invalid_answer，终态 fallback / invalid |
| 子进程关闭输出后继续等待、异常退出 | 断开后及时兜底 | 2 例均为 disconnected，fallback / unavailable，分别确认 EOF 时仍存活和退出码 23 |
| 已确认收件后挂起 | 在预留时间边界兜底 | 操作期限 4000 ms，2499 ms 无结果，2500 ms 返回参考及理由，原请求结束 |
| 挂起时连续取消、直接推进到硬截止 | 不再给出动作 | 分别为 cancelled 和无动作的到期终态 |
| 有效旧回复延迟到下一轮结束后 | 不覆盖已交付结果 | 4500 ms 兜底，旧回复晚到计数 1，终态对象不变，指标仍为两条 |

13 例均重复发起相同快照并检查同一运行对象。每次实际推理仅发送一条 turn/start 并收到确认，重复轮询不再交付。所有第二轮均在虚拟 125 ms 返回同编号的合法模拟答案，来源字段为 cloud。逐个检查自建子进程已回收、两端管道关闭、读写线程结束。指标中未出现合成比赛名或异常原文。

## 范围与限制

使用 TASK-042 的 Offline 注入模拟参考与推理。测试复用 TASK-022 私有 _Peer、_params、_infer 解析管道消息，每次推理启动独立 Python worker，失败码由模拟适配器映射。时钟驱动调度截止，真实时间仅作测试防挂保护。未验证真实常驻客户端的重连、认证、额度、真实 Akagi 或云端耗时。未运行游戏、视觉、捕获或全量入口。私有接口变更时需同步测试。现有调度与取消机制满足上述场景，未新增生产恢复层。
