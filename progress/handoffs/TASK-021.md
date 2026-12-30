# TASK-021 交接

- REVIEW，dev/task-021，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\adapter，基线 6efe53f。
- src/akagi/__init__.py 接收 Replay 前缀与规则 Result，worker.rs 在本地 CPU 逐次重放。Cargo.toml 新增二进制并保留原默认探针。次选可为子集，首选失败拒绝。无共享接口修改请求。
- 另含 tests/TASK-021/test_adapter.py、reports/TASK-021/README.md、本卡及交接。忽略的 scratch 含本地依赖、权重和构建结果，禁止合入或分发。
- [环境、命令与实测](../../reports/TASK-021/README.md)。Windows GNU Rust、Python 3.13.3。真实 CPU 合成回放 3/3，模拟和故障注入 12/12。004、009 两探针与 007、008、018 回归通过。未做云端调用。
- 无本卡阻塞。未测 Steam 和完整实战，未诱发真实模型崩溃。赛制长度未进入上游模型。发布前需核查权重许可。
- 在上述目录先执行 git status -sb，再按报告构建并复测。总控合并后需在目标树单独构建 worker。调度层须保证 Result 与 Prefix 同步，传入剩余预算，过期取消并复核版本及编号。
