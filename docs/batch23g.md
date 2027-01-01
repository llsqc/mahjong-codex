# 第 23 批第六阶段 · 练习桌稳定性与复盘增强

本阶段已停派。见[验收结果](../reports/batch23g/README.md)。以下记录原始约定。

仅 integration-game、features，沿用 23e 流程，各二级自主拆一张卡、派一名三级、本线复验合入。scratch/l3.json 记录本次唯一代号供一级绑定。两卡无界面，一级独立装配与交叉复核。只用合成数据，不读真实日志或存档，不启动 Akagi、游戏、Steam、网络或任何推理，不动冻结卡，不发布。

## integration-game 603

WebFlow 的 PracticeFlow 保持旧 Plays 行为及既有测试（实时过期不显示、旧接口依旧为空），新增同序 public IReadOnlyList<PracticeEvidence> Evidence 属性。MahjongCodex.WebFlow 下 public sealed record PracticeEvidence(string Kind, string? Suggested, bool? SuggestedDrawn, int? MatchMs, bool Expired, int? DisplayMs, int ThinkMs)。Kind 为 normal、riichi（本人 reach 宣言后的舍牌）、locked（本人 reach_accepted 后的舍牌），跨局重置。自摸或吃碰至舍牌跟踪唯一当巡。使用注入单调时钟，ThinkMs 从触发到舍牌，MatchMs 首次合法参考绑定相对触发时间。仅在有效期内成功绑定的舍牌参考可保留至同巡舍牌，过期只撤实时，绝不追认迟到。Expired 仅指已绑定参考在出牌时过期。支持本人 reach 夹在触发与舍牌中，绝不跨巡、跨局或在失同步后保留。无可信匹配时建议和时延均 null，Expired=false。新增 public void MarkDisplayed()，仅当 UI 在有效期内实际输出当前舍牌建议后由一级调用一次，首显毫秒数 DisplayMs，未调用则 null。MatchMs/DisplayMs 在 0..4999，ThinkMs 在 0..7200000，超范围保守处理。写独立回归，不改历史测试。无需处理重放或结算。

## features 404

Replay PracticeJournal 兼容 v1，旧构造与测试保留。MahjongCodex.Replay 下 public sealed record PracticeDetail(string Kind, int? MatchMs, bool Expired, int? DisplayMs, int ThinkMs, string[] Tiles, string? Draw, string[] Dora)，public sealed record PracticeRound(string Wind, int Number, int Honba, int[] Scores, int[]? EndScores, string Result)。PracticeGame 增加可选 init 属性 PracticeDetail[]? Details、PracticeRound[]? Rounds、int Self、int Recoveries。旧档 Details/Rounds=null。两数组齐备才写 v2，长度与 Plays、Hands 对齐。原 PracticeDiscard 的 Suggested 与 SuggestedDrawn 保存含过期在内可信匹配。Kind 允许 normal/riichi/locked，时序约束如上；无显示可为空。Tiles 为舍牌前本人手牌含摸牌（2..14 张，允许缺失时空数组），Draw 可空，Dora 为指示牌 0..5 张。Wind 为 E/S/W/N，Number 1..4，Honba 非负。四座开局与可空结束分数，Result 仅 win/deal_in/other/draw/unknown。Self 0..3，Recoveries 非负。旧档、新档同目录安全读写、损坏隔离，拒绝非法数据。合成测试。

## 一级整合

负责相同历史前缀重放隔离与恢复、限定练习模式的吃碰后合法动作、局面快照与结算、显示回执、分项统计、便携包及最终合成验收。禁止降低实时过期、合法性和来源保护。
