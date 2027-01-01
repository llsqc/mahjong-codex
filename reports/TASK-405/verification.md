# TASK-405 离线验证

Windows x64 / .NET 10，在本树按以下命令运行。仅合成输入。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/local"
$env:DOTNET_CLI_HOME="$PWD/scratch/local"
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Replay.Tests --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false
dotnet test dotnet/tests/Replay.Tests --no-restore --filter "FullyQualifiedName~PracticeJournal|FullyQualifiedName~PracticeReviewTests"
~~~

锁定还原通过。原有 11 项加首轮新增 6 项全部通过。一级经 features 补充授权 RenderChinese 后新增两项，最终 19 通过、0 失败、0 跳过。SDK 首次提示工具路径与工作负载验证，测试宿主使用默认临时目录，未更新 SDK 或依赖。

- PracticeDetail 增加可空 MissReason。空时不写，旧 v2 缺字段读为 null。未匹配只收 null、repeated_early、no_window、no_match。已匹配含过期和未显示均只收 null。拒绝无效写入，重新计算摘要后仍隔离非法原因槽。
- Render 仅 ASCII，14 张牌面占 70 列。MAN、PIN、SOU、WND、DRG 分别代表万、筒、索、风、三元。5* 为赤五。P、S、B 为实际、建议和相同。RenderChinese 同参，汉字占两列时牌面共 71 列，使用万筒索字、东南西北白发中、赤五与实荐同。
- 按输入顺序保留每张牌，代码精确匹配，实际和建议各只标第一张，同码合标。无法区分同码实体。空手牌返回缺失说明，未找到目标在图例说明。超过 14 张拒绝，非法牌码按 Domain.Tile 抛 ContractException。纯字符串，不访问终端或读取真实数据。
- 未验控制台字体、实际窗口、一级装配、整包、实机或真实日志。中文终端需支持普通简体中文及双列汉字，其他环境可用 Render。
