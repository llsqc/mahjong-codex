# TASK-008 MJAI 逐巡回放验证

## 复现

Windows 10.0.26100，CPython 3.13.3 x64，标准库和基线 101a1b8 的 src.domain。工作树根目录执行

```powershell
python -m unittest discover -s tests/TASK-008 -v
python scripts/manage.py check
git diff --check
git diff --cached --check
```

输入全部来自 tests/TASK-008/test_replay.py 的合成对象。部分片段仅验证字段转换，不代表完整合法牌局。未读取或上传私人数据。

| 验证 | 预期 | 实际 |
|---|---|---|
| 四座位分别替换他家起手和摸牌为不可解析对象 | 完整投影相等，自己赤五可见，他家摸牌为 null | 通过 |
| 0 到 7 条各个截断点，更换后缀并设置越界即失败的迭代器 | 只消费指定条数，等于完整回放对应前缀 | 通过 |
| 立直和舍牌分开到达 | 声明时无虚构舍牌，拒绝错位，实际舍牌绑定一次 | 通过 |
| 吃碰杠及翻宝牌 | 保留赤牌及消耗，宝牌标记不占动作序号 | 通过 |
| 同局次重开、荣和与自摸、重播 | 手局实例不同，序号重启，重播内容与编号一致 | 通过 |
| 未知值和快照 | 未知保留，输入修改不回写快照 | 通过 |
| 无效数据、重复、跳号 | 拒绝且可从原位置追加正确记录 | 通过 |

实际 unittest 共 7 项，全部通过。管理校验用于检查任务配置，不能替代程序验证。

## 接入

```python
import json
from src.replay import Replay

def replay_lines(lines, count):
    source = Replay("synthetic-01", self_seat=2, match_format="hanchan")
    yield from source.play(map(json.loads, lines), limit=count)
```

每个 Replay 对应一场比赛和一个固定视角。调用方提供稳定脱敏比赛编号。play 从头重置，limit 包括 start_game 在内按原始记录数计。也可 reset 后逐条 append 已解码的字典。不要在同一实例交错播放不同流。可选 seq 是全场连续非负整数，省略时按输入顺序编号。缺少 seq 时无法检测源端丢行。

- start_game 和 end_game 仅控制生命周期，append 返回 None。每条局内记录均产生不可变 Prefix。decision_id 由比赛、手局出现次序和源序号组成，供同一视角关联检查点。并非每个检查点均可决策。
- opening 是指定视角的局初 State。events 是截至当前行的单局 v1 Event 元组。markers 按 after_events 插入，位置相同时按元组顺序，记录 reach、reach_accepted、dora、ryukyoku、end_kyoku。reach 与紧接的同座 dahai 合成 riichi，重建 MJAI 时避免重复声明。ended 表示收到 end_kyoku。和牌只取公开动作字段，丢弃结算、里宝牌等附加信息。
- 只收四人 start_kyoku，自己起手须有 13 个位置。未知自摸或手牌可用 ? 或 null。未知事件拒绝。下游只使用投影，不能附带原始行。

## 限制

仅做前缀投影，未实现逐事件更新当前 State、合法动作枚举、完整牌局规则检查或计时。未验证真实牌谱变体、客户端、帧识别、Akagi 或云端联调。无外部服务调用。
