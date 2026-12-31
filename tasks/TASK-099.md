# TASK-099 实机与切换评审

状态 TODO
优先级 P0
模块 control
依赖 TASK-098
工作树 -

## 目标
总控。按网页、桌面、引擎、云端、Steam、净机分项登记许可与真实证据，作出逐模式启用决定。

## 依据
progress/STATUS.md、原验收卡。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
migration/acceptance/、tests/TASK-099/、reports/TASK-099/、正式任务卡和 progress/handoffs/TASK-099.md。规划工作树 cs-review。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
缺少许可或必需证据保持阻塞，未验模式关闭，交付前复核旧卡映射及回退记录，不自动发布。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。
