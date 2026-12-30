# TASK-020 基础防守事实

状态 DONE
优先级 P0
模块 math
依赖 TASK-007
工作树 defense

## 目标
逐家记录现物与可见信息。先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/mahjong/defense/ 及 tests/TASK-020/、reports/TASK-020/、本卡和 progress/handoffs/TASK-020.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
同张牌对不同玩家结果不同，不把筋当绝对安全。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第四批，独立工作树 .worktrees/defense。按对手独立给出现物和可见事实，区分赤五实体与同种牌安全性；禁止将筋或壁当绝对安全，覆盖立直时序、被鸣牌、多人和未知历史。

已完成逐家防守事实与事件核对。合成测试 11 项、领域回归 18 项通过。未测 Steam 实局。见 [报告](../reports/TASK-020/README.md) 和 [交接](../progress/handoffs/TASK-020.md)。

总控验收通过。按对手和立直时序提供现物事实。
