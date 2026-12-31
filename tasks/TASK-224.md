# TASK-224 五秒响应预算与降级

状态 DONE
优先级 P0
模块 decision
依赖 TASK-218 TASK-091 TASK-108
工作树 cs-budget

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0，dotnet/src/Decision 与 dotnet/tests/Decision.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/decision.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
按 108 和 091 从首次可见计时，等待参考、预热、决策、校验共享 5 秒或更短游戏期限。保留既有保护余量，提供 223/227 可使用的预算接口和脱敏原因。

## 写入范围
相对 dotnet/src/ 的范围为 Decision/Scheduler.cs、Decision/Budget/。测试 dotnet/tests/Decision.Tests/Task224/、tests/TASK-224/，报告 reports/TASK-224/、本卡、progress/handoffs/TASK-224.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
虚拟时钟检验临界前后、短时、迟到、缺或歧义参考、无合法动作、取消、超时及合法本地降级。不得重复请求、延长期限或把本地标成云端。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/Decision.Tests -c Release --no-restore --filter FullyQualifiedName~Task224，新增测试命名含 Task224。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 开发交接

完成共享绝对预算、一次提交与合法降级。定向 Release 两轮各 27/27，仅虚拟时钟与模拟客户端。旧入口保留，新增入口供 223/227 接线。匹配器原因粒度限制见[报告](../reports/TASK-224/README.md)与[交接](../progress/handoffs/TASK-224.md)。待迁移子总控复验。

## 迁移线验收
已审 f4b392bd805829053d0dabb62245b00d4b32335d。开发树与集成树离线 Release 复验。27/27，含原调度、计时与隔离 91/91。匹配空值不细分原因。待接入新预算入口。
