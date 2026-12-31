# TASK-222 交接

- REVIEW，dev/task-222，cs-special，基线 ea3867005bfdc09d09b9fd6a5e221606fce6a7e0。
- 双赛制动作、响应与局界对照完成。仅新增 dotnet/tests/WebFlow.Tests/Task222 下三个测试文件、tests/TASK-222 下三个 JSON、报告及本交接，更新任务卡。无生产修正、公共接口请求或遗留改动。
- Windows x64，SDK 10.0.405，Python 3.13.3。详见 [报告](../../reports/TASK-222/README.md)。命令如下。

```powershell
git status -sb
dotnet restore dotnet/tests/WebFlow.Tests/WebFlow.Tests.csproj --locked-mode --source ../csharp/scratch/packages -p:NuGetAudit=false
dotnet test dotnet/tests/WebFlow.Tests -c Release --no-restore --filter FullyQualifiedName~Task222
python scripts/manage.py check
git diff --check
```

- 定向复验 87/87，零跳过。仅合成、内存事件与模拟响应，未启动任何真实入口。未测 Tail 至 Flow、界面、真实日志、游戏、账号额度和推理。无阻塞。
- 子总控在 cs-special 先执行 git status -sb，再按上列复验、核对范围和验收。226 优先复用 streams.json 的 rows 和 accepted。windows.json 的末窗在裸事件下无绑定，只有测试显式提供动作证据时才匹配。124 的听牌座位表只作测试依据。不得将旁路证据加入生产。
