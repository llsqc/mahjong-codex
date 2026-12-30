# TASK-006 项目依赖与测试入口

状态 TODO
优先级 P0
模块 control
依赖 TASK-002
工作树 -

## 目标
根据探针结果确定 Python 版本与依赖分组，建立隔离安装流程。先读 [模块设计](../modules/control.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
pyproject.toml scripts/ 及 tests/TASK-006/、reports/TASK-006/、本卡和 progress/handoffs/TASK-006.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
干净环境可安装并跑发现测试，记录 Windows 版本及依赖锁定结果。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
尚未开始。依赖全部合入并验收后方可分配。
