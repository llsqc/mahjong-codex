# TASK-054 双赛制连续离线验证

基线 12aeef4，Windows 11 10.0.26100 AMD64，CPython 3.13.3，仓内代码与标准库。工作目录 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\endurance。以下命令均在此目录执行，解释器只读使用 env 工作树的虚拟环境。每次运行选择新的日志文件名，避免覆盖证据。

```powershell
$python = 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe'
& $python -B -m unittest discover -s tests/TASK-054 -v
& $python -B -m benchmarks.endurance reports/TASK-054/short.jsonl
& $python -B -m benchmarks.endurance.audit reports/TASK-054/short.jsonl --minimum 0
& $python -B -m benchmarks.endurance reports/TASK-054/repeat.jsonl --seconds 1800
& $python -B -m benchmarks.endurance.audit reports/TASK-054/repeat.jsonl
& $python -B -m benchmarks.endurance.audit reports/TASK-054/long.jsonl
```

## 测量方法

一个 Python 进程先预热一轮，随后反复调用 `benchmarks.soak.phase(1, index)`。每轮先东风再半庄，各一场，比赛编号按轮次和赛制区分。TASK-044 的合成事件经 Replay 和 snapshot 进入 Offline，每场独立控制器和线程池。参考与推理使用本地替身，决策时钟为模拟值。每局检查正常交付、主动取消、决策退役后迟到各一次。最后一种在下一局开局或末局关闭后放行回复。按场预先计入东风 5 局 × 3 巡、半庄 9 局 × 3 巡，未执行的检查保留在失败分母。预期取消须成功拦截迟到回复，不算建议成功。

正式时长按第一轮 begin_ns 至最后一轮 end_ns 的单调时钟差计算，含轮间日志处理，排除预热。以完整轮为边界，目标 0 秒只跑一轮，最长目标 7200 秒，最多 10000 个正式轮次。复用原有 10 秒推理等待和 30 秒预计算等待，未设外部强杀看门狗。异常按类型记录，计数不符、资源残留或出现过期输出均令该轮失败，随后停止，无重试。每轮刷写一行，普通中断附加异常类型，硬终止可能丢失当前轮。核验要求有完整结束记录，独立复算轮序、时间、两赛制计数与内存摘要。

## 范围

只读检查 DrawCache 私有条目与任务引用。线程采样使用 Python threading，峰值为决策期间采样最大值。内存取每轮两场关闭并主动 GC 后的进程 PrivateUsage，单位为字节，非 Windows 回退为 tracemalloc 的 Python 分配量。只描述趋势，固定样本和主动 GC 无法证明无泄漏。未测真实推理、云端与额度、游戏、视觉、捕获、窗口、悬浮窗或实际决策时限。

## 实测结果

2026-12-31，长测实际命令使用上文的 long.jsonl 作为输出名，复跑示例改用 repeat.jsonl。[逐轮证据](long.jsonl) 中只有运行元数据、计数、时间及资源采样。长测和独立核验均退出 0。预期正式阶段至少 1800 秒，无异常、计数偏差、过期输出及关闭后残留。

预热 1 轮 2 场，3.4190654 秒，失败 0/42。随后同一进程连续完成 458 轮，正式计时 1,800,495,168,000 纳秒（1800.495168 秒），相邻轮最大间隔 1.3178 毫秒。以下统计排除预热。

|赛制|场数|正常交付|主动取消|跨局迟到|关闭后迟到|非预期失败/计划|
|---|---:|---:|---:|---:|---:|---:|
|东风|458|2290|2290|1832|458|0/6870|
|半庄|458|4122|4122|3664|458|0/12366|
|合计|916|6412|6412|5496|916|0/19236|

指标记录 19236 条，正常成功 6412 条，预期取消 12824 条。12824 次模拟迟到回复均被拦截，过期或重复输出及指标过期展示为 0。预计算共填入 33892 条，命中 916 次。关闭后缓存条目、任务引用、额外存活线程均为 0。基线 1 个线程，决策时采样最高 4 个。预热末内存 20,389,888 字节，正式首样本与最高值均为 20,389,888，末样本与最低值均为 20,267,008，首尾差 −122,880 字节。

7 项单测通过，含模拟时钟边界、异常分母、日志脱敏、证据保护、中断、过期输出及上限。另跑短回归，预热 3.4141401 秒，正式 1 轮 3.2473988 秒，失败 0/42，短日志核验通过，long_passed 为 false。
