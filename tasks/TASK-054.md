# TASK-054 长周期稳定性验证

状态 DONE
优先级 P0
模块 replay
依赖 TASK-045 TASK-048 TASK-049
工作树 endurance

## 目标
复用 benchmarks.soak 实现有界长测、分段进度与异常记录。同一进程轮换双赛制，记录预热、内存趋势、残留线程、缓存和过期输出。 先读 [模块设计](../modules/replay.md) 和 [体验版接口](../contracts/preview-v1.md)。

## 写入范围
benchmarks/endurance/ 及 tests/TASK-054/、reports/TASK-054/、本卡和 progress/handoffs/TASK-054.md。其他路径修改请求交总控。

## 验收
实际执行至少 30 分钟连续离线测试，按单调时钟核实时长，记录场数、轮次、失败分母及资源趋势。提供短回归入口。长测用单个受控进程，不做忙等或无限重试，若中断保留证据，未达时长不得声称完成。 仅离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第九批独立工作树 .worktrees/endurance，不依赖同批未合入的代码。
已完成单进程离线长测，预热后 1800.495168 秒，458 轮 916 场，失败 0/19236。7 项单测、短回归和日志核验通过。见[报告](../reports/TASK-054/README.md)和[交接](../progress/handoffs/TASK-054.md)。

总控已复算 458 轮原始日志，完成短测并核验，054、048、049、045 共 30 项测试通过。
