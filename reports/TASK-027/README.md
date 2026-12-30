# TASK-027 离线诊断验证

在 Windows 10.0.26100、CPython 3.13.3 x64 上使用标准库和基线 101a1b8 的 src.domain。工作目录为 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\metrics。输入取自 contracts/example.json，两候选仅用于验证结构与签名。测试注入合成时间和本地校验结论。

```powershell
python -B -m unittest discover -s tests/TASK-027 -v
python scripts/manage.py check
git diff --check
git diff --cached --check
```

实测 8 项测试均通过。管理检查返回 OK 41 tasks 6 done，差异检查无空白错误。

| 核验项 | 预期与实际一致 |
|---|---|
| 分母与隔离 | Steam 半庄 6 次含漏检 1、识别失败 1、整体超时 1，云端 2/6，兜底触发 2/6、达标 1/6，合计 3/6。缺参考 3/6。两次可比动作一同一异。网页东风和未知赛制各自独立 |
| 最近秩 | 失败耗时 1 至 20 ms 的中位数 10.5、P95 为 19，追加 999 后 P95 为 20。零耗时保留。无样本计数 0，分位数与无分母的比例为 null |
| 时间与质量 | 5000 ms 且截止 5001 达标。恰逢截止、5001 ms、过期、非法、手牌错误、理由缺失或未通过均失败。8 次中仅 1 次达标 |
| 领域与展示 | 未知动作两次，展示一次。错编号展示一次。未知事实无法达标。被拦截的非法云端回复未影响及时合法兜底 |
| 重试与隐私 | 同一投影重复返回 False，分母仍为 1。跨端冲突拒绝。账号、理由、事实文本、像素、凭据及扩展载荷未进入 JSON。错误类型和时间输入被拒绝，原记录不变 |
| 50 次合成边界 | 47 次云端、1 次及时短时兜底、1 次截止时展示、1 次漏检，合计 48/50。过期展示 1 次，零展示要求未满足。这是故意注入的反例 |

## 接入与统计口径

```python
from src.metrics import Metrics

metrics = Metrics(version=27, stream="frames")
metrics.record("sample/1/8", "steam", "hanchan", detected=False)
report = metrics.report()
assert report["groups"]["steam"]["hanchan"]["counts"]["missed"] == 1
```

- 每个构建编号、证据来源和独立跑次各建一个实例。stream 取 mjai、frames、live 或 offline。上游按真值清单逐个提交结案快照，包括没有收到任何回调的机会。单线程顺序写入，不合并增量回调。同一实例内决策编号须全局唯一，冲突抛 ValueError，保留首条。
- stages 只接受 detect、capture、recognize、state、local、akagi、cloud、validate、render 的非负整数毫秒。first_ms、complete_ms、deadline_ms 均相对首次可见时刻。前两者分别是首次展示和完整展示，截止未知时省略。first_legal 排除非法动作和错误手牌。complete 保留失败的实际耗时。各阶段仅统计实测值，按升序第 ceil(0.95 n) 项取 P95。
- source 为 none、cloud 或 fallback。legal 与 reason_valid 是上游独立验证结果，默认均为假。云端还要求 v1 Request 和 Answer 通过 validate_answer。兜底传 fallback_reason，即使触发后无展示也要传。云端超时切换填 fallback_reason="timeout"，整体超时填 error="timeout"。error 表示终局失败，原因枚举见 src/metrics 的 ERRORS。错误率覆盖适配错误、校验失败及超时，可与成功兜底重叠。漏检单列。
- 以全组机会为分母，完整结果 ≤5000 ms 且严格早于已知截止才可达标。超过 5 秒单列超时，操作截止或 stale 判过期。illegal_result、expired_result 可标记已拦截回复，展示违规也计入对应结果。所有计数按涉及的决策数统计，同一次机会内多次违规只计一次。
- 缺参考按未提供携带有效 Akagi 参考的 Request 统计。仅合法、未过期且可核验的云端展示按 Action.signature() 比较，独立于理由和 5 秒达标率。报告保留签名及决策编号的 SHA-256 十六进制摘要，供本地关联。摘要可关联，输入仍须使用脱敏编号。未保存原始请求、回复及自由文本。
- 未接入真实客户端、模型、规则枚举、录像标注、调度与 UI。无法据此证明实际识别率、延迟、全量合法性或 M5 验收通过。未自动发现真值清单缺项，未验证并发写入。
