# TASK-052 本地配置管理

状态 DONE
优先级 P0
模块 control
依赖 TASK-007 TASK-021 TASK-023
工作树 settings

## 目标
提供版本化配置读取、校验、安全保存与默认值，涵盖 Akagi 路径、模式、超时、风格预留。默认深度模式，预留值不自动生效。 先读 [模块设计](../modules/control.md) 和 [体验版接口](../contracts/preview-v1.md)。

## 写入范围
src/settings/ 及 tests/TASK-052/、reports/TASK-052/、本卡和 progress/handoffs/TASK-052.md。其他路径修改请求交总控。

## 验收
使用临时目录测试缺失、损坏、未知键、非法类型、中文路径、原子写入与往返。超时不得放宽 5 秒总预算，禁止凭据或敏感日志。不得修改真实用户配置。 仅离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第九批独立工作树 .worktrees/settings，不依赖同批未合入的代码。

已完成版本化配置、预留选项隔离和原子保存。临时目录离线测试 10 项通过，见[报告](../reports/TASK-052/README.md)及[交接](../progress/handoffs/TASK-052.md)。

总控离线验收通过。10 项通过，显式路径配置与原子保存，预留模式和风格不生效。
