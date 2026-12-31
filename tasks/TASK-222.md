# TASK-222 特殊动作及双赛制对照

状态 DONE
优先级 P0
模块 math
依赖 TASK-087 TASK-089 TASK-092 TASK-100 TASK-105
工作树 cs-special

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0，dotnet/src/WebFlow 与 dotnet/tests/WebFlow.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/math.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
按 100、105、118、122–125 和 087/089/092 对东风及半庄核对吃碰、明暗加杠、岭上、立直、抢杠和、荣和、自摸、过、赤五、流局连庄及延长边界。给 226 留可复用合成事件和逐例期望。

## 写入范围
相对 dotnet/src/ 的范围为 WebMatch/Mjai.cs、WebMatch/Matcher.cs、GameState/Transitions.cs、Scoring/Moves.cs（仅有失败证据的最小修正）。测试 dotnet/tests/WebFlow.Tests/Task222/、tests/TASK-222/，报告 reports/TASK-222/、本卡、progress/handoffs/TASK-222.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
逐项列 Python 只读预期、C# 实际和差异，断言动作、消耗/目标、状态及拒绝非法证据，不能把裸牌谱当建议。缺公共修改权限先报告。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/WebFlow.Tests -c Release --no-restore --filter FullyQualifiedName~Task222，新增测试命名含 Task222。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 开发记录
双赛制定向复验 87/87，含 22 个动作窗、23 组复杂快照、18 个片段、16 场整局及响应和局界补例。无生产差异修正。226 复用说明见[报告](../reports/TASK-222/README.md)和[交接](../progress/handoffs/TASK-222.md)。仅合成，待子总控验收。

## 迁移线验收
已审 a2f6bfb1a9d4a1e8588504465dba6a21c803ddd8。开发树与集成树离线 Release 复验。87/87，含 FlowTests 107/107。使用合成支付向量，不推断对手暗手，不代替全番符验证。
