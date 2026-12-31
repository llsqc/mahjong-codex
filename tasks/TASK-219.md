# TASK-219 Akagi 日志发现与会话绑定

状态 DONE
优先级 P0
模块 state
依赖 TASK-218 TASK-084 TASK-102
工作树 cs-discover

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0-windows / WPF，核心库 net10.0，dotnet/src/App 与 dotnet/tests/App.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/state.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
按 102 Discovery 和 112 矩阵实现 218 发现接口。显式本地合成根目录内仅普通 inspector.jsonl，列脱敏候选，由用户选择，连接与轮询复核目录和文件身份，绑定代号，复用 SessionFile。

## 写入范围
相对 dotnet/src/ 的范围为 App/Runtime/Discovery/、WebStream/Discovery/。测试 dotnet/tests/App.Tests/Task219/、tests/TASK-219/，报告 reports/TASK-219/、本卡、progress/handoffs/TASK-219.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
覆盖目录/文件替换、链接或重解析、越界、拒绝访问、重名、轮换、取消。不得读取候选内容作发现，不得自动挑选、扫描默认目录或输出路径。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task219，新增测试命名含 Task219。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 补充授权
根据 218 风险，允许在 dotnet/src/WebStream/SessionFile.cs、Tail.cs 增加可选身份保护，保留旧构造。对每次重开后的实际句柄、读内容前验证预期身份，或持有防替换租约。写出 223 如何接入，测试选择后、复核后替换均无错误读取。

## 开发交接
完成合成根发现、明选绑定、实际句柄复核及断线处理。限定测试 18/18。223 需接收受保护 Tail，详见[报告](../reports/TASK-219/README.md)和[交接](../progress/handoffs/TASK-219.md)。未验实机或界面。

## 迁移线验收
已审 b1407a49d5e99779ec0b3f7660ab32691125ec27。开发树与集成树离线 Release 复验。18/18，含 218 和 HostTests 45/45。限合成普通日志，后续用受保护 Tail，未测真实权限。
