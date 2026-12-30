# TASK-004 Akagi 独立推理可行性

状态 REVIEW
优先级 P0
模块 akagi
依赖 TASK-002
工作树 akagi

## 目标
核对 3.10.0 来源、权重许可和四麻 CPU 入口。先读 [模块设计](../modules/akagi.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/akagi/ 及 tests/TASK-004/、reports/TASK-004/、本卡和 progress/handoffs/TASK-004.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
区分模拟与真实离线推理；记录动作映射、赛制支持、依赖和再分发阻塞。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
真实四麻 CPU 探针、数值对照和动作映射测试通过。赛制长度无独立特征，权重再分发待核。见 [报告](../reports/TASK-004/README.md) 和 [交接](../progress/handoffs/TASK-004.md)。
