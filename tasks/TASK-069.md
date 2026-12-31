# TASK-069 自动化综合验收与发布检查

状态 REVIEW
优先级 P0
模块 release
依赖 TASK-051 TASK-057 TASK-063 TASK-064
工作树 releasecheck

## 目标
提供非视觉离线一键验收入口，复用 064 白名单回归、051 预览包构建与依赖检查，汇总性能和质量证据、版本、文件哈希与未测项。针对本树独立构建，不覆盖已有发布文件。 先读 [模块设计](../modules/release.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
scripts/releasecheck/ 及 tests/TASK-069/、reports/TASK-069/、本卡和 progress/handoffs/TASK-069.md。其余接口变更交总控。构建产物限本树忽略目录。

## 验收
在本树实际构建并验证 EXE 自检、示例与中文路径，测试失败退出、缺证据、敏感文件和模型排除。只跑明确审核的非视觉离线测试，不启动真实服务，不发布或推送，区分本机预检和净机验收。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十二批独立工作树 .worktrees/releasecheck，基于第十一批已验收接口，不依赖同批分支。
本树独立构建和模拟回归通过，真实 EXE 中文路径、自检及示例通过。见[报告](../reports/TASK-069/README.md)及[交接](../progress/handoffs/TASK-069.md)。仅本机预检，净机与正式发布待后续验收。
