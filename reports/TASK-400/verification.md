# TASK-400 合成离线存档验证

Windows x64，.NET SDK 10.0.405。仅使用本树输出与本机 feed。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear /></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Replay.Tests --configfile scratch/offline.config --source D:/MahjongCodex/scratch/feed --locked-mode -p:NuGetAudit=false
dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~MatchJournalTests
~~~

锁定还原成功。定向 10 通过、0 失败、0 跳过。覆盖无记录、重复追加与最近一场、回调拒绝、配置保持、非法引用和分数、坏记录及大小限制、写入受阻与遗留临时文件、父路径和 Windows 目录联接、文件硬链接。首次还原遇用户 NuGet 配置权限，改用隔离配置。初测用户 TEMP 父目录受限，改至本树 scratch，清理联接时先解除联接，复跑通过。

20 场 demo-v1 合成样本只读核对赛制、事件数（416–934）和四家积分（各场合计 100000）。测试以合成短序列验证协议。Save 仅做结构校验，调用方须在完整结束后传入真实冻结库对应的序号和终分。Load 只读 match-journal-v1 下编号最大的正式记录，调用方须在 validate 中用经 SHA 校验的库精确比对五项，缺档或返回 false 得 null，不自动退回历史。结构错误及检测到链接抛 InvalidDataException。参数、文件系统及回调异常透传。外层应提示无法保存或重开，并保留当前离线演示能力。

Windows 逐级固定目录句柄，拒绝重解析点，读取时检查链接数。必须提供有权限打开各级目录的本地根。未实测文件符号链接、非 Windows 平台、物理掉电、恶意并发替换、整包复盘或 UI。未启实机、真实日志、账号、推理或全局套件。
