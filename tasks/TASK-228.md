# TASK-228 便携 EXE 离线交付

状态 DONE
优先级 P0
模块 release
依赖 TASK-227 TASK-098 TASK-113
工作树 cs-portable

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。交付工具 PowerShell + .NET SDK，Windows x64，net10.0-windows / WPF，核心库 net10.0，dotnet/src/App 与 dotnet/tests/App.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/release.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
复用 R2 独立构建、私有运行时和回退，在 scratch 新名生成 win-x64 EXE 目录 ZIP。默认 V3.1 20 场，合成联调显式可用，真实入口禁用，无 Python、测试工具、凭据或模型。

## 写入范围
相对 dotnet/src/ 的范围为 无生产源改动，另准 migration/package/ 下构建与复验脚本。测试 dotnet/tests/App.Tests/Task228/、tests/TASK-228/，报告 reports/TASK-228/、本卡、progress/handoffs/TASK-228.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
复核全量哈希、许可、宿主搜索、无调试路径、中文路径、配置隔离、私有模块、正常退出回退和交付版视觉。旧 R2 与 RC3 保持原哈希，净机未测注明。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task228，新增测试命名含 Task228。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 装配补充
按 3980c50 的 prototypes/desktop/index.html 与 217，参考 ../control/scratch/visual-v31/html-*-150.png，合成库只读 ../csharp/scratch/demo-v1 复制到本树，禁止运行时跨树引用。可参考 ../cs-render/scratch/window.ps1 进程限定 PrintWindow。仅本应用与离线原型窗口，不截桌面或其他应用，按 docs/05-workflow.md 保留证据、未验项和目标进程退出记录。验收人为迁移子总控。直接复用 R2 隔离构建，候选新名 MahjongCodex-V31-Portable-win-x64-228，使用本地 ../csharp/scratch/packages 的绝对路径。可参考 ../cs-accept/scratch/ui.ps1 和 window.ps1 仅按路径 PID 定位，先读脚本并在自己树 scratch 适配。默认、--synthetic-log 需解压后实启，复验截图布局及联调。复用 tests/TASK-098/Verify.ps1、../cs-render/scratch/MahjongCodex-V31-win-x64-217rc3.zip，程序已授权仅本项目离线。测试可用 PowerShell 代替无关 xUnit。明确解压和启动方法、模拟边界、产物及证据位置。

## 开发交接
已完成独立 ZIP、全量校验、中文路径双模式实启、配置隔离、私有模块及 RC3 回退。150% 对照见 [报告](../reports/TASK-228/README.md)，净机、125% 未测，交迁移子总控复核。无生产改动。

## 迁移线验收
已审 097db54265e8669362f7fa92788c7b33444fbf9e。开发树与集成树离线 Release 复验。独立双模式启动、配置与回退通过，同源重建 523 项零差异，正式 ZIP 0F625760，截图对照及边界见报告。仅本机 150%，未验净机或实机。
