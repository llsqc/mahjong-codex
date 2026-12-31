# TASK-094 设置与桌面外壳

状态 REVIEW
优先级 P0
模块 ui
依赖 TASK-081 TASK-082
工作树 cs-shell

## 目标
C#。WPF 设置、悬浮窗、调度器、窗口生命周期及只读展示模型。

## 依据
settings、overlay。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Desktop/、dotnet/tests/Desktop.Tests/、tests/TASK-094/、reports/TASK-094/、正式任务卡和 progress/handoffs/TASK-094.md。规划工作树 cs-shell。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
离线测默认值、失焦清除、版本过期、退出释放，窗口实测留至 099。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
设置、WPF 外壳、调度与只读展示模型完成。离线 Release 29/29，WPF 仅编译。窗口实测留 099，宿主接线留 096。见[报告](../reports/TASK-094/README.md)和[交接](../progress/handoffs/TASK-094.md)。
