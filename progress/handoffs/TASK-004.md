# TASK-004 交接

- REVIEW，dev/task-004，工作树 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\akagi，基线 ad0fece。
- 四麻独立 CPU 入口实测可行。src/akagi/ 为固定合成输入的 Rust 探针及字段转换，tests/TASK-004/ 为构造动作测试。另含本卡、报告与交接。无共享文件变更。忽略的 scratch/ 含源码、依赖、工具链和构建产物，不提交、不分发。
- 在上述根目录先执行 git status -sb。按 [报告](../../reports/TASK-004/README.md) 设置进程环境并复跑。真实四麻 CPU 三组输入及 parity_4p 通过，上游引擎测试 8 项、本地单测 4 项通过。Windows GNU Rust 需自带链接组件。
- 已完成可行性核验。赛制长度不进入模型，无法验证独立末局策略。再分发前核实内置权重权利链、依赖许可及随附声明。未做客户端、系统断网和生产适配验收。
- 总控合并时保留路径依赖对应的准备步骤，不合入上游源码与权重。请与 TASK-007 确认排名子集、同分、加杠语义。待 TASK-021 依赖满足，再实现可见前缀重放、合法动作唯一匹配与故障恢复。
