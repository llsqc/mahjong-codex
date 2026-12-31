# TASK-022 Codex 决策客户端

状态 DONE
优先级 P0
模块 codex
依赖 TASK-003 TASK-007 TASK-018
工作树 client

## 目标
限制输出结构、工具权限及输入，处理常驻进程异常。先读 [模块设计](../modules/codex.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/codex_client/ 及 tests/TASK-022/、reports/TASK-022/、本卡和 progress/handoffs/TASK-022.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
合成测试无效 JSON、断线、拒答、重启、重复请求及迟到事件。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第五批 .worktrees/client。基于 003、009 实现生产决策客户端。拆分初始化、隔离、鉴权、额度及推理计时，复用预热进程，保留账号额度和工具隔离校验。用模拟服务测断线、重复、取消和迟到，避免错误复用上下文。009 的60次请求已用完，不新增真实模型请求或收费回退，不外推实测收益。

已实现 DecisionClient。模拟服务 15 项通过，关联回归 49 项通过、1 项跳过。只做本机协议核对，未调用真实模型。见[验收报告](../reports/TASK-022/README.md)及[交接](../progress/handoffs/TASK-022.md)。

总控验收通过。常驻客户端离线 16 项通过，含真实 Akagi 与模拟 App Server 联测。
