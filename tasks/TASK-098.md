# TASK-098 打包与回退演练

状态 ASSIGNED
优先级 P0
模块 release
依赖 TASK-097
工作树 cs-bundle

## 目标
C# + PowerShell。制作 win-x64 内部候选目录、许可清单、独立配置和回退脚本说明。

## 依据
packaging/、docs/08-release.md。模块路径默认相对 src/。先读 AGENTS.md、docs/migration/README.md 和对应模块规格。原 Python 只读，语言分工见迁移方案。

## 写入范围
migration/package/、tests/TASK-098/、reports/TASK-098/、正式任务卡和 progress/handoffs/TASK-098.md。规划工作树 cs-bundle。公共项目文件、依赖版本、跨模块签名变更交总控协调。

## 验收
离线核对依赖，无 Python 运行时、密钥或未授权组件；隔离目录回退不覆盖用户设置。按迁移方案执行本卡限定验证，记录命令、基线、通过数、差异与未验项。仅正式分配后执行，未经单独放行不得实测、调用外部服务或发布。

## 本轮授权与限制
基线 45115ba，迁移子总控亲自开发、复验。增准 dotnet/src/App/App.xaml.cs 配置路径最小改动，便携标志隔离配置，保留原版默认行为。打包采用本机 .NET 10.0.16 x64 私有运行时，默认正式主页 20 份离线合成数据。允许启动本项目离线窗口核对模块、中文路径和退出后回退 RC3，不捕获、不启动游戏、不联网、不用真实日志、账号或推理，不发布、不推送、不启 099。其他功能暂停。
