# TASK-072 共用决策入口

基线 e280b02，Windows 11 x64，Python 3.13.3，Python 测试仅用项目代码和标准库。输入为 turn-v1 合成末局、遮蔽对手摸牌的 Replay 事件及合成应答。无公共文件或依赖变更。

## 总控接入

[双路径示例](../../tests/TASK-072/cpu_example.py) 可直接运行。手动端用 manual_turn 校验 turn-v1 并按当前比赛编号推进可见历史，再调用 Session.submit。模拟桌面端逐条调用 desktop_event，非决策事件只推进前缀，决策事件提供同步 Snapshot。两者用同一 Session 实现，每场比赛一个实例，单线程持有。对比两条路径时分别建实例并使用同一比赛编号。

```python
from time import monotonic
from src.decision.unified import Session, Snapshot
from src.decision.unified.adapters import manual_turn, desktop_event
from src.decision.pipeline import MockCodex

def begin_manual(session, doc, room, deadline):
    started = monotonic()
    snap, legal = manual_turn(session, doc, match_rules=room, goal="争一")
    return session.submit(snap, started=started, deadline=deadline)

def on_decision(session, prefix, state, window, rules, passed, scoring, room, started, deadline):
    snap = Snapshot(prefix, state, window, rules, passed, scoring, room, goal="争一")
    return desktop_event(session, prefix, snapshot=snap, started=started, deadline=deadline)

# 创建会话时显式传入本机参考提供者和模拟客户端
# session = Session(match_id, reference, MockCodex("normal"))
```

- reference(prefix, legal, *, deadline, cancel) 返回本轮 Reference 或 None。客户端按 022 的 decide 接口注入。无默认推理服务。started 和 deadline 为同一单调时钟的绝对秒。重复提交同一快照复用 Run，只能收紧截止。
- 每次轮询用 session.poll(run)，只消费返回的非空结果一次。ticket.result 仅供审计，取消或过期不可补发。玩家实际动作在下一事件之前用 session.played(run.ticket.decision_id, action) 回填。失同步立即 session.cancel()。用 with 或 finally 关闭 Session，内部线程池会等待退出。外部执行器、参考提供者、客户端、可选搜索池由调用者关闭，阻塞实现应响应取消和截止。
- 手动路径只支持原有无鸣牌无立直的完整单局逐巡。模拟桌面需提供可信的同步状态和规则，从开局逐条推进以保留策略记忆。入口核对局次、可见手牌与牌河、末事件和窗口等，不负责从事件完整重建计分、杠后余牌或振听。沿用 042、060、056 和 062。067 的 run_case、CLI、可选搜索和输出字段保持兼容。未改手动程序，未接真实桌面。

## 复现与结果

在 unified 工作树根目录运行。CPU 示例需显式传本机已验证的 021/066 debug worker 路径，不复制程序或权重。

```powershell
foreach ($id in '056','060','062','067','072') {
    python -m unittest discover -s "tests/TASK-$id" -q
    if ($LASTEXITCODE) {throw $id}
}
python -m tests.TASK-072.cpu_example --akagi-worker $worker
python scripts/manage.py check
git diff --check
git diff --cached --check
```

编号测试依次通过 8、6、10、4、5 项，共 33 项。072 使用虚拟时钟和双模拟，东风战、半庄战各比较正常、缺参考、截止迟到、取消迟到、已过期、短时六种情形。两路完整请求（含事实与编号）、合法动作、核验答案、展示、终态和复盘一致。正常理由得到修正，缺参考零请求，4.5 秒迟到和短时仅展示参考，取消和过期无动作。重复提交未重复推理或展示。另测冲突、缩短截止、跨巡作废、过牌核验及关闭时取消并等待线程完成。

本机 CPU 单次进程参考加模拟 Codex，末次复验如下，单位毫秒。阶段可并行。两路请求、动作、理由和复盘（去除耗时）逐赛制相等。

| 合成编号 | 路径 | 总计 | 本地 | CPU 参考 | 模拟回答 | 核验 |
|---|---|---:|---:|---:|---:|---:|
| east_only/1/9 | 手动 | 176 | 75 | 163 | 0 | 2 |
| east_only/1/9 | 模拟桌面 | 124 | 50 | 117 | 0 | 2 |
| hanchan/1/9 | 手动 | 125 | 36 | 119 | 0 | 1 |
| hanchan/1/9 | 模拟桌面 | 83 | 31 | 77 | 0 | 1 |

062 内部 cloud 标签在上述验证中均表示模拟客户端。未做真实 Codex 推理、额度查询、常驻压测、视觉、捕获、游戏或窗口验证。样本不代表线上延迟或达标率。
