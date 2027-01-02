# TASK-414 正式比较正文定向复验

## 同条件实测

基线 983d8d640827c009f0aa57a925b15fe344bee3ac 的 App 配合新探针复现。候选生产代码 c15ff93ca4d8b2dc04f3de4417c155776df0c59d。Windows x64，.NET 10 WPF，168 DPI。仅自建合成窗口，正式 ClientPages 中打开 Versus 后读取 DifferenceBody 的 TextPointer 字符坐标。外窗 1120×760 DIP，客户区 1106.29×723.43 DIP 即 1936×1266 像素。

原句“两种打法都是五向听。手切东的进张上限比摸切五万多10张。”下列各项相对正文左上，单位 DIP。

|版本|正文宽×高|多|1|0|张|。|
|---|---|---|---|---|---|---|
|旧|374.9×37.1|322.0,0|336.0,0|341.6,0|0,18.6|14.0,18.6|
|新|333.1×37.1|0,18.6|14.0,18.6|19.6,18.6|27.4,18.6|41.4,18.6|

改后“多10张。”整组纵差为零。另设客户区宽 1120 DIP，正文 380.6×18.9，在两版均一行。新版本客户区 1100、1088、1076、1064、1056 DIP 均与外窗样例同样换行。已查看本卡 scratch/joint-d39ab9843cc84ba98d992f32403964fe/outer1120.png，滚动至分歧后句末在同一行。该图仅渲染客户区内容，背景透明，不作便携包视觉签收。

## 文字、数值和交互

- 分析中和分歧时，旧“本巡概览”0、“本巡建议”2，新版各 1。试打时新版“本巡概览”1、“候选分析”1、“本巡建议”0。首帧待决策与舍牌转上一巡后无“本巡概览”。
- 展开“进张上限”原位释义并收起，聚焦链接按 Enter 再用 Esc 关闭，焦点回到链接。1056 DIP 客户区下前后正文始终 333.1×37.1，逐项断言 TextBlock.Text、TextRange.Text 与源字符串相等。真实候选按钮试打五万为 76 张，返回首选为 86 张，舍牌后清空比较。模拟请求共 1 次，实发 0。
- 工厂生成 144 DIP 宽正文时，旧“86张，”中 8、6 位于 y=0，张和逗号在 y=18.6。新版全在 y=18.6。21种、12番、30符、10巡、3次、2局、3秒同样修复，5,200点、250ms、45.5% 保持同一行。
- 五段多值正文每段测 118 至 488 DIP，步长 5，共 75 档、1350 组。数字与单位未拆行，未见字符坐标越界。按探针顺序，最小正文宽占比分别 88.8%、73.4%、91.5%、89.4%、84.6%。实际发现断行才重新测量，不改字号和文本。为避免反复缩窄，最多调整 18 次，宽度下限为可用宽度的 66%。极窄容器或超长数值仍可能自然断行。

## 复现与本地留证

在 feat-414 中用 PowerShell，构建仅用本机 feed。App 和 CheckJoint 的 Release 构建均 0 错误、0 警告。

```powershell
$dot='../../scratch/tools/dotnet/dotnet.exe'
. ../../scratch/activate.ps1;
$env:DOTNET_CLI_HOME="$pwd/scratch/sdk";
$env:NUGET_PACKAGES="$pwd/scratch/packages";
$env:TEMP=$env:TMP=(New-Item -Force -ItemType Directory scratch/tmp).FullName;
$f=(Resolve-Path ../../scratch/feed).Path;
$a="$pwd/scratch/art";
$b="$a/bin/App/release";
$env:APPDATA=$env:LOCALAPPDATA=$env:DOTNET_CLI_HOME;
$cfg="$pwd/scratch/local.config";
if(!(Test-Path $cfg)){Set-Content -Path $cfg -Value '<configuration><packageSources><clear/></packageSources></configuration>'};
& $dot build dotnet/src/App/App.csproj --artifacts-path $a -c Release -p:AkagiLogClient=true -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -v:q -p:RestoreConfigFile=$cfg;
if(!$LASTEXITCODE){& $dot build tests/Joint/CheckJoint.csproj --artifacts-path $a -c Release -p:CandidateDir=$b -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -p:RestoreConfigFile=$cfg -v:q}
foreach($probe in '--layout','--midpoint','--library','--window','--library-window'){
    & $dot "$a/bin/CheckJoint/release/CheckJoint.dll" $probe
}
```

以下路径均相对本树 scratch，保留本机，不入库。各探针通过。

|参数|目录|覆盖|
|---|---|---|
|--layout|joint-d39ab9843cc84ba98d992f32403964fe|上述窗口、扫宽、原文与交互|
|--midpoint|joint-54c048364b034b3aa3219ddde425853c|双巡、正式试打、迟到、过期、复盘|
|--library|joint-bb19f27cf33d408d88df357d23273da6|49 词及检索|
|--window|joint-4ac0b2aeed8d46a5b4c0a0a1d98771db|1440×900、1120×760、580×740|
|--library-window|joint-45fe0516ace44234909e9f60816ef3db|冷开及查询、焦点和滚动返回|

仅覆盖合成输入。未改系统比例，120 DPI 与三档两比例同包签收待跨线复核。
