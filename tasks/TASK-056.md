# TASK-056 过牌与特殊动作理由核验

状态 DONE
优先级 P0
模块 decision
依赖 TASK-018 TASK-019 TASK-024 TASK-045 TASK-046 TASK-047 TASK-053
工作树 special

## 目标
为过牌、吃碰杠及立直与默听取舍生成并核验同动作证据，说明可确认的振听影响。保留现有 v1 和函数调用方式，证据不足时降级，不能编造役种、资格或后果。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/facts.py、src/decision/verify/ 及 tests/TASK-056/、reports/TASK-056/、本卡和 progress/handoffs/TASK-056.md。其他路径修改请求交总控。

## 验收
用真实本地收集和核验接口、模拟应答验证合法过牌可以交付及伪造理由被拦截。覆盖特殊动作、振听边界、跨动作引用和 80 字限制。回归 024、042、045、047、053，保留原基线，不依赖 055。 限离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第十批独立工作树 .worktrees/special，基于第九批已验收接口，不依赖同批分支。

已完成同动作事实生成、局部重算核验与模拟过牌交付。056 的 8 项和指定回归 52 项通过。详见 [报告](../reports/TASK-056/README.md) 与 [交接](../progress/handoffs/TASK-056.md)。仅离线，待总控验收。

总控离线验收通过。8 项通过，过牌及特殊动作理由按同轮候选核验。
