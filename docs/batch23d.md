# 第 23 批第四阶段 · 离线复盘与可靠性

第四阶段已停派，见[最终复验报告](../reports/batch23d/README.md)。以下为实施时的约定。

仅本地 features、qa 两条路线，各自拆一张最小卡并创建一名三级，按管理手册独立复核和合并。沿用之前派单流程，登记在本线 scratch/l3.json，一级绑定。只用冻结合成牌谱，禁止真实数据、实机、联网、联合推理、账号、070 账本及发布。不动 WPF，不解锁历史 WAIT 卡。一级负责跨线装配、离线工具与最终复验。

- features 从 402 起。在 Replay 的 MatchJournal 增加 public static IReadOnlyList<JournalItem> History(string root, Func<string,string,int,IReadOnlyList<long>,IReadOnlyList<int>,bool> validate, string? format = null) 及 public static string? Open(string root, long slot, Func<string,string,int,IReadOnlyList<long>,IReadOnlyList<int>,bool> validate)。同命名空间 public sealed record JournalItem(long Slot, string MatchId, string Format)。按原槽号倒序、按赛制筛选，单条坏记录隔离、不可替代指定记录，保留 Load 不回退。加可移植单条 byte[] Export(string root,long slot,同型 validate) 和 string Import(string root,byte[] data,同型 validate)，仅验证通过才追加并返回 matchId，限制大小、严格版本化和完整性校验。四方法均为 MatchJournal 公共静态方法。自测损坏、重开、拒绝、老版本兼容。无 UI，路线验收，一级组织独立 QA 复验。
- qa 从 702 起。以 TASK-700 为基础做独立自动化，复用已有工具，覆盖跨进程保存重开、损坏与中断、重复缺失乱序事件、逐巡一致性。针对上述新增 API 用反射或待一级合入后验候选。基线与自测即可先验工具，报告区分最终包。不要写生产代码。
- 一级基于已校验的牌谱和记录提供历史筛选、重开、逐巡对照与差异汇总以及导入导出。中断按丢弃未完成场、显式打开历史有效场恢复，不推算缺失动作。
