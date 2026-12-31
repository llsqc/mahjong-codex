# visual 路线看板

集成分支用 sync 同步已提交状态，手动改卡后用 refresh。实时跨路线状态用 python scripts/manage.py board --all 查看。

| 任务 | 优先级 | 状态 | 分工 | 依赖 |
|---|---|---|---|---|
| [TASK-300 离线视觉证据配对与复验准备](../../tasks/TASK-300.md) | P0 | DONE | vis-compare | - |
| [TASK-301 验证中心布局与 DPI 离线检查](../../tasks/TASK-301.md) | P0 | ASSIGNED | vis-dpi | TASK-300 |
