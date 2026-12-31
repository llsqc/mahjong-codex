# TASK-066 Akagi 常驻进程优化

状态 DONE
优先级 P1
模块 akagi
依赖 TASK-004 TASK-021 TASK-049 TASK-063
工作树 resident

## 目标
在 021 适配器旁实现可显式启用的本机常驻 Rust worker 和 Python 客户端，保持单次调用兼容。复用模型，每轮重置、完整重放，严格隔离座位与比赛，校验编号和合法动作。 先读 [模块设计](../modules/akagi.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/akagi/ 及 tests/TASK-066/、reports/TASK-066/、本卡和 progress/handoffs/TASK-066.md。其余接口变更交总控。构建产物限本树忽略目录。

## 验收
在本树离线构建，参考 reports/TASK-021/README.md 和 scripts/bench/build.ps1。用真实双赛制合成前缀对照单次调用，记录首轮与暖态耗时、结果一致性。验证取消、超时、异常退出、重启、迟到和关闭释放。只管理自身创建的进程，不默认替换现有后端。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十二批独立工作树 .worktrees/resident，基于第十一批已验收接口，不依赖同批分支。

已实现显式 ResidentClient 和 --resident。真实 CPU 合成双赛制 42/42 与单次一致，主树原版另核 5/5。故障、释放和回归通过，见 [报告](../reports/TASK-066/README.md)。

总控离线验收通过。6 项通过，Rust 单测通过，真实 CPU 常驻与单次对照 42/42 一致。
