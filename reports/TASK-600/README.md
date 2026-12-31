# TASK-600 冻结合成事件源定向测试

Windows x64，.NET SDK 10.0.405，net10.0，分支 dev/task-600。测试仅使用第 23 批允许的 demo-v1 合成库及本树副本。初次还原因默认 NuGet 配置访问受限而失败，改用树内隔离目录和单一本机源后成功。

## 复现

在本树根用 PowerShell。首次执行建立本地联接，复跑前核对目标。临时产物仅放在忽略的 scratch。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/appdata"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
$env:TASK600_DEMO='D:/MahjongCodex/scratch/demo-v1'
New-Item -ItemType Directory -Force scratch/link-target/demo-v1
Copy-Item "$env:TASK600_DEMO/demo-01.json" scratch/link-target/demo-v1
if (!(Test-Path scratch/link)) { New-Item -ItemType Junction -Path scratch/link -Target "$PWD/scratch/link-target" }
$env:TASK600_LINK="$PWD/scratch/link/demo-v1"
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/WebStream.Tests --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false
dotnet test dotnet/tests/WebStream.Tests --no-restore --filter FullyQualifiedName~FrozenRowsTests -p:NuGetAudit=false
python scripts/manage.py check
git diff --check
~~~

## 结果

- 完整夹具 13 通过，0 失败，0 跳过。20 场共 13,826 条，逐条与 ReplayIndex 的事件包装对比，检查序号、类型、epoch、Live、每次读取时钟及旁注隔离。
- 仅有一场也能读取。首次枚举前取消及途中取消均停止。8 组非规范 ID、错误目录、父级跳转、UNC、硬链接、父目录联接、尾部附空格、错场替换、超长及缺失均被拒绝。拒绝坏文件不读时钟。
- 另清空 TASK600_DEMO 和 TASK600_LINK，在本树无 scratch/demo-v1 条件下用同过滤器加 --no-build 重跑，9 通过、4 显式跳过。未指定 TASK600_DEMO 且默认库不存在时跳过 3 项，未指定 TASK600_LINK 时跳过联接项。路线验收要求完整夹具零跳过。
- 复用 SessionFile 的 Windows 目录固定和句柄检查，冻结摘要按 App/DemoLibrary/Manifest.cs 顺序保存在 WebStream，避免引用 App。更换库须同步核对这两处。只解析通过摘要的单场，按枚举生成当前事件。
- 未做非 Windows、并发替换压力、UI、跨路线装配及实机验证。无真实日志、推理、账号或额度访问。
