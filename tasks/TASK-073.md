# TASK-073 Akagi 普通日志增量监听

状态 DONE
优先级 P0
模块 akagi
依赖 TASK-004 TASK-006
工作树 webtail

## 目标
按用户指定的普通会话文件只读增量读取，文件身份变更与截断发 reset。只输出白名单 MJAI 与响应，去身份及 meta。 先读 [公共接口](../docs/12-web-contract.md) 与 [版本调研](../docs/11-akagi-web.md)。

## 写入范围
src/web/tail/、tests/TASK-073/、reports/TASK-073/、本卡和 progress/handoffs/TASK-073.md。其他变更交总控。

## 验收
半行、分块 UTF-8、换行、超长、重复键、畸形、路径逃逸与敏感目录拒绝、文件替换和读失败；不得消费历史建议。 仅限本卡测试，记录复现命令、环境与限制。禁止真实 Codex、账号与额度查询。

## 进度
第十五批独立工作树 .worktrees/webtail，只用合成数据和模拟客户端，不读真实日志，不调用其他同批分支。

已完成增量监听、历史隔离、换代恢复与字段清洗。本卡 15 项离线测试通过，待总控验收。见 [报告](../reports/TASK-073/README.md) 和 [交接](../progress/handoffs/TASK-073.md)。

总控离线验收通过。只读增量监听、清洗及历史隔离 15 项通过。 真实联调待 078。
