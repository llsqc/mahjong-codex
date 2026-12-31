# TASK-080 行为基线与样本

状态 REVIEW
优先级 P0
模块 replay
依赖 -
工作树 cs-fixtures

## 目标
Python。按模块导出合成输入及预期输出，清单记录基线提交、样本数、规范化字段和已知缺口。

## 依据
contracts/、tests/、benchmarks/。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
migration/fixtures/、migration/export/、tests/TASK-080/、reports/TASK-080/、正式任务卡和 progress/handoffs/TASK-080.md。规划工作树 cs-fixtures。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
重复导出内容一致，含双赛制、赤五、副露、过期、失同步和非法动作，无真实数据。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 第一批交付
Python 对照基线 a505fbfccfe48917462103a1d20c98828f910412。只读本树 src，先核对基线差异；不引用 078 私有分支。仅合成输入、固定时间与模拟传输，导出 UTF-8 JSON 和清单，不提交被忽略的 JSONL。每例含稳定 ID、模块、输入、期望、来源及规范化规则。预期由原 Python 代码生成，已知缺口单列。覆盖基础牌效、计分、动作、状态、网页事件与参考匹配（含同牌跨巡）、决策拒绝及双源同巡对照。视觉只用结构化模拟值。报告给出两次导出比对结果、样本数及 081/082 消费说明。仅运行 python -m unittest discover -s tests/TASK-080 -v 与本卡导出命令。

## 进度
已完成 12 模块 53 条合成样本，双赛制同牌跨巡及双来源同巡均已核对。两次独立导出 13 个 JSON 文件差异 0，单卡测试 13/13 通过。仅离线模拟，待总控验收。见 [报告](../reports/TASK-080/README.md) 与 [交接](../progress/handoffs/TASK-080.md)。
