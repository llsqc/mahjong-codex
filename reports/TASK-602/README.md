# TASK-602 练习桌纯事件处理

Windows x64，.NET 10，dev/task-602。以下命令在独立开发树根执行。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
New-Item -ItemType Directory -Force scratch/appdata,scratch/packages | Out-Null
$env:APPDATA="$PWD/scratch/appdata"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/WebFlow.Tests --configfile scratch/offline.config --locked-mode -p:NuGetAudit=false
dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter FullyQualifiedName~Task602
python -B scripts/manage.py check
git diff --check
~~~

12 项通过、0 失败、0 跳过。覆盖两赛制双局、非零本人座位、重复序号、他家舍牌过滤、同牌手切与摸切、早到与迟到、跨局旧响应、非法动作、5 秒到期、历史开局重放、合法结算、提前结束、跳号、重置与恢复、非法赛制。初版夹具未形成完整合法窗口，调整为参考已有 match 合成牌型并显式断言窗口后通过。

可复用 dotnet/tests/WebFlow.Tests/Task602/PracticeFixture.cs，仅依赖 Domain 和标准库。new PracticeFixture { Self = 2 } 实现 IClock，Game() 枚举 8 行 WebRow，第 4 行建议赤五万手切，第 5 行本人摸切一万，第 8 行合法结束。按序逐行 Feed。

单消费者串行调用。Guard 保留去重与时间证据，按开局时间戳和座位阻止重放。Tracker 验证状态，Matcher 绑定参考，跨局早于本局开局时间戳的响应不参与绑定。建议按单调时钟到期，任何实际事件推进撤销。只在本人舍牌前仍有效且含舍牌信息时记录参考。完成后在下次可信开局前消费 Plays。未做文件、显示、跨线装配、真实日志、实机和推理验证。
