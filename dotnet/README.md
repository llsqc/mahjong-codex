# MahjongCodex .NET 工程
在工作树的 dotnet 目录执行，使用 Windows x64 和 SDK 10.0.405。首次还原需 NuGet 官方源。每个工作树使用独立缓存，后续可离线重复还原。
```powershell
$env:NUGET_PACKAGES = Join-Path (Resolve-Path ..).Path 'scratch/packages'
dotnet restore MahjongCodex.slnx --locked-mode --source https://api.nuget.org/v3/index.json
# 缓存齐全后用下行代替上行
dotnet restore MahjongCodex.slnx --locked-mode --force --source $env:NUGET_PACKAGES -p:NuGetAudit=false
dotnet build MahjongCodex.slnx -c Release --no-restore -m:4
python -m unittest discover -s ../tests/TASK-079 -v
dotnet test tests/Domain.Tests --no-build -c Release
```
离线还原不检查漏洞公告。测试仅按分配卡运行，后续使用 dotnet test tests/<模块>.Tests -c Release --no-restore。App 是启动即退出的 WPF 占位，096 接线。Domain 不依赖其他模块，Parity 仅供测试引用。版本集中在 Directory.Packages.props，公共引用或依赖更新由总控协调，提交受影响的锁文件。
