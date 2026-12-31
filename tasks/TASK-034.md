# TASK-034 分家风险与打点区间

状态 DONE
优先级 P1
模块 math
依赖 TASK-007 TASK-019 TASK-020
工作树 risk

## 目标
估计分家危险度及安全储备。先读 [模块设计](../modules/math.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/mahjong/risk/ 及 tests/TASK-034/、reports/TASK-034/、本卡和 progress/handoffs/TASK-034.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
用例区分事实与估计，危险度不冒充实测概率。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第六批，独立工作树 .worktrees/risk。按对手分别估计危险度、打点区间和安全储备，分开输出事实与估计，禁用虚构概率。

已完成 assess 与 risk_facts，TASK-034 离线合成测试 10 项通过。见 [报告](../reports/TASK-034/README.md) 和 [交接](../progress/handoffs/TASK-034.md)。待总控验收。

总控离线验收通过。10 项通过，分家事实与启发式估计分开，未校准实战表现。
