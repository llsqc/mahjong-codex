# TASK-017 进张与可见余量验证

Windows 11 10.0.26100，Python 3.13.3 标准库，基线 234b56d。在 .worktrees/ukeire 根目录执行。输入为测试内手工构造的四人日麻 v1 快照和动作，实际调用 TASK-007 与 TASK-016。

| 复现命令 | 实测 |
| --- | --- |
| python -m unittest discover -s tests/TASK-017 -v | 12 通过 |
| python -m unittest discover -s tests/TASK-016 | 9 通过 |
| python -m unittest discover -s tests/TASK-007 | 18 通过 |

## 预期与实测

以下断言均通过。

- 123456m 345p 67s 白白 摸 9m，13 种舍牌均有结果，打 9m 后零向听，5s 和 8s 各四枚。打 6s 后一向听，6s 仍只剩三枚。手牌和候选逆序不影响按 ID 查询。
- 吃赤五索和碰八索的被鸣记录各跳过一次，另有一枚普通五索在河中，余量分别为二和一。暗杠、加杠、大明杠各见四枚，合计含手牌可见 23 枚。
- 手牌一个未知位和未知指示牌只计 12 枚已知牌。未知手牌拒算向听和进张。两面全见时仍零向听，进张列表为空。remaining 为零的另一快照仍有五枚未见。
- 国士十三面各三枚，七对单骑赤五筒归到五筒余三枚。另测不同自家座位、不完整历史、重复动作编号、摸切与手切、立直和错误阶段。

## 使用边界

src.mahjong.ukeire.for_discards(state, legal_actions) 接收规则层已筛选动作，按 ID 返回舍牌与立直的 Ukeire。相同基础牌复用结果。from_state(state) 处理等效 13 张。shanten 保留三形，improvements 只含最低向听降低且余量为正的基础牌与枚数，total_unseen 为其合计。visible_counts 和 unseen_counts 均返回 34 项，v1 State 已校验每种至多四张。

未见数按已知可见牌计算，可能包含他家暗手、王牌和缺失记录，不能推断实际牌山分布或摸牌概率。未接入 TASK-018、真实 Steam 牌局或云端，未覆盖振听、役、规则合法性及全牌空间穷举。网页版暂缓。
