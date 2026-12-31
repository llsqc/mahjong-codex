# TASK-085 交接

- REVIEW，dev/task-085，cs-worker，基线 677a114。交付提交用 git log -1 --oneline -- progress/handoffs/TASK-085.md 定位。
- dotnet/src/Akagi 的 LocalWorker.cs、Protocol.cs，dotnet/tests/Akagi.Tests/WorkerTests.cs，任务卡、报告及本交接。无另留文件，未改公共工程、依赖、锁文件或看板。
- 复用 081 ILocalWorker、082 Fixtures、ParityAssert、ManualClock。Windows .NET 10.0.405，本树离线锁定还原，dotnet 目录运行 dotnet test tests/Akagi.Tests --no-restore -c Release 两遍各 27/27。080 双赛制合成样本 2 例，模拟帧和参考无未解释差异。详细命令、协议版本、错误处理和限制见[报告](../../reports/TASK-085/README.md)。
- 无本卡阻塞。仅内存假进程，未启动真实 worker、推理、访问实机、真实日志、网络或账号额度，未跑全局测试或发布。真实管道、模型、性能与应用接线均未验。
- 恢复目录 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-worker，先 git status -sb。请子总控复验后合入。无需改公共签名。请向 089/095/096 传达，组装 LocalWorker 需按 DecisionKey 注入开局 State 和有序标记，见报告 ReplayContext。缺失时禁止启用本地参考。网页仍只走匹配参考。

## C# 路线验收 DONE
审核 a00cc303，开发树与集成树分别复验。Akagi Release 27/27，仅限任务卡范围。 仅离线，无实机或云端验证。
