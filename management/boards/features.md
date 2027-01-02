# features 路线看板

集成分支用 sync 同步已提交状态，手动改卡后用 refresh。实时跨路线状态用 python scripts/manage.py board --all 查看。

| 任务 | 优先级 | 状态 | 分工 | 依赖 |
|---|---|---|---|---|
| [TASK-400 完整离线对局存档与复盘重开](../../tasks/TASK-400.md) | P0 | DONE | feat-journal | TASK-228 |
| [TASK-401 验证中心合成会话记录与重放](../../tasks/TASK-401.md) | P0 | DONE | feat-validation | TASK-400 |
| [TASK-402 离线对局历史、指定重开与单条交换](../../tasks/TASK-402.md) | P0 | DONE | feat-history | TASK-400 |
| [TASK-403 练习桌本人舍牌与参考复盘](../../tasks/TASK-403.md) | P0 | DONE | feat-practice | TASK-402 |
| [TASK-404 练习复盘逐巡证据与局况存档](../../tasks/TASK-404.md) | P0 | DONE | feat-evidence | TASK-403 |
| [TASK-405 练习复盘缺失原因与纯文本牌图](../../tasks/TASK-405.md) | P0 | DONE | feat-tiles | TASK-404 |
| [TASK-406 练习桌完整操作窗口与规则状态](../../tasks/TASK-406.md) | P0 | DONE | feat-operations | - |
| [TASK-407 练习桌未完成对局独立检查点](../../tasks/TASK-407.md) | P0 | DONE | feat-checkpoint | TASK-405 |
| [TASK-408 检查点核对与整场复盘合档](../../tasks/TASK-408.md) | P0 | DONE | feat-recovery | TASK-407 |
| [TASK-409 Codex 双通道异步推理与过期控制](../../tasks/TASK-409.md) | P0 | DONE | feat-409 | - |
| [TASK-410 当前与上一巡建议并存](../../tasks/TASK-410.md) | P0 | DONE | feat-410 | - |
| [TASK-411 联合推理失败排查与持续接收](../../tasks/TASK-411.md) | P0 | DONE | feat-411 | - |
| [TASK-412 练习按实际操作结束决策](../../tasks/TASK-412.md) | P0 | DONE | feat-412 | - |
| [TASK-413 第四阶段中期三词查阅与双巡联通](../../tasks/TASK-413.md) | P0 | DONE | feat-413 | TASK-412 |
| [TASK-414 第32批分析正文排版与本巡标题](../../tasks/TASK-414.md) | P0 | DONE | feat-414 | TASK-413 TASK-503 |
| [TASK-415 第33批 M1 麻将知识库与复盘文案](../../tasks/TASK-415.md) | P0 | DONE | feat-415 | TASK-414 |
| [TASK-416 第34批 文案收尾及现有知识库复审](../../tasks/TASK-416.md) | P0 | DONE | feat-416 | TASK-415 |
| [TASK-417 第35批 逐巡复盘标题尾部短语换行](../../tasks/TASK-417.md) | P0 | ASSIGNED | feat-417 | TASK-416 |
