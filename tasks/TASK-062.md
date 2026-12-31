# TASK-062 决策生命周期复盘接入

状态 DONE
优先级 P0
模块 replay
依赖 TASK-023 TASK-027 TASK-042 TASK-044 TASK-049 TASK-059
工作树 observer

## 目标
以组合或包装器接入实际 Offline、模拟客户端与 059。观察核验改写前的合法答复、Akagi 参考、最终交付和用户动作，记录修正、超时、取消、迟到及分歧。不得修改调度或 Offline 核心文件。 先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/replay/reviewlog/、src/decision/observer/ 及 tests/TASK-062/、reports/TASK-062/、本卡和 progress/handoffs/TASK-062.md。其他路径修改请求交总控。

## 验收
验证模拟正常、改选、理由改写、缺答、失败、乱序、换局和取消。复盘开关不改变动作、时限或请求数；故障隔离，明确可比较分母，缺失记未知。导出仅限显式本地脱敏操作。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十一批独立工作树 .worktrees/observer，基于第十批主线，不依赖同批分支。

已接入实际 Offline、模拟客户端和 059。042、059、062 共 41 项离线测试通过，12 次合成决策开关轨迹一致。见[报告](../reports/TASK-062/README.md)与[交接](../progress/handoffs/TASK-062.md)。

总控离线验收通过。10 项通过，可选包装器观察核验前后动作及迟到情况。
