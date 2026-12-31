# TASK-218 正式运行模式与共享接口

状态 DONE
优先级 P0
模块 control
依赖 TASK-096 TASK-217 TASK-098
工作树 cs-modes

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0-windows / WPF，核心库 net10.0，dotnet/src/App 与 dotnet/tests/App.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/control.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
在既有 ShowPlayback/ShowAssistantAsync 上分出演示、显式离线合成日志联调、真实禁用。冻结 App 层可注入发现与绑定、会话生命周期、单调时钟/撤销/展示事件、传输工厂接口。复用 TableSession、DecisionKey、DesktopSession 与已有传输，写出 219/223/225 装配示例。未装配时拒绝联调，不能回落到真实目录。

## 写入范围
相对 dotnet/src/ 的范围为 App/Runtime/Contracts/、App/Runtime/Modes/、App/App.xaml.cs（仅启动模式路由）。测试 dotnet/tests/App.Tests/Task218/、tests/TASK-218/，报告 reports/TASK-218/、本卡、progress/handoffs/TASK-218.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
无参数、未知参数、缺 demo-v1、便携配置、未授权真实源、模拟切换和取消，默认正式主页与回退不变。不得预写实现或新增占位 UI。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task218，新增测试命名含 Task218。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 开发交接

已接启动路由并冻结 App 注入边界。显式 --synthetic-log 未装配拒绝，无参数沿用 R2。离线定向 10/10，未启窗或实测。见[报告与装配示例](../reports/TASK-218/README.md)和[交接](../progress/handoffs/TASK-218.md)。

## 迁移线验收
已审 1e42516a9b410b82e1e06ac204d4b8844139b091。开发树与集成树离线 Release 复验。Task218 10/10，集成含 209、217 共 12/12。真实禁用，合成入口待装配，界面待验。
