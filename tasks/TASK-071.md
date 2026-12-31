# TASK-071 体验版启用常驻 Akagi

状态 DONE
优先级 P0
模块 decision
依赖 TASK-021 TASK-050 TASK-052 TASK-057 TASK-063 TASK-066
工作树 residentcli

## 目标
在体验版中提供可实际连续使用的本机 Akagi 入口。用户显式指定可信 worker 后，在多轮逐巡会话中默认复用 066 ResidentClient，退出释放。保留原手动牌效与单次兼容入口，不因加载存档自动执行程序。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/manual/ 及 tests/TASK-071/、reports/TASK-071/、本卡和 progress/handoffs/TASK-071.md。其他变更交总控。临时产物限本树忽略目录。

## 验收
用 066 真实本机 CPU 连续验证双赛制、多轮同进程、重置、错误恢复和关闭回收，比较首轮和暖态。覆盖缺历史、路径错误、超时、旧程序不兼容、降级和默认关闭。兼容 050、057、063，禁止自动云端调用。重建 EXE 由总控合并后执行。 仅非视觉验证，记录复现命令、环境和限制。禁止把实发纳入自动测试。

## 进度
第十三批独立工作树 .worktrees/residentcli，基于第十二批已验收接口，不依赖同批分支。

已完成多轮逐巡、显式常驻、重置与失败降级。编号回归 29 项和真实 CPU 入口 1 项通过。见[验证报告](../reports/TASK-071/README.md)与[交接](../progress/handoffs/TASK-071.md)。EXE 由总控合并后重建。

总控离线验收通过。常驻 CPU 复用与重置、统一入口注入及 B13 解压运行通过。
