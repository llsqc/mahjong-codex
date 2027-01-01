# TASK-403 练习桌独立复盘验证

Windows x64，.NET SDK 10.0.405，仅使用本卡合成舍牌。工作树根执行以下命令。跨进程探针引用前一个测试构建的 Debug Replay 输出，运行顺序不可颠倒。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/local"
$env:DOTNET_CLI_HOME="$PWD/scratch/local"
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Replay.Tests --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false
dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~PracticeJournalTests
dotnet restore tests/TASK-403 --artifacts-path scratch/probe403 --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false
dotnet build tests/TASK-403 --artifacts-path scratch/probe403 --no-restore
$id=[guid]::NewGuid().ToString("N")
dotnet scratch/probe403/bin/Probe/debug/Probe.dll write $id
dotnet scratch/probe403/bin/Probe/debug/Probe.dll read $id
~~~

锁定还原成功。定向测试 6 通过、0 失败、0 跳过。覆盖双赛制、跳局、参考与摸切差别、空值、非法牌码、手数、乱序、旧档隔离、坏槽、错槽、临时文件、超长、版本、缺失或重复字段、越界路径、目录联接、硬链接和并发追加。测试宿主提示 VSTEST_ARTIFACTS_DIRECTORY 未设置并使用默认临时目录。两次独立 dotnet 调用均 PASS，运行号 7af3f8012b454d9cbcabe570f663bf79，跨进程重读逐项一致。

## 约定与限制

- PracticeJournal 仅在 Windows 本地可写根下创建 practice-journal-v1。调用方确认成功 end_game 后提交。仅 east_only / hanchan，1..256 局，1..4096 条；局号不降且不超过总局数，允许跳局，正序号严格递增。使用 Domain.Tile 校验，赤五为 0m、0p、0s。无参考时两个参考字段均为 null。
- 槽名为 16 位正整数加 .mcj。每槽最多 1 MiB，UTF-8 JSON 包含 Version=1、Slot、Game，末尾附前述内容的 32 字节 SHA-256。摘要用于检测损坏，不能证明来源。严格拒绝未知、重复、缺失字段及槽号错配。使用同目录独占临时文件，刷新后无覆盖移动，竞争同槽最多重试 8 次。已存在的坏槽占号，不覆盖。
- History 仅返回有效原槽倒序。Open 对无效、缺失、损坏、不可读及链接槽返回 null。根路径禁止父级穿越、网络路径和重解析点，沿用本项目 Windows 逐级固定句柄与硬链接检查方式。上级目录需可打开。非法游戏抛 InvalidDataException，空参数与文件系统异常透传。
- 未测实机、真实数据、跨线装配、整包、文件符号链接、恶意并发替换及物理掉电。无外部依赖或共享改动。
