# TASK-604 合成未匹配原因

在 miss604 树根，使用 .NET 10 和本机离线源。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
New-Item -ItemType Directory -Force scratch/appdata,scratch/packages | Out-Null
$env:APPDATA="$PWD/scratch/appdata"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
foreach($p in 'WebMatch','WebFlow'){dotnet restore "dotnet/tests/$p.Tests" --configfile scratch/offline.config --locked-mode -p:NuGetAudit=false}
dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter 'FullyQualifiedName~Task604|FullyQualifiedName~Task603|FullyQualifiedName~Task602'
dotnet test dotnet/tests/WebMatch.Tests --no-restore
python -B scripts/manage.py check
git diff --check
~~~

WebFlow 36 项、WebMatch 48 项全部通过，0 失败、0 跳过。新增 12 项。补充同局多巡夹具时曾因反复打出九索超出四张导致失同步，改用各座不同牌值后通过。603 原记录相等断言仅补五处 MissReason 预期。

Matcher.RepeatedEarly 仅标记当前 Feed 中被拒的重复摸牌早响应。先到的未解决响应另存最多 32 个触发与座位的时间信息，仅用于诊断，沿用 500ms 等待限制，下一事件或取消即清空。PracticeFlow 当前巡累计此标记，合法匹配优先并保持 null，含过期未显示。无合法窗口为 no_window，其余未匹配为 no_match 或 repeated_early。不改变匹配门槛和原构造。

同局重复摸南时间戳提前 2ms，覆盖先到和后到、前巡有无绑定；另测首次提前、合法重复、后续新鲜回复、异座、过期、清理、恢复。仅限合成，未验证实机、真实日志或存档、界面、推理、跨线装配。
