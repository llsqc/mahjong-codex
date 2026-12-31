# TASK-227 离线整体装配与验收

状态 DONE
优先级 P0
模块 control
依赖 TASK-221 TASK-224 TASK-225 TASK-226 TASK-121
工作树 cs-accept

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0-windows / WPF，核心库 net10.0，dotnet/src/App 与 dotnet/tests/App.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/control.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
装配发现、会话、预热进程、预算与展示，生产入口禁用，联调只用内置合成数据与受控模拟。按 114、121、097 验证整条链路，逐项核对缺口。

## 写入范围
相对 dotnet/src/ 的范围为 App/Runtime/Composition/、App/App.xaml.cs、App/OfflineHost.cs、WebFlow/Flow.cs（仅装配）。测试 dotnet/tests/App.Tests/Task227/、tests/TASK-227/，报告 reports/TASK-227/、本卡、progress/handoffs/TASK-227.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
复跑 20 场 140 局 1498 窗口及 226 故障，隔离注释、无重发、无过期展示，记录冷暖 P50/P95、失败和资源回收。按视觉流程实际核对 V3.1 三页、浮窗和小屏才可关闭。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task227，新增测试命名含 Task227。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 装配补充
按 3980c50 的 prototypes/desktop/index.html 与 217，参考 ../control/scratch/visual-v31/html-*-150.png，合成库只读 ../csharp/scratch/demo-v1 复制到本树，禁止运行时跨树引用。可参考 ../cs-render/scratch/window.ps1 进程限定 PrintWindow。仅本应用与离线原型窗口，不截桌面或其他应用，按 docs/05-workflow.md 保留证据、未验项和目标进程退出记录。验收人为迁移子总控。按 225、223 交接实现 ConfigureSynthetic 和内置联调，不接受用户文件或自选程序。仅应用自建隔离日志，防止重选及写入时误触其他文件，取消回收。可用进程内确定性模拟传输打包，220 受控模拟子进程另做端到端定向复验，不随包分发测试工具。示例能持续观察、多次选择、切换两种赛制，浮窗快捷键、断开清除可验。验收实际 exe，复用本地 migration/package 构建。仅真实目标窗口对比。必要界面修正另报。

## 开发交接
已接内置合成会话和模拟传输，双赛制、回放、故障、预热子进程与退出定向通过。Task227 5/5，226 27/27，220/221 限定 7/7。150% 候选实窗已核对，125% 和最终包待验。见[报告](../reports/TASK-227/README.md)及[交接](../progress/handoffs/TASK-227.md)。交迁移子总控复核，未恢复实机或真实推理。

## 迁移线验收
已审 17c4f8d6d3155b024446e92275b2774a6d5a9691。开发树与集成树离线 Release 复验。5/5，含 223、225 共 32/32。已复核 cs-accept/scratch/compare.png、floats.png 与 screens 下联调紧凑及详细窗，本机 150% 装配实窗通过，控件枚举有限、紧凑末字换行，125% 未验。包装另在 228 验收。
