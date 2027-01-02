# TASK-417 逐巡复盘标题复验

原卡起点 7803cc61388e10bb66529ef51296acc9103fc38a。生产 1c8130977ab71191b6eef9ac960fcbb77f32eb3c，探针 884d9112799e7030ba8f1c5c4234cc4f64520b09。继续使用现有 .NET 10 WPF 的 QuantityPanel。PracticeNavigation 仅对标题调用 TrackReviewTitle，把最后一个计数的测量范围延至“不同”的末字。实际出现跨行时再测量，无固定分歧数、窗口宽度或换行符。标题文字、字号29、粗体、数据和筛选逻辑未改。

## 对照

实际 ClientPages 的逐巡复盘页，用正式存档接口写两份合成数据。第一份4次舍牌、3次有参考、2次分歧，切第一局“仅看分歧”并点下一条。第二份27次舍牌、23次有参考、12次分歧。对照使用同一份新 LayoutCheck 探针和修改前后两个独立 App 构建。旧版保留原断言并输出末段坐标。新版另断言整段各字符同排、宽时不额外断行、文本完全一致和边界不裁切。

下表为相对标题顶部的第一字与最后一字 y 坐标，单位 DIP。两档相同。两组计数分别为“2次与参考不同”和“12次与参考不同”。所有候选短语逐字纵差为0。

|尺寸|改前两组|修正后两组|
|---|---|---|
|580×740 客户区|77.1 / 77.1|77.1 / 77.1|
|760×720 客户区|38.6 / 38.6|38.6 / 38.6|
|1120×760 客户区|0 / 38.6|38.6 / 38.6|
|1120×760 外窗对应内容区|0 / 38.6|38.6 / 38.6|
|1440×900 客户区|0 / 0|0 / 0|

175% 挂窗用实际外窗1120×760，客户区1106.29×723.43。125% 离屏按此内容区复测，取整后1106.4×723.2，未模拟窗口边框。初次离屏检查中控件继承168 DPI，结果未采用。改为模板装配后设置根 DPI 并断言标题实际120 DPI。20组候选坐标均通过。原位置栏、比较、数字单位宽度扫描、点击、键盘、试打和模拟单次请求断言通过。未跑全测。

## 本地证据

- 修改前 scratch/joint-5aa93d7e15954db791aae52ec284c532，App DLL SHA256 407EF72A1207DBB11D3983B21237B96FCF7E0219A1DD7B6CFD1B38FD231DD2D9。
- 候选 scratch/joint-8cb7d7711e754814a044168ab00a75a9，App DLL SHA256 E6BFAE1A0C870FDEF7973A7DA11A6287B7651B1ECB9CB943B35A596B3853F693。
- 两目录各20张定向内容图。review-client1120-168-2次.png、review-outer1120-168-2次.png 分别对应客户区和外窗。离屏示例 review-off-client1120-120-2次.png 已人工核对，原“不同”单独一行，修后完整末段同行。两位数文件末尾为12次。截图只渲染内容，透明处按查看器背景显示。初次失败目录 scratch/joint-375cf8fd393a4a07bbec25cf28545727 保留，不作验收证据。
- 仅单线开发候选，联合交付包与 V3.1 视觉验收、清单和回退待独立复验。

## 复现

本树 PowerShell，.NET 10.0.405，本地 feed。两项 Release 构建均0警告0错误。挂窗使用现有 Local\MahjongCodex.CheckJoint.WindowFocus，逐次执行。基线构建先于修改，使用 scratch/base 作隔离路径，修改后只重建指向原 App 的探针。候选使用下列命令。

```powershell
$dot='../../scratch/tools/dotnet/dotnet.exe'
. ../../scratch/activate.ps1
$env:DOTNET_CLI_HOME="$pwd/scratch/sdk"
$env:NUGET_PACKAGES="$pwd/scratch/packages"
$env:TEMP=$env:TMP=(New-Item -Force -ItemType Directory scratch/tmp).FullName
$f=(Resolve-Path ../../scratch/feed).Path
$a="$pwd/scratch/art"
$b="$a/bin/App/release"
$env:APPDATA=$env:LOCALAPPDATA=$env:DOTNET_CLI_HOME
$cfg="$pwd/scratch/local.config"
if(!(Test-Path $cfg)){Set-Content -Path $cfg -Value '<configuration><packageSources><clear/></packageSources></configuration>'}
& $dot build dotnet/src/App/App.csproj --artifacts-path $a -c Release -p:AkagiLogClient=true -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -v:q -p:RestoreConfigFile=$cfg
if(!$LASTEXITCODE){& $dot build tests/Joint/CheckJoint.csproj --artifacts-path $a -c Release -p:CandidateDir=$b -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -p:RestoreConfigFile=$cfg -v:q}
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --layout
```
