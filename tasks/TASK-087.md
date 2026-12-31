# TASK-087 规则和计分

状态 REVIEW
优先级 P0
模块 math
依赖 TASK-083
工作树 cs-score

## 目标
C#。迁移赛制、合法动作、牌形、役种和计分。

## 依据
rules、mahjong/scoring、actions。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Scoring/、dotnet/tests/Scoring.Tests/、tests/TASK-087/、reports/TASK-087/、正式任务卡和 progress/handoffs/TASK-087.md。规划工作树 cs-score。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
东风与半庄、连庄、鸣牌、立直、和牌边界及非法动作集合逐例一致。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已实现 IRules、赛制推进和单家计分。限定 Release 两轮各 66/66，080 规则、动作和计分共 14 条对照一致。见[报告](../reports/TASK-087/README.md)与[交接](../progress/handoffs/TASK-087.md)。仅合成验证，待子总控复验。
