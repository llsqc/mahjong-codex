# TASK-108 五秒响应预算分析

状态 REVIEW
优先级 P0
模块 control
依赖 TASK-068 TASK-103 TASK-104
工作树 latencybudget

## 归属

第十七批，control，integration/control 项目总控验收。规划工作树 latencybudget。无迁移线依赖。

## 技术选型

仅开发侧测试与对照，Windows x64、Python 3.13 标准库，工程 tests/TASK-108/。复用卡头依赖中的公开接口或脱敏测试思路，旧源码只读。无需发布依赖。不得承担 079–099 的生产实现或修改其测试基线。

## 目标

复用 104 模拟时序，加入读入、参考、计算、推理、展示和安全余量，默认目标 100/200/200/3800/200/500 毫秒。虚拟时钟比较冷启动、预热、迟到、取消和无参考。报告 P50/P95、超时率、兜底时点，验证恰好到期及并行阶段不重复计时，不宣称实测。

## 写入范围

仅 tests/TASK-108/、reports/TASK-108/、tasks/TASK-108.md 和 progress/handoffs/TASK-108.md。不要改共享配置、父包、其他任务或管理文件。仅提交普通文本与小型合成样本，避免忽略文件。禁止实机、抓窗、真实日志、模型、外部服务、账号及额度查询、真实 Codex 联合推理、全局测试和推送。

## 验收

python -B -m unittest discover -s tests/TASK-108 -v。至少包含正反例、边界和确定性验证，全部通过且无跳过。写 reports/TASK-108/README.md 说明复现、数量、基线、差异和未验项。交接给出命令和限制。总控负责跨模块回归。

## 进度

已完成虚拟时钟预算分析和 6 组 120 条合成对照。本卡 10 项测试通过，无跳过。仅模拟，未验证实机时延。见[报告](../reports/TASK-108/README.md)与[交接](../progress/handoffs/TASK-108.md)。
