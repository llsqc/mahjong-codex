# TASK-007 交接

- REVIEW，dev/task-007，.worktrees/domain，基线 e8ae021。无阻塞。
- 完成不可变领域类型、JSON 往返、快照与事件、动作身份、事实及回答校验。部分候选与可信枚举比对分开。详见 contracts/domain-v1.md。
- 变更为 src/domain/、contracts/domain-v1.md、tests/TASK-007/test_domain.py、reports/TASK-007/README.md、任务卡和本交接，全部随本地提交。无新增依赖、公共脚本或配置变更。
- Windows 11、Python 3.13.3。python -m unittest discover -s tests/TASK-007 -v 通过 18 项，003 离线及管理测试各 4 项通过。复现与未测项见 [报告](../../reports/TASK-007/README.md)。未做真实客户端或模型调用，无本卡必需实测缺口。
- 恢复时进入 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\domain，先运行 git status -sb。下一步由总控验收，决定是否将事实字段、被鸣记录、加杠来源和 ranked 允许子集的约定同步到公共契约。请保留原样例与探针。后续接入须由 TASK-018 独立提供完整动作集，TASK-021 遇签名歧义时拒绝。局界事件载荷留待 TASK-014 协调。
