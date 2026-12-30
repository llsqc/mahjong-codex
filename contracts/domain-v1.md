# v1 领域对象使用说明

沿用 [公共契约](../docs/04-contracts.md) 与原样例。下列细化约定供总控审核。模块为 `src.domain`，仅依赖 Python 标准库。

```python
import json
from pathlib import Path
from src.domain import Answer, Request

fixture = json.loads(Path("contracts/example.json").read_text(encoding="utf8"))
request = Request.from_fixture(fixture)
answer = Answer(fixture["answer"])
request.validate_answer(answer)
assert Request.from_json(request.to_json()) == request
```

除 Tile、Frame 外，各对象从字典构造，支持 from_json、to_json 和 to_dict。嵌套值冻结，读取字段用属性，可选字段缺省时用 getattr。拒绝未知字段、重复 JSON 键和非法数值，校验错误抛 ValueError。Frame 仅供本地使用，像素为连续 BGR bytes，无效帧 pixels 必须为 None。Observation.region 使用区域名，value 可为 null。

## 快照

- Tile("0m").base 为 "5m"。按花色合并赤五后每种至多四张，未指定规则时不预设赤牌配额。hand 含 draw，暗手长度加每组副露或暗杠三张，合计 13 或 14。draw 非空须精确匹配手中牌。手牌未知位置保留 null，无法确定长度时保留在 Observation。
- match_format 未知用 unknown，场风、局次、供托、本场、庄家及各家分数可为 null。remaining 为 0–70 或 null，riichi 为四个布尔值或未知值，history_complete 为布尔值，rule_profile 为规则名。扩展字段允许省略或 null。未知赛制不推断末局。
- discards 每家按时间排列，条目为牌码或含 tile、可选 tsumogiri 和 called_by 的对象。被鸣条目用 called_by 指向鸣牌座位，计数时只算副露。history_complete 为真时要求被鸣记录与明副露对应。melds 条目沿用下列动作形状去掉 id，明杠升级后的 kakan 另带原碰来源 target。
- 事件封套按公共契约，match_id、hand_id 为非空字符串。当前支持 draw（payload 仅 tile，未知为 null）及下述动作（payload 去掉 id、kind）。传给下游前用 event_prefix(events, self_seat) 校验单局连续序号和对手摸牌遮蔽。首序号可非零，不能据此推断历史完整。局开始、结束等事件载荷尚待统一，未知事件拒绝。

## 动作和参考

- discard、riichi 绑定 tile 和布尔 tsumogiri，同牌手切需扣除摸牌后仍存在。chi、pon、daiminkan 带 target、tile 和实际 consumed，依次消耗 2、2、3 张，来牌须为目标牌河最后一张未被鸣走的牌。ankan 仅带 consumed 四张。kakan 以 tile 表新增牌、consumed 表原碰三张。ron、tsumo 带 target，可带 tile。pass 无参数。
- TASK-004 的签名用 match_signature(signature, legal_actions) 在可信 Action 列表中唯一匹配。保留赤牌，忽略 consumed 顺序。缺少摸切标志的立直签名只能唯一匹配，不补造 ID。和牌上下文、振听、过水、抢杠及实际规则合法性由事件和规则层核实。
- Request 默认只验证候选。validate_complete(legal_actions) 要求调用方独立提供同一快照的完整 Action 列表，按 ID 和实际动作逐一核对。严禁将请求自己的候选或模型前三名作为可信来源。此校验结果不写入 JSON。ranked 是首项等于 action_id 的非空无重复子集，允许并列分数，保持上游顺序。若要求全排序，另传 require_full_ranking=True。可选 probabilities 按已排序 ID 索引，总和不超过 1，不将 logits 或合并动作得分冒充概率。
- facts 按 ID 索引，每项包含 text、precision（exact 或 estimate）、actor（座位或 null）、action_id（已知动作或 null）。兼容旧短文本，不推定精度。Request.from_fixture 仅移除 answer、deadline_ms，再按白名单构造。play_style 缺省或未知字符串回到 balanced，另支持 safe、high_value。
- Answer 仅接受四个约定字段，reason 非空且至多 80 字符。必须调用 request.validate_answer(answer) 核对编号。时限、版本、事实语义和动作执行时机由调度及决策层另行验证。
