# TASK-065 真实 Akagi 离线质量评估

状态 DONE
优先级 P0
模块 replay
依赖 TASK-018 TASK-021 TASK-053 TASK-055 TASK-063 TASK-064
工作树 akagieval

## 目标
用 021 真实本机 CPU 和已有合成回放评估合法性、策略偏好、覆盖率与耗时。核对 053 样本能否提供完整前缀；缺失历史或无法对应的记录单列，不补造事件。补充有独立预期的双赛制合成回放。 先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
benchmarks/akagi_quality/ 及 tests/TASK-065/、reports/TASK-065/、本卡和 progress/handoffs/TASK-065.md。其余接口变更交总控。构建产物限本树忽略目录。

## 验收
实际运行并分开报告可评估分母、缺失、不支持、合法映射、策略命中和冷启动延迟。无对应完整前缀的样本不得伪称实测，不能推算实战胜率。自动测试默认使用模拟。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十二批独立工作树 .worktrees/akagieval，基于第十一批已验收接口，不依赖同批分支。

已核对 053 全部 22 条缺前缀。真实 CPU 合法映射 56/56，独立偏好命中 8/12，8 项测试通过。见[报告](../reports/TASK-065/README.md)与[交接](../progress/handoffs/TASK-065.md)。

总控离线验收通过。8 项通过，真实 CPU 合法映射 56/56，偏好 8/12，另 22 条缺前缀。
