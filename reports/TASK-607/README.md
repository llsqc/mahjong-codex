# TASK-607 局间直接恢复

Windows x64、.NET 10，使用本机锁定源。在 between607 工作树根运行。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
New-Item -ItemType Directory -Force scratch/appdata,scratch/packages | Out-Null
$env:APPDATA="$PWD/scratch/appdata"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/WebFlow.Tests --configfile scratch/offline.config --locked-mode -p:NuGetAudit=false
dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter 'FullyQualifiedName~Task607|FullyQualifiedName~Task606'
dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter 'FullyQualifiedName~Task607|FullyQualifiedName~Task606|FullyQualifiedName~Task602|FullyQualifiedName~Task603|FullyQualifiedName~Task604|FullyQualifiedName~WebFlow.Tests.FlowTests'
python -B scripts/manage.py check
git diff --check
~~~

- 本卡 24 项和 606 的 14 项合计 38 通过。含旧练习流和模拟回归共 94 通过，零失败、零跳过。包含 70 摸荒牌、同分连庄与轮庄、东四转南一、接受立直后扣棒与供托、和牌、终局、换座与缺证冲突、短局伪荒牌、响应隔离及全场重发。
- 另在本树用临时测试 dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter FullyQualifiedName~Supplied "-p:CustomAfterMicrosoftCommonTargets=$PWD/scratch/check.targets" 读取路线提供的合成 sample607/inspector.jsonl。按行生成 WebRow，使用 PracticeBoundary 和 PracticeFlow，开启 PracticeOperations，东风、半庄两项通过。291 行中 146、147 被隔离，唯有 148 的直接东二局首被标记，完成两局，恢复一次。临时测试不入库。

## 接口和边界

每个已投影的同源流独用 PracticeBoundary。沿用 Session 的 Forward、Remember、Muted、Recoveries 调用顺序，仅对下游接受的 MJAI 事件调用 Remember。BetweenHandsResume 仅在 Forward 返回 true 且本次为直接下一局局首时为真，下次 Forward 复位。局间响应不转发，不保留缓存。恢复后仍需新鲜触发解除静默。分歧抛 InvalidDataException，须终止该流。

严格全场前缀优先。直接恢复仅在已接受 end_kyoku 后同座 start_game 紧接下一局或终局，可穿插被丢弃的响应。上一局须有单一、可核验的结算分数或增减，两者并存时必须一致。立直棒从 reach_accepted 扣除并核对提供的字段。和牌校验付款方向与供托，荒牌要求 70 摸和末次舍牌，以非实时 Tracker 回放上一局及 TileMath 复核本人听牌，零增减据此区分四家全听和无人听牌。直接终局要有四家分数并与结算一致，若有终局增减须为零。多响、途中流局和其余欠证情形拒绝直接恢复，原全场重放仍可使用。

仅验证合成事件。未改 tools 或测试真实源、界面、推理、跨线装配、早到响应补配和整包。未测高负载恢复耗时。
