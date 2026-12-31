# TASK-062 离线决策复盘

Windows 11 10.0.26100，CPython 3.13.3，基线 212af43。沿用 env 解释器，无新增依赖。输入为合成 MJAI 开局和摸牌，使用实际 Replay、Offline、独立合法动作枚举及 059 ReviewLog。参考提供者和客户端均为模拟，理由改写场景调用实际 024 verify。报告中的 cloud 仅为调度器来源枚举。

## 复现

在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\observer 执行以下 PowerShell 命令。

```powershell
$py = 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe'
& $py -B -m unittest discover -s tests/TASK-042
& $py -B -m unittest discover -s tests/TASK-059
& $py -B -m unittest discover -s tests/TASK-062
& $py -B -m src.decision.observer
& $py -B scripts/manage.py check
git diff --check
```

三组分别通过 17、14、10 项。入口在东风合成序列上比较开关两次运行。每次 12 次参考调用、11 次客户端请求，缺参考时未发请求。逐次比较两次 poll、终态、起点、软硬截止、各阶段起止、迟到计数、服务调用顺序和传入时限，全相等。观察错误 0。

| 场景 | 预期及实测 |
|---|---|
| 正常、模型改选、理由改写 | 3 次按时交付，参考一致 2/3、分歧 1/3、修正 1/3 |
| 已知用户动作 | 2 次有展示且玩家动作已知，改选 1/2 |
| 缺答、客户端异常、错编号、非法动作 | 4 次兜底，原答复未知 |
| 核验拒绝 | 原答复合法且保留，同毫秒兜底，分歧和修正未知 |
| 软截止、短时限、取消中返回 | 前两次兜底，取消无展示，3 次迟到均不计原答复 |
| 缺参考 | 无展示，参考和答复均未知 |

12 次终态中兜底 7/12、超时 1/12、取消 1/12。8 次无可用原答复。分歧限实际交付 cloud 且双方动作已知，修正比较交付前后 Answer（含引用和理由），玩家比较完整动作签名。未知值为 null，分母为零时比率为 null。迟到仅报观察到的次数。各指标可重叠。

另测半庄线程池乱序换局，暂停旧请求直到新局交付，旧局取消并迟到，重复轮询无二次交付，旧玩家动作被拒。重复启动收紧截止后，缺参考与参考超时同时保留。未知事实、枚举不完整不进入比较。注入日志异常时交付与请求轨迹不变。临时文件测试确认脱敏、拒绝覆盖和 UNC 路径。

## 接入与限制

使用 src.decision.observer.ObservedOffline 替代 Offline 构造，enabled=False 关闭。每场一个实例，单线程驱动。切换前用 played(decision_id, action) 显式提交已知玩家动作。通过 review.report() 读取快照，observation_errors 仅计数。客户端在核验前暂存不可变答复，终结时按原请求校验，使用已有 cloud 阶段结束毫秒。参考取自调度器接受的 Decision.reference。未完成任务的迟到标志由 Future 完成回调设置，最终统计需等调用方执行器完成。仅报告所见，无法从展示反推原答复。

默认只输出汇总。仅显式调用 review.export 或入口追加 --export 和新的本地 .json 路径时导出，沿用 059 别名、动作白名单和排他创建。请使用本地磁盘，未验证映射网络驱动器。未运行游戏、视觉或捕获测试，未调用真实推理或额度服务。模拟时钟结果不证明实际机器零开销或真实时限达标。依赖 Offline._record、_run 及 Ticket 阶段字段，主线接口变化时需复测。
