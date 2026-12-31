# TASK-079 工程与依赖基线

状态 ASSIGNED
优先级 P0
模块 control
依赖 -
工作树 cs-build

## 目标
C#。固定 SDK 与依赖版本，建立解决方案、模块空项目、项目引用、测试项目、忽略规则及离线构建说明。

## 依据
pyproject.toml、packaging/。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/ 工程骨架、tests/TASK-079/、reports/TASK-079/、正式任务卡和 progress/handoffs/TASK-079.md。规划工作树 cs-build。工程初始化由总控执行，含根目录 .gitignore 的必要条目。

## 验收
干净还原后按项目构建，检查引用无环，核心不引用 WPF 或外部进程实现。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。
