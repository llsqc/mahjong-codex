# TASK-225 正式主面板与悬浮窗接线

状态 DONE
优先级 P0
模块 ui
依赖 TASK-223 TASK-101 TASK-217
工作树 cs-liveui

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0-windows / WPF，核心库 net10.0，dotnet/src/App 与 dotnet/tests/App.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/ui.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
使用 218/223 和 101 的状态/撤销，接 V3.1 三页与独立浮窗，提供显式合成会话选择及停止，演示和联调状态隔离。客户端通过注入，未装配拒绝。

## 写入范围
相对 dotnet/src/ 的范围为 App/Runtime/Presentation/、App/App.xaml.cs、App/UI/、Desktop/MainPanel/、Desktop/Overlay/。测试 dotnet/tests/App.Tests/Task225/、tests/TASK-225/，报告 reports/TASK-225/、本卡、progress/handoffs/TASK-225.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
验证紧凑、立直、合法鸣牌、同巡分歧、他巡收缩、过期断线清除、Esc/V、复盘与换源。不编造未知，按 docs/05-workflow.md 目标窗口对照，未验视觉标候选。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task225，新增测试命名含 Task225。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 装配补充
按 3980c50 的 prototypes/desktop/index.html 与 217，参考 ../control/scratch/visual-v31/html-*-150.png，合成库只读 ../csharp/scratch/demo-v1 复制到本树，禁止运行时跨树引用。可参考 ../cs-render/scratch/window.ps1 进程限定 PrintWindow。仅本应用与离线原型窗口，不截桌面或其他应用，按 docs/05-workflow.md 保留证据、未验项和目标进程退出记录。验收人为迁移子总控。本卡负责 --synthetic-log 下的 V3.1 会话选择、停止、失焦撤销和主面板/独立浮窗联动。按 223 报告实现注入式入口，内置合成日志生产与模拟传输最终由 227 提供，禁止任意目录选择。无装配时拒绝。可用测试夹具离线验证，先作为候选，最终装配后实窗整体复验。

## 开发交接
已接 219/223 显式选择与停止、失焦撤销、三页和独立浮窗。定向复验最终两轮 10/10，150% 实窗候选与接口差异见 [报告](../reports/TASK-225/README.md) 和 [交接](../progress/handoffs/TASK-225.md)。227 待注入内置合成生产及模拟传输，未装配拒绝。最终视觉、125% 及实机均未验。

## 迁移线验收
已审 52142c46c27542b8906341e8dff99d89e26d0937。开发树与集成树离线 Release 复验。限定 10/10，集成含 223、217、206 共 48/48。复核重拍主页、浮窗及设置，组件按候选接收。最终装配与视觉待 227、228，125% 未验。
