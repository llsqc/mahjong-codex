# TASK-109 配置异常与降级验收矩阵

状态 REVIEW
优先级 P1
模块 ui
依赖 TASK-052 TASK-101 TASK-102 TASK-104
工作树 configmatrix

## 归属

第十七批，control，integration/control 项目总控验收。规划工作树 configmatrix。无迁移线依赖。

## 技术选型

仅开发侧测试与对照，Windows x64、Python 3.13 标准库，工程 tests/TASK-109/。复用卡头依赖中的公开接口或脱敏测试思路，旧源码只读。无需发布依赖。不得承担 079–099 的生产实现或修改其测试基线。

## 目标

编写可机读的用户场景验收矩阵和校验器。覆盖首次启动、迁移、损坏、路径变更、网页 logs 与模型路径分离、断连、无额度和模型缺失。至少 16 例，标明用户提示、可选恢复、禁止行为和未验证项。测试矛盾与缺字段，不实现设置界面或修改真实配置。

## 写入范围

仅 tests/TASK-109/、reports/TASK-109/、tasks/TASK-109.md 和 progress/handoffs/TASK-109.md。不要改共享配置、父包、其他任务或管理文件。仅提交普通文本与小型合成样本，避免忽略文件。禁止实机、抓窗、真实日志、模型、外部服务、账号及额度查询、真实 Codex 联合推理、全局测试和推送。

## 验收

python -B -m unittest discover -s tests/TASK-109 -v。至少包含正反例、边界和确定性验证，全部通过且无跳过。写 reports/TASK-109/README.md 说明复现、数量、基线、差异和未验项。交接给出命令和限制。总控负责跨模块回归。

## 进度

已完成 22 例合成矩阵及校验器，8 项测试通过，无跳过。9 例对照内存配置读取，其余为规则校验。详见 reports/TASK-109/README.md 和 progress/handoffs/TASK-109.md，待总控复验。
