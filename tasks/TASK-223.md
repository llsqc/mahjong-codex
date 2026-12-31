# TASK-223 实时牌局生命周期

状态 DONE
优先级 P0
模块 control
依赖 TASK-219 TASK-093
工作树 cs-lifecycle

## 归属与技术选型
第二十二批，C# 迁移线 integration/csharp 子总控验收。C# 生产功能与测试，Windows x64，net10.0-windows / WPF，核心库 net10.0，dotnet/src/App 与 dotnet/tests/App.Tests。Python 仅只读对照，无新增依赖。先读 docs/migration/gaps-218.md、modules/control.md、docs/12-web-contract.md 和相关卡。基准 353ff57 含 d9c1f49，按当前开发树已验前置实施。

## 目标
接 218/219、OfflineHost 与 Flow，实现显式绑定、非阻塞持续读取、取消切桌、轮换重同步、可信开局与局终。仅注入客户端，不依赖预热实现。

## 写入范围
相对 dotnet/src/ 的范围为 App/Runtime/Sessions/、App/OfflineHost.cs、WebFlow/Flow.cs（仅生命周期）。测试 dotnet/tests/App.Tests/Task223/、tests/TASK-223/，报告 reports/TASK-223/、本卡、progress/handoffs/TASK-223.md。公共签名、工程文件、依赖与越界修正由子总控协调。旧 src、样本、其他卡、总表和共享规则只读。

## 验收
历史仅重建、反复启停、乱序、同巡换场、延迟响应、异常重连、跨代清空、关闭释放。时钟可控，不添加系统任务。

仅分配后改 ACTIVE。用本地 ../csharp/scratch/packages 锁定还原，禁联网。定向 dotnet test dotnet/tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task223，新增测试命名含 Task223。记录实际命令、差异和未验项，交接 REVIEW 前 python scripts/manage.py check 和 git diff --check，限本卡提交。
仅合成与模拟子进程。禁止真实日志、自动扫描、账号额度、真实 Codex 或 Akagi、真实推理、游戏、抓窗、外部服务、计划任务、全局测试、发布推送和 099。视觉仅 225、227、228 按 AGENTS.md 对本应用与离线原型目标窗口，禁截桌面。禁止提交产物。

## 装配补充
219、221、224 已验收。必须以 SyntheticDiscovery.OpenTail 保护实际打开身份，允许 Flow 新增 Tail 构造，不能重新按路径创建。按 224 报告在新链路接预算、交付前复核，保留旧入口；允许在上述卡内文件接 221 显式预热，仅模拟，启动不等待外部。匹配缺失和歧义统一显示未确认。提供 225/227 可运行的装配示例。

## 开发交接
已完成 218 会话、219 受保护读取、221 可选预热及 224 预算接线，保留原入口。合成与内存模拟定向复验最终两轮各 17/17。无实机或视觉结论。225/227 装配与边界见[报告](../reports/TASK-223/README.md)和[交接](../progress/handoffs/TASK-223.md)。待迁移子总控复验。

## 迁移线验收
已审 9c25958d3778bace7aa160ee5a87ade211d3ec52。开发树与集成树离线 Release 复验。定向 17/17，App 生命周期及宿主 62/62，WebFlow 226 和 FlowTests 47/47。仅模拟，视觉待验。
