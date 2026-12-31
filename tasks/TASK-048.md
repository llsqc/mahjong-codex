# TASK-048 长时间运行稳定性

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-027 TASK-031 TASK-042 TASK-044
工作树 soak

## 目标
构建有界可复跑的多场循环，交替东风战和半庄战，复用离线控制器，反复取消、换局和关闭。 先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
benchmarks/soak/ 及 tests/TASK-048/、reports/TASK-048/、本卡和 progress/handoffs/TASK-048.md。其他路径修改请求交总控。

## 验收
区分预热和稳定期，报告实际时长、轮次、内存趋势、线程及缓存释放、过期输出和失败分母。给出短测与长测入口，实际跑一轮有界压力测试，不把短测称为长测。 只做离线非视觉验证，记录命令、环境、实际结果及限制。

## 进度
第八批独立工作树 .worktrees/soak，以第七批已验收接口为准。
已有离线短测与长测入口。4 项测试通过，短测 44 场、77.3618 秒，非预期失败 0/924。长测未跑。见[报告](../reports/TASK-048/README.md)及[交接](../progress/handoffs/TASK-048.md)。
