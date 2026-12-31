# TASK-078 网页链路离线验收

基线 5d1c9de，Windows 11 10.0.26100 AMD64，Python 3.13.3，标准库及项目本地模块。工作树 webcheck。仅本卡测试目录下临时合成 logs/synthetic/inspector.jsonl，结束清理。CountingTail 只在 073 Tail 返回后计数，原行照传。076 Guard、074 Tracker、075 Matcher、077 Flow 和 072 Session 均为实体。仅使用 MockCodex，虚拟单调时间控制边界，异步完成等待上限 3 秒。

```powershell
python -m unittest discover -s tests/TASK-078 -v
python -m unittest discover -s tests/TASK-078 -v -k resync_after_bad_draw
python -m unittest discover -s tests/TASK-078 -v -k no_replay_after_tracker_error
```

总控同步主线 77b14e5 后复测 14/14 通过，未更改或跳过原断言。初次为 12/14，复现及修复证据见下。073–077 同步回归 77 项通过，其中 076 新增两项。实机另计。

| 合成场景 | 预期与实测 |
|---|---|
| 东风东一、半庄南一，座位 0 摸 5m，参考摸切，重复响应，实际摸切 | 各 1 个复盘窗口、1 次模拟请求、1 次展示，参考与实际动作一致。参考与展示同一决策编号。虚拟耗时各 250 ms，cloud 是模拟返回的来源标签。请求及复盘无隐私哨兵。 |
| 历史开局，响应提前 200 ms，分段追加触发 | 完整换行后展示一次 |
| 历史含旧半行、提前 500 ms、迟到 3500 ms、缺失、错触发、none、错序、跨巡、重复摸切、和牌或立直或九种九牌不确定 | 未展示，未调用模拟客户端 |
| 同批响应后实际舍牌、等待中关闭 | 无展示，关闭可重入，关闭后 Tail 和 Flow 不产出 |
| 替换文件、失读重连 | 旧窗口取消，历史和旧响应不触发，新巡摸赤五筒恢复一次请求和展示 |
| 单独损坏行后同字节重放 | 仅首次提交和展示 |
| Tracker 报错后直接新开局或再损坏重放 | 初次两项失败，修复后均通过 |

## 076 与 077 恢复问题（初次复现，现已修复）

1. test_resync_after_bad_draw。追加 start_game(id=0)、start_kyoku(oya=0)、tsumo(actor=2)。首摸错序后立即追加新时间戳的 start_game、start_kyoku、本人摸牌和匹配响应。应建第二个 Session 并展示一次。实际只有 1 份复盘，第二个开局被丢弃。
2. test_no_replay_after_tracker_error。先追加开局、本人摸牌和匹配响应并等首次展示。本人尚未打牌时追加 actor=2 摸牌。随后追加一行 bad 和首次四行的原始合成字节。应新增展示 0、累计请求 1，实际新增展示 1、累计请求 2。对照 test_replayed_prefix_after_damage 仅少错序摸牌，无重复。

Flow.poll 在处理行发生 ValueError 后调用 Guard.reset，清空序号和已见摘要。第一例同代 seq=4 被当成缺口，第二例跨代重放失去去重依据。建议 Guard 提供保留水位、时钟和摘要的失同步方法，切换到等待可信开局并更新内部代次。Flow 在下游报错时撤销在途并调用该方法。完整 reset 仅用于全新流或关闭。请总控修复并复跑，078 未改共享模块。

77b14e5 将下游出错时的全量 reset 改为 desync，取消在途窗口并等待可信开局，保留同一输入流的时间、序号与去重摘要。新开局恢复一次展示，重放后新增零次展示。未验证改写时间戳的重放。

## 练习桌核对方法

等上述回归全部通过，由总控通知用户。用户明确就绪、确认四人网页练习桌并指定本次会话后，才可在交互终端手动执行对应赛制的一条命令。建议在开局前接入已创建的普通文件。仅在隐藏提示中输入用户指定的本地绝对路径，末尾须为 logs/会话/inspector.jsonl。不枚举目录，不输入账号信息。

```powershell
python -m src.web.integration --practice-ready --format east_only --seconds 120
python -m src.web.integration --practice-ready --format hanchan --seconds 120
```

每次只观察指定文件，轮询间隔约 50 ms，Ctrl+C 或限时结束，遇 reset 停止并返回非零。用户自行操作。只输出汇总，不展示牌或建议，不保存原始行。仅检查过 --help 和合成汇总，未执行实机入口。

- mjai_event、bot_reaction 为新增清洗行数，history 单列。按相同观察区间人工计本人摸牌，与 own_draw_rows 比较。重复、失读、解析过滤、边界半行都会影响差值。无独立计数时漏读未知。
- mean_ms、max_ms 使用本机读取后墙钟减 ts_ms，包含上游写入、轮询和解析，负值计 clock_skew。须确认同一毫秒时基，无法分离文件写入耗时。
- windows、matched、cancelled 统计复盘窗口、有效参考与取消，compared、agreed 统计可比玩家动作及与参考一致数。mock_requests、mock_shown 只反映模拟推理。未匹配不能直接判为漏读。跨局同形迟到建议缺唯一来源编号，仍有歧义。
- 未启动 Akagi、读取真实日志、访问账号或额度、调用真实推理、操作游戏或抓窗，未接 MahjongCopilot。

## 首次真实日志只读观察

使用此次用户打开的 Akagi 普通日志，按 east_only 配置，用户实际房间赛制待确认。调用 assemble 与 summary，观察 300 秒，每 50 ms 轮询，仅模拟客户端。不留存原始行。未启动真实 Codex 或查询账号及额度。

- 新增事件 149，响应 29，合计 178 条，读取墙钟减记录时间戳均值 25.6 ms、最大 51 ms，不是端到端推理耗时。无源重置。
- 本人摸牌行 17，窗口 16，有效参考 12，取消 4，模拟请求和返回各 12。可对照本人动作 12，和参考相同 11，不代表建议质量。没有独立人工计数，漏读率未知。
- 只读交叉核对有 11 条 none，1 次本人摸牌未产生快照，16 个可决策摸牌中有 4 次同局重复牌种，与 Matcher 对重复触发保守拒绝及取消计数一致。未逐条证明因果。后续须用合成数据验证区分新摸同牌与旧响应，不能直接移除防重保护。
- 等待赛制确认及另一赛制核对。未验证悬浮窗或实际游戏截止，保持 BLOCKED。
