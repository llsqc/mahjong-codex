# TASK-064 统一决策质量评估与跨模块回归

状态 REVIEW
优先级 P0
模块 replay
依赖 TASK-042 TASK-046 TASK-049 TASK-053 TASK-055 TASK-056 TASK-058 TASK-059
工作树 evaluation

## 目标
创建可重复的非视觉离线回归入口与分项质量报告。基于 053、055、056、058、059 已验收接口，覆盖双赛制、特殊动作、终局、超时降级与复盘。支持合并后显式加入 060–063 编号测试，不依赖同批未合入代码。 先读 [模块设计](../modules/replay.md) 和 [公共契约](../docs/04-contracts.md)。

## 写入范围
benchmarks/regression/ 及 tests/TASK-064/、reports/TASK-064/、本卡和 progress/handoffs/TASK-064.md。其他路径修改请求交总控。

## 验收
实际复现 053 固定基线，分开合法性、策略偏好、证据准确率、漏答和错误，回归失败非零退出。验证无未来信息泄露、无原始私密数据，不能把模拟策略成绩当模型胜率。仅明确白名单，不运行全套测试或真实服务。 仅离线非视觉验证，记录复现命令、环境和限制。

## 进度
第十一批独立工作树 .worktrees/evaluation，基于第十批主线，不依赖同批分支。

完成统一离线入口与脱敏汇总。053 完整基线一致，白名单 85 项及本卡 5 项通过，缺文件退出 1。详见[报告](../reports/TASK-064/README.md)及[交接](../progress/handoffs/TASK-064.md)。
