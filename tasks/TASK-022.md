# TASK-022 Codex 决策客户端

状态 TODO
优先级 P0
模块 codex
依赖 TASK-003 TASK-007 TASK-018
工作树 -

## 目标
限制输出结构、工具权限及输入，处理常驻进程异常。先读 [模块设计](../modules/codex.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/codex_client/ 及 tests/TASK-022/、reports/TASK-022/、本卡和 progress/handoffs/TASK-022.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
合成测试无效 JSON、断线、拒答、重启、重复请求及迟到事件。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
