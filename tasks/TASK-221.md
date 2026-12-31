# TASK-221 预热复用与故障恢复

状态 DONE
优先级 P0
模块 codex
依赖 TASK-220 TASK-104
工作树 cs-warm

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0，dotnet/src/Codex 与 dotnet/tests/Codex.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/codex.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
按 104 模拟阶段和 086 约束实现显式预热、单会话复用和隔离恢复。保留每巡新上下文、已有检查、唯一决策和绝对截止。

## 写入范围
相对 dotnet/src/ 的范围为 Codex/DecisionClient.cs、Codex/Protocol.cs、Codex/Warmup/。测试 dotnet/tests/Codex.Tests/Task221/、tests/TASK-221/，报告 reports/TASK-221/、本卡、progress/handoffs/TASK-221.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
模拟冷暖、并发、退出、取消、预热失败、超时与下一巡恢复。预热零 turn，发送不明不重试，跨会话不共享，进程和句柄释放。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/Codex.Tests -c Release --no-restore --filter FullyQualifiedName~Task221，新增测试命名含 Task221。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 进度
已完成显式预热、单会话复用和故障恢复。Release 定向 29/29 通过，预热零 turn，发送不明不重发，受控子进程退出及清理完成。仅离线模拟，未接真实服务。见[报告](../reports/TASK-221/README.md)和[交接](../progress/handoffs/TASK-221.md)。

## 迁移线验收
已审 8e6813530f6667405c305688e1de673bc7d34a65。开发树与集成树离线 Release 复验。29/29，含 220 与 ClientTests 103/103。仅模拟，预热无 turn，不承诺实机延迟。
