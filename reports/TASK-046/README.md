# TASK-046 离线副露与振听

Windows 11 10.0.26100，Python 3.13.3，基线 c5bfafa。仅项目现有 Python 模块及标准库，无新增依赖。工作树 .worktrees/melds，运行以下命令。

```powershell
python -B -m unittest discover -s tests/TASK-046 -v
python -B -m src.replay.simulation.melds
python scripts/manage.py check
git diff --check
git diff --cached --check
```

9 项测试通过，重复运行轨迹一致。入口输出逐行 JSON，11 个合成场景，23 个不同前缀编号，24 条检查（抢杠同一编号做两次资格对照）。16 条完整，7 条预期 no_decision，1 条预期不完整。无性能或模型成功率含义。

| 场景 | 预期及实测相符 |
|---|---|
| chi-3、chi-2 | 上家打 4m，可用普通五或赤五配 6m。选赤留普，禁止换打 4m、7m。对家同牌不可吃 |
| daiminkan、kakan | 对家赤五可碰或明杠，碰后不可换打五。加杠新增普通五，原碰含赤五，原供牌者 2 和 called_by=0 保留，组数仍为一 |
| ankan | 自摸赤五与三张普通五暗杠。三种杠后均摸补牌、追加指示牌，手牌 11 张。无碰加杠、虚构第四张普通五均被拒 |
| chankan | 嵌五万无役时不可荣。对家以外的座位 3 加赤五，确认抢杠后仅抢杠一番役，赤一，荣和后结束 |
| ordinary、kokushi | 普通嵌五万不可抢暗杠，国士缺一万可抢一万暗杠 |
| temporary、riichi | 过荣 2p 后他家打赤五筒仍禁荣。自己摸切后再遇 5p，临时振听解除，立直振听持续 |
| river | 自舍赤五筒导致同听口 2p 禁荣 |

## 证据边界与最小复现

真实调用 Replay、StrategyMemory、State、enumerate_actions、PassedWin、scoring_eligibility 和 score。只向枚举器提供当前前缀。对手摸牌投影为未知。合成开局与事件、规则参数、按钮、剩余牌数、过荣选择和 Events.kan_win 均由脚本提供。未替换计役函数。未进行真实房间资格判定、全局结算或推理调用。未启动服务、游戏、视觉或捕获验证。

- 在 chankan/1/12 将同一加杠窗口按默认 Events() 枚举，即使提供 ron、pass，仍返回 buttons 和 win_unknown，不能使用残余 pass。指定 kan_win=True 后才得到完整 ron、pass。确认抢杠时机仍需上游。
- 对过荣窗口调用 Replay.append(dict(type="pass", actor=0)) 得 unsupported_mjai。脚本在确认可荣后显式调用 PassedWin.decline，自摸触发 own_draw。没有从静默记录推定过荣。
- 将 chi(3).prefix 传给 TASK-044 snapshot 得 unsupported_event。TASK-032 的 update 只返回 Summary，本卡只读其私有 _state 并复制补齐规则、余牌及完整历史标记。建议总控后续提供公开只读快照。未模拟立直支付、抢杠后回滚或多家荣和。

以上接口边界由 test_interface_limits 和 test_rob_requires_verified_event 固定。首次测试因轨迹缺 complete、waits 两字段报错，补齐输出后全量复跑通过。
