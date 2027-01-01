# 第26批 · 局间恢复与整场复盘

已完成离线验收，已停派。[验收记录](../reports/batch26/README.md)。下文为本批派单约定。

仅 integration-game、features（仅复盘存档）、qa。沿用第25批，每二级自主拆一张非界面卡，指派一名三级，独立复验并合入路线。指派后立刻写本路线 scratch/l326.json，格式 {"TASK-编号":"唯一代号"} 供一级绑定。仅合成数据和定向离线验证，禁止真实日志、实机、界面、游戏、Steam、网络、推理、冻结卡和推送。使用 ../../scratch/activate.ps1 及 ../../scratch/feed。勿削弱旧检查。第五轮为雀魂自带自动切牌，实际动作与 Akagi 建议不同不算漏配。

## integration-game 网页

负责 WebFlow/PracticeBoundary 的局间 start_game 后直接进入下一局或可信终局。保留严格全场及局内前缀。核对本人、场风局号、庄家、连庄/轮庄、本场、供托、分数连续性（含立直扣棒）。缺证或冲突须拒绝，尤其不可串场。接口仍为 Forward、Remember、Muted、Recoveries。新增 public bool BetweenHandsResume {get;}，仅本次 Forward 放行了重连后直接下一局 start_kyoku 时 true，其余调用 false。一级负责工具层早到响应暂存与补配，你不写缓存，确保局间插入的 bot_reaction 被隔离。合成正反例测试。尽早把可接受样例约定写入 scratch/contract26.md。

## features 复盘存档

仅 Replay 和对应测试。新增 public static long PracticeJournal.SaveRecovered(string root, Guid id, PracticeGame rebuilt)，从本地同 id 未完成检查点严格核对完整重建记录的前缀，按局序、座位、分数、实际动作及手牌证据拒绝不一致，支持最后一个未闭合机会。保留既有实机匹配和首显计时，后缀无首显，来源明确可读，建议新增 PracticeGame.LivePlays 和 LiveOperations 可空 int 边界，未闭合机会归重建。原子写成一份正式记录并回读验证，重复同 id 不能重存，成功才清理对应检查点，失败保留。旧版本兼容。一级负责同源证据、终局与自动触发。尽早反馈实际接口。

## qa 自动化

仅 qa/，双赛制小型独立合成生成器及反例自验。按物理行追加到空 inspector.jsonl，首局东一 0本场 0供托 25000各家，庄0，本人0。至少一条普通本人摸打含 bot_reaction，流局庄家未听牌四家均未听、零增减，end_kyoku，再发同座 start_game 后直接东二庄1、1本场、0供托、同分数，局首之前插入提前5-10ms的本人摸牌建议，紧接局首和他家摸打直至对应本人第一次摸牌，100ms内自动切牌（可与建议不同）。终局、丢行/换座/改分/重复补发/截断等。清单含预期，命令尽早告知。只验证输入，一级联测。可参考合成旧样本，不读实机数据。

## 一级整合

工具层限时早到缓存、同源检查点与完整回放自动合档、失败回退、分离实机和重建计时。以同一授权文件同一场次为界，不扫描真实目录。保持旧流程并联测便携包。不启动第六轮。
