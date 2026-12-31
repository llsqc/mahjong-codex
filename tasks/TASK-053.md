# TASK-053 离线决策质量评估

状态 DONE
优先级 P0
模块 replay
依赖 TASK-015 TASK-018 TASK-020 TASK-033 TASK-034 TASK-044 TASK-046 TASK-047
工作树 quality

## 目标
建立可复现的合成攻守、追分逆转、保位与终局评估集，覆盖双赛制。独立列明预期、允许选项及判据，不用被测输出自行生成标准答案。 先读 [模块设计](../modules/replay.md) 和 [体验版接口](../contracts/preview-v1.md)。

## 写入范围
benchmarks/quality/ 及 tests/TASK-053/、reports/TASK-053/、本卡和 progress/handoffs/TASK-053.md。其他路径修改请求交总控。

## 验收
实际运行基线，分别统计合法性、场景目标、理由准确性和缺失样本，保留失败分母及可复现记录。区分硬规则与策略偏好，不声称测得真实模型胜率。 仅离线非视觉验证，记录复现命令、环境和未覆盖项。

## 进度
第九批独立工作树 .worktrees/quality，不依赖同批未合入的代码。

双赛制 22 次离线评估完成，9 项非视觉测试通过。合法交付 20，目标 16，理由准确 20，含 2 次模拟缺答。详见 [报告](../reports/TASK-053/README.md) 与 [交接](../progress/handoffs/TASK-053.md)。

总控离线验收通过。9 项通过，22 个模拟样本中 20 个合法交付，16 个符合预设目标，2 个刻意缺答。
