# TASK-021 Akagi 适配器

状态 DONE
优先级 P0
模块 akagi
依赖 TASK-004 TASK-007 TASK-008 TASK-018
工作树 adapter

## 目标
用可见事件驱动本地引擎并校验首选。先读 [模块设计](../modules/akagi.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/akagi/ 及 tests/TASK-021/、reports/TASK-021/、本卡和 progress/handoffs/TASK-021.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
回放多局、重置、崩溃、错误编号、非法首选和两赛制差异。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第五批 .worktrees/adapter。使用本地可见事件驱动 CPU 适配器，处理多局重置、故障恢复、超时、编号及动作唯一映射、赤牌和候选排序子集。保留 004/009 的探针。只读参考 .worktrees/akagi/scratch，构建产物与临时依赖放本树 scratch。禁止提交权重。

已完成本地 CPU 适配和故障恢复验证。真实 CPU 合成回放 3/3，模拟及故障注入 12/12，原探针回归通过。见[报告](../reports/TASK-021/README.md)和[交接](../progress/handoffs/TASK-021.md)。

总控验收通过。真实 CPU 三组回放和十二项故障与映射模拟通过。
