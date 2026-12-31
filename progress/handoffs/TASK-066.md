# TASK-066 交接

- REVIEW，dev/task-066，resident，基线 200d4ce。
- src/akagi/worker.rs 增加 --resident，__init__.py 提取共用验证，resident.py 提供显式上下文客户端。单次默认不变。每轮切座、重置、完整重放，双编号校验，无共享接口请求。
- 其余修改为 tests/TASK-066/test_resident.py、本卡、报告与本交接。仅 scratch 忽略目录保留构建缓存。程序及权重不得提交或分发。
- [环境、复现及证据](../../reports/TASK-066/README.md)。066 6/6、021 15/15、Rust 1/1。双赛制真实 CPU 对照 42/42，主树原版另核 5/5。故障注入用替身和模拟时钟。无阻塞。
- 未测长局实战、原生模型崩溃、视觉、云端。总控验收时在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\resident 先运行 git status -sb，按报告复跑。集成需重新构建支持常驻参数的 worker，使用 with 释放，并保持调用方快照和版本校验。
