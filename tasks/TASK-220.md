# TASK-220 Codex 标准流进程通信适配

状态 DONE
优先级 P0
模块 codex
依赖 TASK-086
工作树 cs-pipe

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0，dotnet/src/Codex 与 dotnet/tests/Codex.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/codex.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
实现现有 ISimulatedTransport 兼容的异步子进程 JSONL 适配器和受控启动描述。复用 Protocol 与 DecisionClient，启动仅显式注入，真实进程入口默认拒绝，无 shell、无命令拼接，无环境凭据复制。自建纯本地模拟子进程在 tests/TASK-220/，不得启动 Codex。

## 写入范围
相对 dotnet/src/ 的范围为 Codex/Transport/。测试 dotnet/tests/Codex.Tests/Task220/、tests/TASK-220/，报告 reports/TASK-220/、本卡、progress/handoffs/TASK-220.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
验证与现有客户端握手、正常收发、分片、非法 UTF8、超长帧、EOF、stderr 背压、取消阻塞与进程退出回收。不得记录原文或重发。给 221 留接入说明。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/Codex.Tests -c Release --no-restore --filter FullyQualifiedName~Task220，新增测试命名含 Task220。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 进度
已完成正式标准流适配、默认拒绝的启动描述和受控 C# 测试替身。定向 Release 两轮各 23/23，仅静态检查正式启动描述，未启真实服务。见[报告](../reports/TASK-220/README.md)和[交接](../progress/handoffs/TASK-220.md)。

## 迁移线验收
已审 16f099f3b17355b2b4875a510efe93beda9873a3。开发树与集成树离线 Release 复验。模拟子进程 23/23，含 086 ClientTests 74/74。正式启动描述仅静态校验，未启真实进程，未测多级进程。
