# 第十五批网页协同公共接口

按 [调研](11-akagi-web.md) 实现 Python 3.10+ 标准库模块。src/web 为命名空间包，不创建公共 __init__.py。各卡只写各自子包，直接从子包导出下述对象。全批仅合成临时文件及模拟推理，不连接客户端，不读真实日志。禁止原始行、路径、身份和 meta 进入诊断、复盘或云请求。示例中的时间为秒，ts_ms 除外。

## 输入输出约定

同一输入流发生下游异常时，Flow 撤销在途窗口并调用 Guard.desync()，等待可信开局，保留已读序号、时间与去重摘要。Guard.reset() 仅用于全新输入流或关闭。

- 073 src.web.tail.Tail(path)，poll(*, now) 返回按文件顺序排列的 list[dict]，close() 释放。普通会话 inspector.jsonl，打开时已有完整行仅供重建，跨初始末尾的旧半行也属历史。忽略非目标种类。仅合成目录测试。
- 所有行统一为 dict(kind, epoch, seq, seen, live, data)。epoch 从 1 开始，seq 在同代从 1 连续递增，seen 为本机单调读入秒数，live 为是否新增。kind 为 mjai_event、bot_reaction、reset。data 为按字段白名单清洗的原格式字典，含 kind、ts_ms 和 event，或 kind、ts_ms、actor_id、trigger、action、可选 reaction_ms。trigger 和 action 均为 MJAI 字典。四人 start_game.id 只保留座位 0–3，移除 names 等标识。reset 的 data 仅有 reason 短码，失读、损坏或换源时新代首条发 reset，严禁跨代拼行。禁止输出他家暗牌。
- 076 src.web.guard.Guard()，feed(row, *, now) 返回 dict(op, allow, reason)。op 为 reset 清空全部在途状态、drop 忽略、apply 有序推进。allow 为布尔，仅实时、同步且可用于建议时为真。reset 后等可信 start_game 重建。历史仅恢复状态，时间戳不替代单调截止。Guard.reset() 清空。合法性与建议绑定归 074/075。
- 074 src.web.state.Tracker(match_id, match_format)，仅 feed(row) 接收有序 mjai_event。返回 dict(prefix, snapshot, legal)，分别为 src.replay.Prefix、072 Snapshot、018 Result，各项不可用填 None。开局前置和结束可无前缀，非决策事件不提供 snapshot 和 legal，失同步抛 ValueError。赛制由调用方明确给 east_only 或 hanchan。不得依赖手动输入凭空补足状态。
- 075 src.web.match.Matcher()，feed(row, *, turn, now) 接收每条有序事件或响应，返回 src.domain.Reference 或 None。turn 是当前决策的 dict(prefix, snapshot, legal, deadline)，在触发事件传入并延续至响应，非决策且没有有效窗口时传 None。先到响应可短暂等待触发事件，单个窗口取消调用 cancel() 清空待匹配内容，保留本局已核实的摸牌记录。换局或换源调用 reset()。重复本人摸牌须确认前一次同牌已匹配、其后本人已舍牌、决策编号更新且新摸牌时间戳晚于前次配对。重复摸牌的响应时间戳不能早于当前摸牌。只在唯一匹配时单次返回。无匹配不自行调用模型。
- 077 src.web.flow.Flow(*, tail, guard, tracker_factory, matcher, client, match_format, clock)，poll() 返回本轮新展示结果列表，close() 关闭。tracker_factory(match_id, match_format) 逐局组新建。仅通过依赖注入使用上述四路，本卡自建同接口测试替身，不导入同批代码。每事件同步推进 072，失同步取消并等待可信开局。过期、历史、未同步不得请求或展示。参考等待有界，含等待总时限不超过 5 秒，不阻塞下一轮输入。只用模拟客户端，禁止真实启动 Codex。077 交接写明 078 装配示例。
- 078 在五路合入后统一验收。出现契约缺口交总控处理，禁止直接改公共文件。网页路线不依赖 011–014 或 070，Steam 路线不依赖网页。两端建议不得混用。
