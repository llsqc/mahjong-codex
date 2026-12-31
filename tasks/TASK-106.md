# TASK-106 网页组合故障事件库

状态 REVIEW
优先级 P0
模块 state
依赖 TASK-075 TASK-076 TASK-100 TASK-103
工作树 faultcases

## 归属

第十七批，control，integration/control 项目总控验收。规划工作树 faultcases。无迁移线依赖。

## 技术选型

仅开发侧测试与对照，Windows x64、Python 3.13 标准库，工程 tests/TASK-106/。复用卡头依赖中的公开接口或脱敏测试思路，旧源码只读。无需发布依赖。不得承担 079–099 的生产实现或修改其测试基线。

## 目标

构造双赛制同牌跨巡与重复、缺失、乱序、跨代、轮换、迟到组合故障。至少 12 组可重放合成序列，标注触发编号、预期展示或拒绝、恢复点，复用已有匹配或恢复模块验证，输出最短失败前缀。区别于 103 的压测。

## 写入范围

仅 tests/TASK-106/、reports/TASK-106/、tasks/TASK-106.md 和 progress/handoffs/TASK-106.md。不要改共享配置、父包、其他任务或管理文件。仅提交普通文本与小型合成样本，避免忽略文件。禁止实机、抓窗、真实日志、模型、外部服务、账号及额度查询、真实 Codex 联合推理、全局测试和推送。

## 验收

python -B -m unittest discover -s tests/TASK-106 -v。至少包含正反例、边界和确定性验证，全部通过且无跳过。写 reports/TASK-106/README.md 说明复现、数量、基线、差异和未验项。交接给出命令和限制。总控负责跨模块回归。

## 进度

已完成 13 种组合序列，双赛制共 26 组。逐行验证拒绝、匹配、恢复及最短失败前缀，3 项测试通过，无跳过。仅合成行与模拟响应，详见 reports/TASK-106/README.md 和 progress/handoffs/TASK-106.md，待总控复验。
