# TASK-100 双赛制网页回归

Windows NT 10.0.26100，Python 3.13.3，标准库和仓内模块，基线 70699c8。所有事件、响应、时间和 Answer 都在内存合成。东风战东场、半庄战南场各跑一遍。

在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\webcases 执行
```powershell
python -B -m unittest discover -s tests/TASK-100 -v
```
实跑 10 个测试方法全部通过。下表每行的预期均与实际一致。复现单项时在命令末尾加 `-k test_same_shape` 等方法名。失败输出的 fmt、kind、variant 等子项参数用于定位夹具，cases(fmt) 按动作名给出从开局到触发的最短独立序列及模拟响应。

| 方法 | 核验结果 |
|---|---|
| test_verified | 吃牌区分赤五与普通五两种消耗，碰和大明杠区分消耗数量，立直绑定赤五摸切，加杠荣和唯一役为抢杠。响应单次关联，模拟理由经 verify 替换为本动作的本地事实。 |
| test_missing | 0 原网页事件无窗口，1 按钮信息未知，2 缺目标按钮，抢杠另测 3 振听不明和 4 缺抢杠计分证据。后三类证据错误分别见 buttons、passed_unknown、win_unknown。全部无参考。 |
| test_invalid_reply | 消耗或牌色不符、到达单调截止时刻均拒绝。 |
| test_observed_pon_and_reach | 上家立直成立后本人碰，供托、点数、被鸣标记正确，鸣后手切赤五匹配。 |
| test_locked / test_rob | 本人立直后手切被拒；抢杠结束后迟到响应无效。 |
| test_same_shape | 100 毫秒摸普通五万，101 配对，摸切后轮转，300 再摸。提前到的 101 和迟到的 299 均无效，300 有效且仅一次。动作编号相同，决策编号更新，旧 Answer 被拒。 |
| test_early / test_unproven | 新响应 302 先到 0.25 秒可匹配。前次未配对、第二摸时间等于或早于上次配对上界均拒绝。 |
| test_unanswered_middle_draw | 连续三巡同牌摸切，第二次未配对，第三次不得沿用第一次的记录。 |

## 边界

Tracker 未提供特殊按钮证据。正例仅在测试中用显式预期牌面、按钮、振听状态与计分条件构造 Snapshot，调用 018 枚举、075 匹配、056 事实核验。缺证据时检查原始 Tracker 输出或枚举失败原因，并向 Matcher 传 None。没有把模拟响应当作按钮。验证止于可展示答案，未覆盖 Flow 调度、界面、真实输入或推理。未发现需跨模块修复的失败，无公共接口请求。