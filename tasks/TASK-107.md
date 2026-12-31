# TASK-107 离线决策质量对比

状态 REVIEW
优先级 P1
模块 decision
依赖 TASK-055 TASK-064 TASK-100
工作树 qualitydelta

## 归属

第十七批，control，integration/control 项目总控验收。规划工作树 qualitydelta。无迁移线依赖。

## 技术选型

仅开发侧测试与对照，Windows x64、Python 3.13 标准库，工程 tests/TASK-107/。复用卡头依赖中的公开接口或脱敏测试思路，旧源码只读。无需发布依赖。不得承担 079–099 的生产实现或修改其测试基线。

## 目标

对固定合成局面和注入式模拟建议做配对比较，复用 064 的可用指标。新增按赛制和顺位分层的向听、有效进张、风险代理、顺位收益代理、参考采纳率和理由事实一致率。覆盖缺失、并列、非法及分母为零，不宣称真实胜率或真实模型表现。

## 写入范围

仅 tests/TASK-107/、reports/TASK-107/、tasks/TASK-107.md 和 progress/handoffs/TASK-107.md。不要改共享配置、父包、其他任务或管理文件。仅提交普通文本与小型合成样本，避免忽略文件。禁止实机、抓窗、真实日志、模型、外部服务、账号及额度查询、真实 Codex 联合推理、全局测试和推送。

## 验收

python -B -m unittest discover -s tests/TASK-107 -v。至少包含正反例、边界和确定性验证，全部通过且无跳过。写 reports/TASK-107/README.md 说明复现、数量、基线、差异和未验项。交接给出命令和限制。总控负责跨模块回归。

## 进度

已完成 24 个合成局面的双赛制四顺位配对对照，10 项测试通过，无跳过。见[报告](../reports/TASK-107/README.md)和[交接](../progress/handoffs/TASK-107.md)。仅模拟，待总控复验。
