# TASK-018 本地验证

在 actions 工作树、dev/task-018、基线 234b56d 上使用 Windows 11 26100 和 Python 3.13.3。仅用标准库及仓内 007、016，015 的局间结算不处理局内动作，未改动其接口。输入均为测试文件内手写四麻合成牌局，未读取真实牌局或发起云端请求。

## 复现和结果

在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\actions 运行以下命令。

~~~powershell
python -m unittest discover -s tests/TASK-018 -v
python -m unittest discover -s tests/TASK-007 -q
python -m unittest discover -s tests/TASK-015 -q
python -m unittest discover -s tests/TASK-016 -q
python scripts/manage.py check
git diff --check
git diff --cached --check
~~~

018 通过 18 项。007、015、016 依次通过 18、9、9 项。管理检查 OK 41 tasks 12 done，差异检查无输出。

| 验收点 | 预期及实际 |
|---|---|
| 鸣牌 | 上家 5m 可吃三种、碰两种、明杠一种及跳过，其他家不能吃。牌序置换一致，赤五消耗可区分。食替按三种配置限制 |
| 舍牌与立直 | 同牌手切和摸切分别绑定，赤五单列。1000 点和余 4 张允许，999 点或余 3 张禁止。已立直只摸切。007 完整校验接受原集合并拒绝删项 |
| 杠 | 暗杠保留赤牌，加杠保留原碰三张。立直后按配置检查摸入第四张及听牌集合。变听、四杠上限、海底禁止相应杠。抢加杠和国士抢暗杠单测通过 |
| 和牌与过水 | 多面听任一自舍即振听，含被鸣赤五。临时过水本人摸牌解除，立直过水持续，自摸不受振听限制。资格假拒绝和牌，未知拒绝认证 |
| 输入不足 | 历史、过水、手牌、立直状态、房规、剩余张数未知或按钮冲突、来牌过期时未认证完整集合 |

首次变听测试遗漏同时自摸，返回 win_unknown。修正夹具，断言只有摸切与自摸。扩展未知和牌场景时曾错误保留无合法响应的跳过，收紧条件后重新通过。

## 接入约定与限制

- 调用 src.mahjong.actions.enumerate_actions(state, window, rules, passed=..., eligible=...)。Result.actions 仅是候选。仅在同一决策调用 request.validate_complete(result.require_complete())，失败时检查 reasons 并停止。waits 和 river_furiten 只在他家响应阶段计算。
- ActionRules.profile 必须与 state.rule_profile 一致。测试配置采用严格食替、立直至少 1000 点且剩余至少 4 张、立直暗杠仅核对听牌不变。仅支持 off 或 waits，要求拆解也不变的房规应传 None，不能冒用 waits。未核实具体 Steam 房间参数。
- Window 由上游确认当前帧和决策归属。buttons 是完整、已展开成 v1 kind 的可用按钮集合，不含普通舍牌，未知传 None。响应需 pass，自摸阶段仅在确认可跳过特殊操作时带 pass。draw 含摸牌，after_call 以最后一组吃碰为准，discard 绑定来源与末张。抢杠窗口要求目标刚宣告的杠位于副露末尾、尚未补牌。仅凭 State 不能识别跨帧复用或已失效窗口。
- PassedWin 按手局实例保存，确认局首用 CLEAR，缺失用 UNKNOWN。上游按房规判定错过等待牌（含选择鸣牌、无役过水等），调用 decline(missed=..., riichi=...) 并保存返回值，不能把所有 pass 当过水。本人摸牌调用 own_draw，换局重置。与本人牌河导致的振听分开处理。
- eligible(state, window, action) 返回 True、False 或 None。由 019 适配器检查实际役和特殊和牌条件，形状与振听在 018 核对。测试注入确定值，未验证 019 真实计分、Steam 识别与按钮映射、真实时限。网页暂缓。

## 总控集成验证

固定房规下传入 eligible=scoring_eligibility(events)，从 src.mahjong.actions.eligibility 导入。由上游提供本轮已核验的 Events，未知传 None。振听由 018 独立判断。补测 019 有役荣和、临时振听、无役赤宝牌、未知信息、自摸计分及 017 舍牌索引。不代表 Steam 实战验证。
