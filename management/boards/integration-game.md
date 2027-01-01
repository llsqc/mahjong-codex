# integration-game 路线看板

集成分支用 sync 同步已提交状态，手动改卡后用 refresh。实时跨路线状态用 python scripts/manage.py board --all 查看。

| 任务 | 优先级 | 状态 | 分工 | 依赖 |
|---|---|---|---|---|
| [TASK-600 冻结合成对局事件源](../../tasks/TASK-600.md) | P0 | DONE | frozen600 | - |
| [TASK-601 合成牌桌像素分析与拒识](../../tasks/TASK-601.md) | P0 | DONE | vision601 | - |
| [TASK-602 练习桌事件处理与本人舍牌记录](../../tasks/TASK-602.md) | P0 | DONE | practice602 | - |
| [TASK-603 练习桌同巡参考证据与首显回执](../../tasks/TASK-603.md) | P0 | DONE | evidence603 | TASK-602 |
| [TASK-604 练习桌当巡未匹配原因](../../tasks/TASK-604.md) | P0 | DONE | miss604 | TASK-603 |
| [TASK-605 练习桌 MJAI 操作匹配与投影](../../tasks/TASK-605.md) | P0 | DONE | ops605 | TASK-604 |
| [TASK-606 练习桌完整前缀恢复与响应隔离](../../tasks/TASK-606.md) | P0 | DONE | reconnect606 | TASK-605 |
| [TASK-607 练习桌局间恢复与结算连续性](../../tasks/TASK-607.md) | P0 | ASSIGNED | between607 | TASK-606 |
