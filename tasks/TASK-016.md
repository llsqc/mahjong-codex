# TASK-016 向听计算

状态 DONE
优先级 P0
模块 math
依赖 TASK-007
工作树 shanten

## 目标
普通形、七对、国士统一计算。先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/mahjong/shanten/ 及 tests/TASK-016/、reports/TASK-016/、本卡和 progress/handoffs/TASK-016.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
和牌 -1、听牌 0，含副露与赤五边界。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第三批，独立工作树 .worktrees/shanten。实现普通形、七对子、国士、赤五和副露处理，覆盖和牌与听牌边界、牌序不变性及性能基准。用独立样例验证。
已完成三形计算、领域快照接入、独立枚举与性能基准。9 项测试通过，详见 [报告](../reports/TASK-016/README.md) 与 [交接](../progress/handoffs/TASK-016.md)。

总控验收通过。普通形、七对子及国士向听计算。
