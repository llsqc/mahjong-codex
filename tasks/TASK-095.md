# TASK-095 捕获和视觉边界

状态 REVIEW
优先级 P0
模块 vision
依赖 TASK-081 TASK-082
工作树 cs-vision

## 目标
C#。迁移已有区域映射、捕获适配、最新帧和释放逻辑，预留识别接口。

## 依据
capture、vision/regions。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
dotnet/src/Vision/、dotnet/tests/Vision.Tests/、tests/TASK-095/、reports/TASK-095/、正式任务卡和 progress/handoffs/TASK-095.md。规划工作树 cs-vision。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
仅以尺寸元数据和假帧句柄测坐标、跳帧、取消释放，真实识别不计完成。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 进度
已完成尺寸映射、窗口元数据校验、最新帧适配、区域稳定跟踪、取消释放及识别接口。仅合成尺寸和假句柄，Vision.Tests Release 两次 30/30。真实窗口、采集、图像处理和识别未验收。见[报告](../reports/TASK-095/README.md)及[交接](../progress/handoffs/TASK-095.md)。
