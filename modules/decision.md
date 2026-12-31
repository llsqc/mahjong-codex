# 决策调度

## 边界
快照、截止时间及两路适配器 → 每轮最多一次展示事件。

## 实现步骤与约束
并行收集本地事实和 Akagi，只向 Codex 发送一次。提交前再次比较轮次。以原子终态锁定成功、兜底或取消，使用单调时钟。按动作 ID 查表而非执行任意文本。分歧由本地完整动作比对。

## 验收与失败处理
用虚拟时钟测试截止前后、连点、短时、晚回复和非法理由。

## 对应任务
- [TASK-023 深度模式调度](../tasks/TASK-023.md)
- [TASK-024 理由核验](../tasks/TASK-024.md)
- [TASK-038 风格与模式扩展](../tasks/TASK-038.md)

共享输入见 [契约](../docs/04-contracts.md)。遇到接口差异时提交兼容性说明，保留原始失败证据并脱敏。

- [TASK-042 离线决策整合](../tasks/TASK-042.md)
- [TASK-045 缓存与决策调度整合](../tasks/TASK-045.md)
- [TASK-047 可核验的战略理由](../tasks/TASK-047.md)
- [TASK-049 异常恢复与故障注入](../tasks/TASK-049.md)
- [TASK-050 手动输入离线体验版](../tasks/TASK-050.md)
- [TASK-055 终局攻守与顺位决策增强](../tasks/TASK-055.md)
- [TASK-056 过牌与特殊动作理由核验](../tasks/TASK-056.md)
- [TASK-057 离线手动体验版升级](../tasks/TASK-057.md)
- [TASK-060 终局策略接入决策调度器](../tasks/TASK-060.md)
- [TASK-063 离线体验版接入本机 Akagi](../tasks/TASK-063.md)
- [TASK-067 完整离线决策链路整合](../tasks/TASK-067.md)
- [TASK-071 体验版启用常驻 Akagi](../tasks/TASK-071.md)
- [TASK-072 统一体验版与桌面决策入口](../tasks/TASK-072.md)
