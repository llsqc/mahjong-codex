# TASK-404 练习复盘版本兼容测试

Windows x64，SDK 10.0.405。本树只用合成记录，未接触真实日志或存档。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/local"
$env:DOTNET_CLI_HOME="$PWD/scratch/local"
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Replay.Tests --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false
dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~PracticeJournal
~~~

锁定还原通过。先跑旧测试 6/6，加入新测试后共 11 通过、0 失败、0 跳过。新项覆盖双版本同目录与旧 JSON 字节、跳局与过期参考、空显示、手牌和局况上限、无匹配时序、非法字段、摘要正确但内容错误的槽位隔离及 4096 条舍牌往返。测试宿主提示 VSTEST_ARTIFACTS_DIRECTORY 未设置，回退临时目录。未测试跨线装配、整包、掉电、恶意并发替换与实机。

## 约定

- 保留旧构造及 practice-journal-v1 目录。两数组均空引用且 Self、Recoveries 为默认 0 才写旧版，防止悄然丢弃额外信息。两数组齐备写 v2，必填字段包括显式 null。保留 256 局和 4096 条上限、16 位槽号和 SHA-256 摘要。v1 保持 1 MiB，v2 扩至 2 MiB 以容纳满量手牌和局况。无效输入 InvalidDataException，单槽错误返回 null 并从历史隔离。
- 使用 Tracker 的 5 秒时限。匹配与可空首显按顺序位于 0..4999 且不晚于舍牌，已有匹配时 ThinkMs 达 5000 则 Expired 为真，未匹配时两时延为空且不过期。手牌非空且给出 Draw 时须包含该摸牌。仅保存提交的本人证据，不推算缺失手牌或判断终局。一级负责确认完赛和可信参考。
- 新旧文件均沿用原目录句柄、链接检查、临时文件刷新和无覆盖移动。摘要检测损坏，不认证来源。无新增依赖。
