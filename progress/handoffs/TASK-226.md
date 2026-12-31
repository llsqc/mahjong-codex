# TASK-226 交接

- REVIEW，dev/task-226，cs-longlog，基线 ae6e91c9843ac325b8c24bca663461582e78f100。
- dotnet/tests/WebFlow.Tests/Task226/Replay.cs、Faults.cs 实现双赛制连续回放和故障恢复。tests/TASK-226/matches.json、steps.json 供 227 只读复用。其余为任务卡、本交接和 reports/TASK-226/README.md。无共享接口变更或待提交产物。
- Windows x64 .NET 10.0.405，仅合成临时文件与内存客户端。27 项通过，零跳过。16 场 113 局 10785 原事件，首摸 110 次展示，另 3 处缺立直按钮证据按静默验收。全套 12 次受控取消，旧建议零次。报告含首轮差异、断序层次、文件句柄与积压证据。
- 从 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-longlog 打开，第一条运行 git status -sb，再按下列命令复验。

```powershell
dotnet restore dotnet/tests/WebFlow.Tests/WebFlow.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/WebFlow.Tests -c Release --no-restore --filter FullyQualifiedName~Task226
python scripts/manage.py check
git diff --check
git diff --cached --check
```

未测真实入口、服务、账号额度、推理、游戏、视觉、进程级长期资源曲线。无阻塞。请迁移子总控复验后按线验收，227 按报告分批写入，先开空文件，避免整场成为历史或被同批后续事件撤销。保留 117 和暂停项。
