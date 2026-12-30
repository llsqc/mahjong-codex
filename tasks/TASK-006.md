# TASK-006 项目依赖与测试入口

状态 DONE
优先级 P0
模块 control
依赖 TASK-002
工作树 env

## 目标
根据探针结果确定 Python 版本与依赖分组，建立隔离安装流程。先读 [模块设计](../modules/control.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
pyproject.toml scripts/ 及 tests/TASK-006/、reports/TASK-006/、本卡和 progress/handoffs/TASK-006.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
干净环境可安装并跑发现测试，记录 Windows 版本及依赖锁定结果。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
第二批独立开发，工作树 .worktrees/env 。总控授权该卡内文件，包括其列出的配置或契约文件。保留管理脚本与旧样例兼容性。

已完成 Windows x64 Python 3.13 隔离安装、依赖锁和跨任务测试入口。两环境各 10 项通过，目录包冒烟通过。缺上游依赖，Rust 未跑。见 [报告](../reports/TASK-006/README.md) 和 [交接](../progress/handoffs/TASK-006.md)。

总控验收通过。Windows 依赖锁与测试入口，主线补跑 Rust 通过。
