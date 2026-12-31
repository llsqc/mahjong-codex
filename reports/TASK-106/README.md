# TASK-106 网页组合故障事件库

基线 b6f15a4，Windows x64、Python 3.13.3，标准库与仓库已有模块。工作树 faultcases 根目录执行

```powershell
python -B -m unittest discover -s tests/TASK-106 -v
python -B scripts/manage.py check
git diff --check
git diff --cached --check
```

3 项测试通过、无跳过。east_only 与 hanchan 各 13 组，各 158 行、18 次预期展示、140 行无输出，单次合计 316 行、36 次展示。独立生成并重放两次，逐行结果一致，无额外展示、漏配或编号差异。计数不含第二次重放和故意失败的反例。

## 重放与判据

tests/TASK-106/fault_cases.py 的 library(fmt) 生成有序 Case。每个 Step 提供完整合成行、单调时钟、预期 Guard 原因和可选展示编号。沿用 100 的开局与摸舍构造器，东风战东一局、半庄战南一局。本人摸切 8m，跨巡经过其余三家摸舍。使用 076 Guard、074 Tracker 和 075 Matcher，模拟 bot_reaction。逐行比较 op、allow、reason 和完整 Reference。展示指匹配参考交给模拟接收端，动作固定为基线摸切 a12，排名仅含该动作。没有参考的行包括正常推进和故障拒绝。Matcher 使用摸牌 seen 后 5 秒的测试截止，不覆盖 Flow 的 3.5 秒参考截止。

表内编号从 1 起按到达顺序计，两种赛制相同。展示栏最后一项为恢复点，其余行都不得展示。A、B、C、D 分别表示 web-1/1/2、web-1/1/10、web-2/1/2、web-3/1/2。

| 序列 | 触发编号 | 预期与边界 | 展示行及编号 |
|---|---|---|---|
| repeat-stale | 12、14 | 重复响应丢弃，早于本巡摸牌的时间戳拒绝，相等可配，16、17 行再次响应均无输出 | 4 A、15 B |
| early-inside | 12 | 响应先到 0.499 秒，摸牌时配对 | 4 A、13 B |
| early-limit | 12、13 | 先到恰满 0.5 秒失效，等待新响应 | 4 A、14 B |
| unanswered | 11–13 | 上巡缺响应，同牌歧义拒绝，轮换重建 | 17 C |
| equal-stamp | 12–14 | 新摸时间等于上次配对时间，拒绝后轮换 | 4 A、18 C |
| gap-backfill | 4、5 | 跳号重置，补发旧序号丢弃，未同步摸牌拒绝 | 10 C |
| missing-reset | 4、5 | 换代缺 reset，迟到响应不能恢复 | 9 C |
| old-epoch | 4、8 | 轮换后旧代响应丢弃，保留新窗口 | 9 C |
| rotate-replay | 5、8–10 | 轮换后重放已配对摸牌和响应，仅重建 | 4 A、14 D |
| history-live | 4、7–9 | 历史摸牌接实时响应无展示，再轮换 | 13 D |
| deadline-duplicate | 4–6 | 恰满 5 秒拒绝，再发去重 | 10 C |
| expired-draw | 3–5 | 读入已满 5 秒的摸牌不能开窗 | 9 C |
| old-seq-inside | 4 | 同序号响应丢弃，新响应在 4.999 秒可配 | 5 A |

test_fault_cases.py 的 replay 从空状态按到达顺序检查，首个不符即输出 JSON，含赛制、名称、arrival、expected、actual 和截至该行的完整 prefix。最短指固定序列首个失败前缀，不删除中间事件。反例故意把 repeat-stale 第 14 行预期改为 A，验证前 13 行通过且证据恰含 14 行，不含恢复及后续响应。

## 差异和限制

首轮夹具误把重放重建后的第三场记作第二场，并复用历史时间戳触发 replay。已修正第三场编号与合成时间段，保留重放拒绝断言。未发现基线模块与最终预期不符。与 103 连续压测分开，本卡只在内存注入清洗后的行，轮换模拟为 replaced 重置行。未测文件系统、真实日志、实机、视觉、UI、完整 Flow、推理、账号额度、性能和跨模块回归。无生产修改或发布依赖。
