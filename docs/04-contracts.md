# 公共契约 v1

[合成样例](../contracts/example.json) 将请求和预期 answer 放在同一测试夹具。发送前只按白名单构建请求，禁止发送 answer。样例仅列两个候选，非真实完整牌局，不能作为实际动作枚举、模型准确率或牌谱证据。TASK-007 提供领域类型和结构校验，TASK-018 负责完整合法动作枚举。

| 类型 | 字段及约定 |
|---|---|
| Frame | seq 递增整数，captured_ms 单调毫秒，rect 物理像素左上宽高，dpi，pixels 内存 BGR 图像，valid。无效时无像素 |
| Observation | frame_seq、region、value、confidence、calibration_id。未知 null，不用空牌推测 |
| Event | match_id、hand_id、seq、actor、kind、payload。按玩家视角过滤，重复序号拒绝；暗手及未来结果不传递 |
| State | match_format 为 east_only、hanchan、unknown。round_wind 为 E/S/W/N，round_number 为 1–4，honba、sticks 非负。座位 0–3 按本局固定玩家顺序，self、dealer 指向索引，scores、discards、melds 数组长度 4。hand 含自己的摸牌，draw 是引用，不重复加牌。扩展字段含 riichi、remaining、rule_profile、history_complete |
| Tile | 1–9 加 m/p/s，0m/0p/0s 表赤五，1z–7z 依次东南西北白发中。数学计数合并赤五，动作保留赤牌身份 |
| Action | id 在本次决策内唯一。kind 为 discard/chi/pon/ankan/kakan/daiminkan/riichi/ron/tsumo/pass。按需带 tile、target、consumed、tsumogiri。立直绑定舍牌；副露绑定实际消耗牌，不能只返回牌名 |
| Facts | 按事实 ID 索引，标记精确值或估计、所属玩家和动作。样例只演示短文本。正式结构见下方 v1 细则 |
| Reference | decision_id、action_id、ranked，概率可选。首选必须合法，不得使用上个决策的缓存 |
| Request | schema_version、decision_id、mode、play_style、state、actions、facts、akagi。deadline_ms 本地调度专用，不发云端。mode 仅 deep，play_style 缺省 balanced |
| Answer | decision_id、action_id、fact_ids、reason。应用层另记 source、applied_style、fallback_reason、elapsed_ms。未知编号和动作拒绝；模型不得直接控制窗口 |

## 适配边界
帧源提供读帧与关闭；事件源提供重置和按序追加；Akagi 接收可见事件前缀、编号及合法动作；Codex 接收 Request 和本地取消信号。适配错误按 unavailable、unsupported、invalid、timeout、cancelled 分类。日志记录原因码而非敏感原文。

决策编号由比赛、手局实例和决策序号组成，连庄必须换手局实例。已终结或版本不符的回复全部作废。兼容新增字段可选，删除、更名、语义改变须由总控升级版本、样例和相关测试。

## 已验收的 v1 细则

采用 [领域对象规范](../contracts/domain-v1.md)。Akagi ranked 允许非空无重复子集，首项须是首选。不得仅据此排除其他合法动作。完整性校验必须使用独立的规则枚举。003 的固定样例探针仍校验该样例的全排序。
按 called_by 去重被鸣牌。加杠的 tile 为新增牌，consumed 为原碰三张，快照保留原提供者。事实字段含 text、precision、actor、action_id。回放的局界信息与领域动作事件分离，暂不向 Event 传入未定义类型。

## 005 到 010 的帧边界

采集层 src.capture.Frame 使用 NumPy uint8 BGR 数组，保留本地 reason。010 先检查 valid，无效时停止识别并清空缓存，不将空矩形或零 DPI 转为领域帧。若需跨层传递 src.domain.Frame，按字段名赋值并把有效帧转为连续 BGR bytes，禁止按位置互换两种对象。矩形为屏幕物理坐标，帧内裁切使用相对坐标。
