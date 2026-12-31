# TASK-063 离线体验版接入本机 Akagi

状态 DONE
优先级 P0
模块 decision
依赖 TASK-008 TASK-018 TASK-021 TASK-050 TASK-052 TASK-057
工作树 localai

## 目标
增加显式启用真实本机 Akagi 的控制台入口，提供可运行的合成示例和可导入的本人视角逐巡记录；校验前缀与独立合法动作。区分本地牌效与 Akagi 参考，禁止伪造缺失历史。默认不启动外部进程。 先读 [模块设计](../modules/decision.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
src/manual/ 及 tests/TASK-063/、reports/TASK-063/、本卡和 progress/handoffs/TASK-063.md。其他路径修改请求交总控。

## 验收
使用 021 decide 的 worker 参数只读调用主项目 scratch/target/debug/akagi-worker.exe 做真实 CPU 离线验证。覆盖双赛制、输入不全、路径缺失、超时、非法动作及回退，回归 050、057。不从存档执行路径，不提交或分发 worker、权重及机器路径。总控合并后负责重打包。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十一批独立工作树 .worktrees/localai，基于第十批主线，不依赖同批分支。

已完成逐巡模板、导入与显式本机参考。真实 CPU 双赛制、导入与超时回退通过，063/050/057 共 25 项通过。见[脱敏报告](../reports/TASK-063/README.md)和[交接](../progress/handoffs/TASK-063.md)。

总控离线验收通过。8 项通过，B11 解压后已验证本机 CPU 双赛制示例与回退。
