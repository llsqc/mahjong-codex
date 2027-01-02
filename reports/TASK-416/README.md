# TASK-416 单线复验材料

[52项对照](copy.md)含32项收尾与20项复审。[74词对照](terms.md)列出所有词的定义、例子、图表、补充、条件及证据。基准 bb7e08b7c1d726b0ec0143837f979e997c8d9672 与本卡起点 86ce6a1 在 App/Unified、tools/Practice、tests/Joint 无差异。词号、分类、词名、别名和有向关联顺序对照相同。修改词条 01、05、08、16、21、24、26、45、52、66、73，其他63条保留。原版来源未联网查证。

## 隔离构建与定向复测

在 feat-416 根目录运行，SDK 10.0.405，C# WPF，Python 3.13 只作管理和证据核对。用现有工程和本机离线源，两项 Release 构建均为0警告0错误。只在获准的合成窗口时段依次执行后三项。互斥量 Local\MahjongCodex.CheckJoint.WindowFocus 未更改。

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
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --library
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --midpoint
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --window
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --layout
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --library-window
```

## 合成结果

以下目录均在本树 scratch，原图留本机。工具通过 LogConsent 方法识别本轮文案，与74词和旧49词版本判断分开。旧版匹配和焦点、滚动、坐标、试打断言保留。本次实际运行的是单线新包。

- --library 通过，joint-53e1800c72a74707b0311f2631005832。74词、10类、204条有向关联，全可达。检索、IME、关联、收藏、故障通过。两种确认文案直接构造。开关保存成功，非法路径触发保存与启动失败，无启动动作。无效导出未覆盖原文件。临时档读取短编号，无 #0。分局和全场无结果、零舍牌和不可读分离。混合档逐巡及明细均取1、3、4、5，全部6条。249毫秒计入，250毫秒排除，实时有效首显2/5，P95为751毫秒，无样本不报数值。纯重建不计入异常。局末点数有无、重复同牌早到、无时点和七种操作输出通过。
- --midpoint 通过，joint-bf8b4a7432d047aa973804e30d57f11d。暂停有无建议、超时、busy 分开断言。单巡模拟请求1次，两巡交叠2次。第一组196毫秒显示 Akagi，506毫秒双方到齐。试打二万、五万不增加调用。返回分歧第2条，本局第3次，滚动45→45。时间是合成运行观测。
- --window 通过，joint-045e5567d96f475d99ea96a83cbd1b93。168 DPI，580×740 的 dictionary-furiten.png 已查阅，单线回退行高20 DIP。按联合图签字重 SemiBold、字号15和基准可用宽130.29 DIP 单独量测，原“你打出的二索被碰走”38.10 DIP，新“你打的二索被碰”19.05 DIP。联合版实际标签有独立高度断言，等待同包实测。其余检查覆盖首显、交叠、延迟、舍牌和复盘。
- --layout 通过，joint-d3d84052d8de43bca5d8066518fa5e2a。单线旧桌面对照分支、多数值、试打与首部检查通过，requests=1，failures 为空。
- --library-window 通过，joint-957f664dc354484fad20d7e291862ad0。168 DPI 四档按原坐标和焦点断言通过。580×740 清条件和切回目录，现物 y=581.14..615.43，列表360.57..616，页内0..629.14。1120关联返回偏移66.86，1440恢复后选中行713.71..748.00。

## 复核边界

原字号保留。两小时与停止共用取消源，不猜测取消原因。未改调用策略、授权、存档格式、首显时点、异常谓词和知识库功能。第40项沿用实时前缀，全部保留重建。未触发实际程序启动、真实预检、系统文件选择、重建确认或外部取消，相关提示仅做源码对照。未运行全测。需复核联合版 Groups/Table、更新后的桌面文案、175%及125%同条件原图、读屏和回退，待 visual、qa 独立决定。

## 第42项退回复验

保留 0fb7c78 原始证据。生产修正 7a0cb435f21943244695b8d011be897719f2a4bb，探针 35a0c81db537baf7f5ec99bc665a62b8e1b1f2c1。只调整逐巡空结果指引，筛选谓词和恢复明细不变。

复用上述隔离命令，将 $a 改为 "$pwd/scratch/art42"。App 与 CheckJoint 均为0警告0错误，仅执行 --library 离屏通过，证据 scratch/joint-e987f00f22ea487b905ad289a585bb62。未开窗。KnowledgeBranches 用 PracticeJournal.Save 保存两局合成记录，首局仅一次摸切五万且与建议一致，次局无本人舍牌。打开 ClientPages 复盘页，操作正式局次与舍牌下拉框，逐项匹配可见标题与说明全文。

- 全部局次、第一局各选仅看分歧和提示异常，四种结果都只要求切换全部舍牌。
- 第二局选仅看分歧和提示异常，两种结果需恢复全部局次及全部舍牌。
- 第二局选全部舍牌，只提示恢复全部局次。

按指引实际切换，七次均恢复索引0与“你摸切五万”。空记录和读档失败仍走各自分支。旧版识别沿用原控件断言。联合包与跨线复核待验。

## 33 与43 退回复验

基于 fc1ea4e，保留原版及42项复验。生产 3c66908ca082b0dd91b7dacb464dcb41f571cea5，探针 656dd380c185ef333035f1a48200ce7667deaada。按首节命令将 $a 设为 "$pwd/scratch/art43"，两项构建均0警告0错误。只执行以下三项。

- --midpoint 通过，scratch/joint-8dbf66def1cd486bbe6889a25060187d。两巡交叠完成后注入合成展示备注，正式 ShowAnalysis 的失效与上一巡全文逐字核对。各含三种过牌、三种旧终局、碰、未知理由及三个不匹配样例，校验原始备注和状态未改。另保留原先手切、牌效及防守依据断言。
- --library 通过，scratch/joint-6aecc5ed33d04b428c31a32dcf626290。保留42项七种空结果与恢复、40双入口和词库结构检查。
- --layout 通过，scratch/joint-73a5f74406574ff38a8657bb175c5d42。沿用同名窗口锁。原问题参考 visual 提供的 copy34-final2/captures/580x740x168/12a-top.png。退回时路线复测两处纵差约38.6 DIP。修后以实际 ClientPages 挂窗显示合成四次舍牌，通过正式筛选及下一条到达对应巡。检查完整文字、每个字的边界及行高。表内为各数字与单位相对于正文控件的 y 坐标对，单位 DIP。

|客户区 DIP，168 DPI|4次|3次|2次|位置栏 1局、3次、2条、共2条|
|---|---|---|---|---|
|580×740|38.6 / 38.6|38.6 / 38.6|77.1 / 77.1|全部 0 / 0|
|760×720|0 / 0|38.6 / 38.6|38.6 / 38.6|全部 0 / 0|
|1120×760|0 / 0|0 / 0|0 / 0|全部 0 / 0|
|1440×900|0 / 0|0 / 0|0 / 0|全部 0 / 0|

相邻复盘摘要继续用 QuantityPanel，分歧解释为纯文字。原比较正文、金额、百分比和多值宽度扫描均通过。本次未跑其他窗口或全测，联合包、跨线对照及其他 DPI 仍待验。
