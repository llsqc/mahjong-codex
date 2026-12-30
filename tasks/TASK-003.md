# TASK-003 Codex 连接与延迟探针

状态 REVIEW
优先级 P0
模块 codex
依赖 TASK-002
工作树 codex

## 目标
核验本机 CLI 协议、ChatGPT 登录和常驻最小请求。先读 [模块设计](../modules/codex.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/codex_client/ 及 tests/TASK-003/、reports/TASK-003/、本卡和 progress/handoffs/TASK-003.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
模拟成功、拒绝、超时、迟到；获登录后用合成样例实测并记录模型及耗时。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
已通过离线模拟与 ChatGPT Pro 实测。gpt-6-luna 单次合成请求 2815 ms，含启动共 19219 ms。待总控验收，证据见 reports/TASK-003/README.md 与 progress/handoffs/TASK-003.md。
