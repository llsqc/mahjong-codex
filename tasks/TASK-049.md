# TASK-049 异常恢复与故障注入

状态 DONE
优先级 P0
模块 decision
依赖 TASK-021 TASK-022 TASK-023 TASK-027 TASK-042
工作树 faults

## 目标
使用模拟适配器和可控时钟验证 Akagi 无参考、超时、异常，推理挂起、畸形回复、断开或进程退出后的降级与恢复。需要时在独立目录实现恢复逻辑。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/recovery/ 及 tests/TASK-049/、reports/TASK-049/、本卡和 progress/handoffs/TASK-049.md。其他路径修改请求交总控。

## 验收
检查无参考不推理、有效参考限时兜底、单次请求与唯一终态、取消、资源释放及下一轮可恢复。只允许管理测试自身创建的模拟子进程，禁止操作真实服务。 只做离线非视觉验证，记录命令、环境、实际结果及限制。

## 进度
第八批独立工作树 .worktrees/faults，以第七批已验收接口为准。
已通过 13 项离线故障注入和 41 项非视觉回归。沿用现有恢复机制，详见 [报告](../reports/TASK-049/README.md) 和 [交接](../progress/handoffs/TASK-049.md)。

总控离线验收通过。13 项通过，修正 Windows 虚拟环境下模拟管道断开测试，真实服务重连未测。
