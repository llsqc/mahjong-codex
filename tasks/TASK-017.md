# TASK-017 进张与可见余量

状态 DONE
优先级 P0
模块 math
依赖 TASK-016
工作树 ukeire

## 目标
逐候选舍牌枚举进张，合并赤五上限。先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/mahjong/ukeire/ 及 tests/TASK-017/、reports/TASK-017/、本卡和 progress/handoffs/TASK-017.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
被鸣牌只扣一次，余量非负，暗手未知不计入可见数。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第四批，独立工作树 .worktrees/ukeire。复用 016，逐种合法舍牌枚举进张，赤五与普通五合并上限，按 called_by 去重副露，处理暗杠加杠、未知值与零余量。区分未见枚数和实际牌山。

已完成进张与可见余量计算。12 项本地合成测试、27 项依赖回归通过。详见 [报告](../reports/TASK-017/README.md) 和 [交接](../progress/handoffs/TASK-017.md)。

总控验收通过。进张与可见余量，未见枚数为上限。
