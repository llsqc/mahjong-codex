# TASK-020 基础防守事实验证

在 Windows NT 10.0.26100、CPython 3.13.3 AMD64、dev/task-020 基线 234b56d 上运行。仅使用标准库和仓内 TASK-007 v1。输入取自 contracts/example.json 和手写合成快照、可见事件，预期直接写入断言。工作目录为 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\defense。

| 复现命令 | 预期 | 实测 |
| --- | --- | --- |
| python -m unittest discover -s tests/TASK-020 -v | 下述防守断言全部通过 | 11 项通过 |
| python -m unittest discover -s tests/TASK-007 | 原领域契约无回归 | 18 项通过 |
| python scripts/manage.py check | 任务图和契约通过 | OK 41 tasks 12 done |
| git diff --check | 无空白错误 | 通过 |

## 合成结果

- 同一候选 0m 或 5m 对曾舍 5m 的座位 1 成立，对座位 2 未确认。两种实体动作保留不同牌码，同种可见均为 3。六条 Fact 经 Request 本地 JSON 往返一致。
- 4m 的筋和 3m 四枚可见均未使 1m 成为现物。暗杠只贡献可见牌。被吃的赤五只计一次，归原舍牌者。缺河时加杠按原碰来源确认同种牌，未补造赤牌身份。
- 座位 1 和 2 先后立直，后者宣言牌 0s 通过后仅加入前者的通过集合。随后 4z 未结束响应时不加入，单次 pass 也不加入，后续摸牌或匹配的碰使两家均确认。
- 历史或立直状态未知时仅用可证明信息。越序、私有摸牌、错河、立直冲突、鸣牌不符、重复动作编号和无对应实体的舍牌均拒绝。

## 接入与限制

从 src.mahjong.defense 导入 opponents(state, events=())、visible_counts(state)、defense_facts(state, actions, events=())。后者返回按 defense.座位.动作编号 索引的 Fact，接入 Request 字典时逐值调用 to_dict()。可见数量只含已知实体，已含我方手牌。genbutsu 返回 False 表示证据不足。结论只针对该家荣和。

调用方须确保事件对应同一局同一快照，State 没有局 ID。立直后通过牌要求 history_complete 为真、明确立直标志及匹配牌河的事件前缀。缺前缀时不从牌河长度猜时序。完整规则合法性由上游负责。未测 Steam 实局、识别及端到端时延，未接网页、未调用云端。
