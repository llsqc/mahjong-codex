# TASK-077 交接

- REVIEW，dev/task-077，.worktrees/webflow，基线 5eb5d24。仅新增 src/web/flow/__init__.py、tests/TASK-077/{demo,test_flow}.py、报告、本交接并更新任务卡。无共享文件改动，无计划外未提交文件。
- 四路依赖注入，真实 072 Session 逐事件推进，参考在工作线程等待，批尾轮询后单次展示。复盘保留在 Flow.reviews。Windows 11 AMD64、Python 3.13.3，两赛制合成数据与模拟 Codex，12 项通过。命令及限制见[报告](../../reports/TASK-077/README.md)。
- 恢复时在 .worktrees/webflow 先执行 git status -sb，再执行 python -m unittest discover -s tests/TASK-077 -v 和 python -m tests.TASK-077.demo。总控复验后合并。未运行同批代码、真实推理、账号或额度查询，未接触真实日志、Akagi、浏览器、捕获及游戏。

## 078 合入后装配示例

以下仅供五路合入后用临时合成文件复验。为每个赛制新建实例。clock 与 Tail.seen 使用同一单调秒时基。

```python
from time import monotonic
from src.decision.pipeline import MockCodex
from src.web.tail import Tail
from src.web.guard import Guard
from src.web.state import Tracker
from src.web.match import Matcher
from src.web.flow import Flow

def verify_stream(synthetic_path, match_format, ticks):
    client = MockCodex("normal")
    flow = Flow(tail=Tail(synthetic_path), guard=Guard(), tracker_factory=Tracker,
                matcher=Matcher(), client=client, match_format=match_format,
                clock=monotonic)
    shown = []
    try:
        for tick in ticks:  # 逐步追加合成行，并安排空轮询直到结果或截止
            tick()
            shown.extend(flow.poll())
    finally:
        flow.close()
    return shown, [review.report() for review in flow.reviews]
```

## 请总控核验的接口边界

- Guard 须以 apply 交付可信 start_game，包括历史重建。reset 或 Tracker 抛 ValueError 后等待新开局。请核对 Guard.reset 后同代后续开局可恢复，以及 Matcher.reset 后能依据 turn 重新绑定。非决策事件仍传 Matcher，历史响应不保留。
- 074 完整快照要求 history_complete 为真，动作 ID 与顺序须和 072 重枚举一致，至少两个选择。缺失或冲突停止建议。请在 078 核对按钮、振听和计分上下文的一致性。
- 冻结接口未传实际操作截止，暂按 seen 加 5 秒，参考截止加 3.5 秒。未暴露网页指标标签或明确的玩家 pass 事件，不推断 pass，不用 072 内部 steam 指标汇报网页结果。后续按需由总控统一扩展。
