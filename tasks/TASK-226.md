# TASK-226 复杂合成日志回放

状态 DONE
优先级 P0
模块 replay
依赖 TASK-222 TASK-103 TASK-106
工作树 cs-longlog

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 回归测试，Windows x64，net10.0，dotnet/src/WebFlow 与 dotnet/tests/WebFlow.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/replay.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
复用 222、103、106、122–125 组织临时合成 inspector.jsonl，走真实 C# Tail 到 Flow 加模拟客户端，导出可供 227 复用的场景。

## 写入范围
相对 dotnet/src/ 的范围为 无生产改动，仅下述测试与报告。测试 dotnet/tests/WebFlow.Tests/Task226/、tests/TASK-226/，报告 reports/TASK-226/、本卡、progress/handoffs/TASK-226.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
双赛制连续多局、提前/迟到/重复反应、断序、半行、文件替换、时钟回退、缺失与恢复。核对决策次数、旧建议零显示、句柄和积压，不改 117。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/WebFlow.Tests -c Release --no-restore --filter FullyQualifiedName~Task226，新增测试命名含 Task226。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 开发进度
已完成 16 场 113 局、10785 个原事件的连续合成回放和双赛制故障恢复。27 项定向测试通过，零跳过，旧建议零次。3 个缺立直按钮证据的首摸保持静默。227 可复用 tests/TASK-226/ 下两份场景清单。复现、差异和未验范围见 reports/TASK-226/README.md 及 progress/handoffs/TASK-226.md，待子总控复验。

## 迁移线验收
已审 438b81f50c381989b6c4b3a62de11fc6c3c2edc6。开发树与集成树离线 Release 复验。27/27，含 Task222 和 FlowTests 134/134。113 局中三处首摸缺按钮证据保持静默，旧建议零次。
