# TASK-007 领域类型与快照校验

状态 REVIEW
优先级 P0
模块 state
依赖 TASK-002
工作树 domain

## 目标
把契约映射为类型和序列化，保留未知值。先读 [模块设计](../modules/state.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/domain/ contracts/ 及 tests/TASK-007/、reports/TASK-007/、本卡和 progress/handoffs/TASK-007.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
赤五、非法牌数、手切摸切、不同吃法、事件往返及坏输入。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第二批独立开发，工作树 .worktrees/domain 。总控授权该卡内文件，包括其列出的配置或契约文件。保留管理脚本与旧样例兼容性。

已完成领域类型、序列化、快照和候选集校验。领域测试 18 项、003 离线测试与管理测试各 4 项通过。见 [报告](../reports/TASK-007/README.md) 和 [交接](../progress/handoffs/TASK-007.md)。等待总控验收。
