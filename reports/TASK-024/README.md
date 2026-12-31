# TASK-024 离线核验报告

基线 1d1ea44，Windows 11 26100，Python 3.13.3。只读复用 env 解释器，使用标准库及本项目代码。工作目录 `D:\tools\MahjongCopilot\MahjongCodex\.worktrees\verifier`。

```powershell
& '..\env\.venv\Scripts\python.exe' -B -m unittest discover -s tests/TASK-024 -v
python -B scripts/manage.py check
git diff --check
```

11 项通过，其中 6 项经过真实 Scheduler.start、poll、规则枚举和回调，5 项直接验证领域对象。输入为自造东风战起手和 contracts/example.json 的结构变体。Akagi 和 DecisionClient 两端均模拟，无证据用例另将 collect 置空。每项独立创建调度器，合成编号 synthetic/1/1，虚拟时钟固定在起点后 250 ms，akagi、local、cloud、validate 的起止均为 250 ms，不能用于性能判断。每轮仅消费一次，cloud 是调度结果标签。

| 模拟输入 | 预期 | 实测 |
|---|---|---|
| 打赤五万，对座位 1 声称现物 | 仅显示该对手事实 | 对座位1（未立直）未确认现物 |
| 比九万多进张 99 张 | 去除差值 | 向听数为1，改善牌中未见12张（含他家暗手等） |
| 落后上家８０００点 | 不给出点差 | 同上 |
| 逐字引用九万未见15张 | 换成赤五万引用和原文 | 未见12张，动作仍为赤五万 |
| 原样引用对应防守事实 | 原样通过 | 同一 Answer 对象 |
| 无本地事实且声称现物 | 拒绝并兜底 | answer 为空，fallback / invalid，参考动作九万 |

前五项保持编号和动作。直接测试覆盖旧短句、混合与空引用、缺失编号、过期轮次、非法动作、错误归属、估计、过长事实及把收入说成点差（合成金额，仅测语义）。首次测试直接读取后台 Future.result() 遇到 ValueError(decision)，因为回调拒绝后调度器会验证空答案。改为等待后由 poll 消费异常，确认正常兜底。

仅信任当前 collect 的本地精确事实，不验证上游事实生成的真实性。自由改写和比较句均收缩到一条原文。无对应证据的鸣牌、跳过等会拒绝。未测真实服务、额度、游戏、视觉或捕获。
