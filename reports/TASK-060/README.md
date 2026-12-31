# TASK-060 调度器离线验证

在 Windows x64、CPython 3.13.3 下使用标准库与 212af43 工作树中的模块，未安装依赖。仅使用 benchmarks.quality 的合成快照和 benchmarks.offline.latency 的合成摸牌前缀，参考和客户端均为模拟。测试中的 cloud 表示调度器来源枚举。

## 复现

```powershell
Set-Location -LiteralPath 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\strategy'
$py = 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe'
& $py -B -X utf8 -m unittest discover -s tests/TASK-060 -v
foreach ($n in '023','042','045','055','056') {
    & $py -B -X utf8 -m unittest discover -s "tests/TASK-$n" -q
    if ($LASTEXITCODE) { exit 1 }
}
& $py -B scripts/manage.py check
git diff --check
git diff --cached --check
```

## 预期和实测

060 共 6 项通过。023、042、045、055、056 分别通过 24、17、6、8、8 项，合计 69 项通过。

- 捕获请求与交付编号一致，v1 往返和独立枚举校验通过。相同输入重复启动只发送一次，离线同编号改目标会被拒绝。
- 东风东四和半庄南四，落后 2000 点时，1300 点直击升至第一，非直击仍第二。实际条件结算为 exact，另一付款人的假设为 estimate。首轮误将相同预期用于半庄东四，断言失败。核对该例只落后 1000 点，两种路径均升至第一并进局，修正测试后通过。
- 领先 1000 点时立直后同分，调换同分优先顺序后暂计从第一变第二。现物事实保留对手座位，放铳金额示例保留估计标记。
- 无目标、目标无效、无规则、同分顺序缺失、赛制或分数未知时仅保留基础事实。缺计分事件时沿用 055 的未知结算估计，不能凭此通过荣和理由核验。
- 模拟返回过牌可与首选荣和不同。引用终局事实或估计均按原核验逻辑回到可核验的 special 或 score，非法动作走兜底。本地解释未进入请求。
- 冷算与预计算命中请求相等，逐项匹配当前目标的 055 比较。发送前取消零请求，线程测试在发送后取消，迟到回复计一次且无动作交付。

## 接入与限制

Scheduler.start 和 Offline.start 用关键字 goal（争一、保二、避四）及 match_rules 启用，荣和另需同轮 scoring_events。调用方负责同步前缀、状态、规则和计分事件。局程已知时允许常规局对照，不能把半庄东四当作预定末局。只复用基础缓存，比较在 local 阶段重算。可在本轮 facts 完成后读取 ticket.strategy 只读映射，按动作 ID 索引，不作为最终理由或选牌指令。

沿用 055 单家荣和范围。未测真实服务、额度、游戏、视觉、捕获、窗口或悬浮窗。合成时钟和线程同步测试不衡量真实延迟或策略胜率。
