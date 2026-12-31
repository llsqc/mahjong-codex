# TASK-047 离线理由核验

在 Windows 11 build 26100、Python 3.13.3、dev/task-047 基线 c5bfafa 上执行。只读使用 env 工作树解释器，使用标准库及仓库本地实现，无新增依赖。输入为 contracts/example.json 的合成变体及内存构造的 Replay 行。

在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\reasons 复现，047 目录包含独立 Offline 联测。

```powershell
$py = '../env/.venv/Scripts/python.exe'
foreach ($id in '047','024','042') {
    & $py -B -m unittest discover -s "tests/TASK-$id"
}
& $py scripts/manage.py check
git diff --check
git diff --cached --check
```

| 入口 | 预期与实际 | 最终结果 |
|---|---|---|
| 047 | 同动作牌效和防守可组合，跨家、错误数字、假现物和无依据比较不可透传。赤五保留身份，80 字可输入，81 字拒绝，组合过长回退完整短句。估计、缺失事件和伪造事实降级或拒绝 | 9/9，0.153 秒 |
| 024 | 保留单引用、他动作引用修复、收入原句、非法回复兜底 | 11/11，0.177 秒 |
| 042 | 调度、超时、取消、缓存、回调及指标回归 | 17/17，2.920 秒 |

首次 024 的 test_other_action_even_if_exact_quote 失败，错误引用时按 collect 顺序取到防守句，期望本动作牌效。恢复优先牌效后复测通过。初查外部 mahjong 包未安装，仓库使用 src.mahjong，未安装任何包。

联测使用真实 Offline、Scheduler、collect 和 verify，参考与推理均为模拟。同一合成 decision_id 贯穿动作、请求和交付。模拟推理与参考不同，最终保留推理动作，替换无依据的比较和三家现物说法，仅交付一次。虚拟时钟固定，akagi、local、cloud、validate 各 0 ms，起点到交付 125 ms。cloud 为模拟结果的来源标签，耗时不代表实机性能。

示例输出为「打出9m后向听数为0，改善牌中未见8张（含他家暗手等）。对座位1（已立直）现物（该家曾舍同种牌），可防该家荣和。」仅限所引座位，不外推牌山余量、全桌安全性或动作优劣。

回调重算所选舍牌的快照事实，额外开销未做实机测量。事件前缀不可见时不采纳仅凭立直后过牌成立的现物。和牌收入依赖可信本地计分事实，回调不复算事件役。未调用真实服务、云端或额度接口，未运行游戏及视觉、捕获、窗口相关验证。
