# TASK-055 终局攻守与顺位决策增强

状态 ASSIGNED
优先级 P0
模块 decision
依赖 TASK-015 TASK-018 TASK-019 TASK-033 TASK-034 TASK-053
工作树 endgame

## 目标
基于现有顺位投影和风险事实，按争一、保二、避四目标比较小幅领先时立直或默听、直击与非直击、荣和与过牌。输出可供 v1 使用的动作级事实映射及独立策略解释，不修改公共收集器或替代 Codex 最终判断。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/decision/endgame/ 及 tests/TASK-055/、reports/TASK-055/、本卡和 progress/handoffs/TASK-055.md。其他路径修改请求交总控。

## 验收
覆盖东风东四、半庄东四与南四、连庄延长和同分。复现 053 的 narrow 与 indirect，单独比较基线，明确区分确定结算、假设、过荣振听和未知后果。不得把争一偏好写成必过规则。 限离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第十批独立工作树 .worktrees/endgame，基于第九批已验收接口，不依赖同批分支。
