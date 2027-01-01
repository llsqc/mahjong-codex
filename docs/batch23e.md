# 第 23 批第五阶段 · Akagi 只读练习桌

两条路线已停派，见[整合报告](../reports/batch23e/README.md)。以下记录原始授权与约定。

用户授权仅 integration-game 与 features 两条二级各自主拆一张卡、创建一名三级并组织验收。沿用 23d 派单流程，在本线 scratch/l3.json 登记。仅合成，不打开真实日志、实机、Steam、真实推理、账户或联网，不动 070/078/099、不发布。两卡均为非 UI，一级另行做独立交叉复验和便携装配。

## integration-game 602

在 WebFlow 新建纯事件处理器，复用 Guard / Tracker / Matcher，绝不调推理。MahjongCodex.WebFlow 下 public sealed class PracticeFlow(string format, IClock clock)，public void Feed(WebRow row)，public TableSnapshot? Snapshot，public MahjongCodex.Domain.Action? Suggestion（只返回当前合法、实时、未过期的 Akagi 参考，推进后即撤），public bool Active，public bool Completed，public int Hands，public IReadOnlyList<PracticePlay> Plays，均只读属性。public sealed record PracticePlay(int Hand, long Seq, string Played, bool Drawn, string? Suggested, bool? SuggestedDrawn)。每次本人 dahai 一条，Hand 按 start_kyoku 从 1 计数，Seq 为实际事件正序号，牌值 Tile.Code，Drawn 是摸切；无可信建议留双 null。仅新追加的 start_game 开始记，历史不提示不归档。合法 end_game 后保留完成结果供调用者立即消费。失同步撤销未完成，下一次可信开局可恢复。覆盖双赛制、旧建议、超时、重复同牌、终局与失同步。测试夹具可供一级复用。无需管文件或显示。

## features 403

在 Replay 新建独立只含本人舍牌及参考的练习复盘，不动旧档。MahjongCodex.Replay 下 public sealed record PracticeDiscard(int Hand, long Seq, string Played, bool Drawn, string? Suggested, bool? SuggestedDrawn)，public sealed record PracticeGame(string Format, int Hands, PracticeDiscard[] Plays)，public sealed record PracticeIndex(long Slot, string Format, int Hands, int Count)。public static class PracticeJournal，静态方法 long Save(string root, PracticeGame game)，IReadOnlyList<PracticeIndex> History(string root)，PracticeGame? Open(string root, long slot)。root 是可写根。独立子目录，倒序、严格限长和字段、完整性、原子追加、拒绝链接和坏槽隔离。Hand 1..Hands，Seq 正递增，允许跳局，牌值 Domain.Tile.Code，Suggested 与 SuggestedDrawn 同空或同有。仅允许 east_only/hanchan。一级只在成功 end_game 有本人舍牌时调用。测试合成跨进程、异常拒绝及历史隔离。
