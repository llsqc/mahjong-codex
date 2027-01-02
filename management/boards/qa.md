# qa 路线看板

集成分支用 sync 同步已提交状态，手动改卡后用 refresh。实时跨路线状态用 python scripts/manage.py board --all 查看。

| 任务 | 优先级 | 状态 | 分工 | 依赖 |
|---|---|---|---|---|
| [TASK-700 离线整场验收工具与故障回归](../../tasks/TASK-700.md) | P0 | DONE | qa-700 | - |
| [TASK-701 验证中心合成会话独立验收工具](../../tasks/TASK-701.md) | P0 | DONE | qa-701 | - |
| [TASK-702 跨进程复盘与存档可靠性自动化](../../tasks/TASK-702.md) | P0 | DONE | qa-702 | TASK-700 |
| [TASK-703 双赛制练习桌操作样本与离线回归](../../tasks/TASK-703.md) | P0 | DONE | qa-703 | - |
| [TASK-704 双赛制长局重连样本与负例自检](../../tasks/TASK-704.md) | P0 | DONE | qa-704 | - |
| [TASK-705 双赛制局间恢复与提前建议样本](../../tasks/TASK-705.md) | P0 | DONE | qa-705 | - |
| [TASK-706 纯净克隆一键构建本地统一日志版候选](../../tasks/TASK-706.md) | P0 | DONE | qa-706 | - |
| [TASK-707 统一日志版许可隐私与本地发行验收](../../tasks/TASK-707.md) | P0 | DONE | qa-707 | TASK-706 |
| [TASK-708 中文项目首页与初次使用指南](../../tasks/TASK-708.md) | P0 | DONE | qa-708 | TASK-707 |
| [TASK-709 发行候选离线复建和静态验收](../../tasks/TASK-709.md) | P0 | DONE | qa-709 | TASK-708 |
| [TASK-710 统一版预发布版本和发行前核验](../../tasks/TASK-710.md) | P0 | DONE | qa-710 | TASK-709 |
| [TASK-711 轻量版预发布构建与匿名署名](../../tasks/TASK-711.md) | P0 | ASSIGNED | qa-711 | TASK-710 |
