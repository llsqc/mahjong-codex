# Akagi 网页协同可行性调查

用户选 C，优先验证网页版，Steam 视觉并行保留。只调查 3.10.0，作者标签对应提交 b6cc2134527106c0f7f78dcbb095a7783004a89d。源码与本机既有文件结构相符，未验证二进制逐字节一致性。未启动新牌局、修改 Akagi、调用真实模型或读取敏感目录。

## 入口选择

| 路径 | 方向与限制 |
|---|---|
| logs/会话/inspector.jsonl | 首选。普通诊断文件，逐条写入 JSON 再写换行。mjai_event.event 与 bot_reaction 的 trigger、actor_id、action、reaction_ms、可选 meta 同文件。写入失败可被忽略，无完整性或时效保证。 |
| logs/会话/majsoul/*.mjai.jsonl | 牌局事件，可校对事件流，不能单独取得 bot 建议。 |
| history | EndGame 时归档。中途断开可能不落盘，适合赛后回放。 |
| Tauri IPC | mjai-event、bot-response 面向 Akagi 自身前端。未发现供独立 EXE 直接订阅两者的公开网络 API。 |
| 外部 MJAI bot | 子进程收事件、返回动作。用于替换活动引擎，不能当作内置 AI 建议的旁路订阅。 |

## 本机只读核对

逐行只解析普通会话文件中以 mjai_event、bot_reaction 为首字段 kind 值的记录。7 个文件中 5 个有响应，合计 12,282 个事件、2,131 个响应。其中 1,405 个舍牌、627 个 none、其余 99 个含立直、和牌、鸣杠等。1,870 个有 meta.show，未验证候选概率或解释语义。另有 24 个雀魂事件日志。均为历史统计，不推断当前桌、匹配率或模型质量。

同文件逐个响应比较 trigger 与前一条 MJAI 事件的完整对象。1,984 个相等，147 个不同，其中 81 个与后一条相等，剩余 66 个与相邻两条均不同。相等亦可能是重复牌面。不可按最近行、时间戳或固定偏移绑定。reaction_ms 只反映引擎局部计时，不能代表出牌总延迟。

## 接入前的验证顺序

1. 先用合成 JSONL 离线测试半行、乱序、重连、轮换、缺行、重复摸切及立直后的动作。只读指定会话普通文件，跳过无关记录，不接触 sensitive、网络帧或浏览器资料，不保存原始行。
2. 从已确认的四人开局重建本人可见前缀，隐藏身份、他家暗牌及未知字段。按会话、局、座位、事件序号、合法窗口和触发事件唯一匹配。允许短时等待先到的建议。实际动作以事件为准，none 不当作舍牌。跨巡或截止立即作废，无法唯一关联则丢弃。状态完整才可交给本地 worker 重新计算，否则停止建议并等待同步。
3. 在用户选定的 Akagi 网页练习桌只读观察，分别记录文件追加可见性、动作一致性、丢失和迟到。验证东风战、半庄战，保持手动操作。真实 Codex 联测及账号、额度查询继续封存。该入口只对应 Akagi 观察的牌局，不与独立 Steam 牌局混用。

## 上游依据

- [日志目录与插件说明](https://github.com/shinkuan/Akagi/blob/v3.10.0/README.md#logs--diagnostics)
- [逐条追加实现](https://github.com/shinkuan/Akagi/blob/v3.10.0/src/inspector/mod.rs#L77-L122)及[记录格式](https://github.com/shinkuan/Akagi/blob/v3.10.0/src/schema/inspector.rs#L200-L207)
- [建议写入点](https://github.com/shinkuan/Akagi/blob/v3.10.0/src/bot/manager.rs#L375-L393)、[前端转发](https://github.com/shinkuan/Akagi/blob/v3.10.0/src/ipc/mod.rs#L64-L69)及[归档实现](https://github.com/shinkuan/Akagi/blob/v3.10.0/src/history/recorder.rs)
