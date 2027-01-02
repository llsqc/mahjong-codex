# TASK-413 中期离屏记录

基线 48f938bf011bd493747e7ec857307bd7a6617211。先编译未改动的日志版 App，用初版离屏探针采样，再修改展示。输入取 tests/Joint/Program.cs 固定 rows，东一局亲家摸五万，Akagi 建议摸切五万，模拟 Codex 选手切东，实际摸切五万。两版都由 Session.Poll、JointAnalysis.Tick、LivePanel.Update、PracticePane.ShowAnalysis 驱动。无窗口显示或真实推理。

## 同手输入和实际输出

|阶段|原版|候选|
|---|---|---|
|等待|Akagi 参考 · 摸切 5万    Codex 分析中|本巡 Akagi 建议摸切五万。Codex 正在分析本巡局面。|
|分歧|Akagi 参考 · 摸切 5万    Codex · 手切 东    舍牌后向听数为5，改善牌中未见86张（含他家暗手等）。|本巡 Codex 建议手切东。Akagi 建议摸切五万。|
|试打|打出 东 / 试打 二万（模型）|试打 二万 / Trial=True（按钮）|
|出牌后等待|上一巡 · 仅供回看    Akagi 参考 · 摸切 5万    Codex 分析中|上一巡仅供回看。Akagi 建议摸切五万。Codex 仍在分析上一巡。|
|迟返|上一巡 · 仅供回看    Akagi 参考 · 摸切 5万    Codex · 手切 东    舍牌后向听数为5，改善牌中未见86张（含他家暗手等）。|上一巡仅供回看。Codex 建议手切东。Akagi 建议摸切五万。手切东后为五向听，最多还有86张有效进张。|
|复盘|一致 / 摸切 5万 / 实际 摸切 5万|舍牌和出牌方式一致　你摸切五万，Akagi 当时建议摸切五万。旧档没有记录当时的手牌。|

原版复盘取 PracticeFrames.Review 三字段，原显示还会加“建议”前缀。候选把该局首条舍牌加入专用旧档合成记录，从正式逐巡复盘控件读正文。试打取本线现有 ComparisonModel，选择非首选二万。未引入桌面路线候选。理由沿用已校验文本，未重新计算。跨线整合后仍需核对重复说明与版面。

## 退回整改

初版 1813ffa 的本巡摘要重复手切东的 86 张上限。此次保留双方动作，把依据留给详情与回看。直接断言 info.Text，试打五万前后均为“本巡 Codex 建议手切东。Akagi 建议摸切五万。”手切东的未见上限为 86，五万试打取自身证据，输出“试打 五万 / 21 种 · 76 张”。“常用术语”标签也已检查。

上一巡与失效场景保留依据。模拟第二巡过期后首行显示“本巡建议已失效，仅供回看。Codex 建议手切东。Akagi 建议摸切四筒。手切东后为四向听，最多还有35张有效进张。”另以展示层合成注记检查单独防守依据、牌效后接防守说明和未知格式，均保留原有附加文字。只对 Evidence.Check 两种固定牌效句式做显示转换，不修改校验。

## 正式按钮联通整改

5eaf31c 的探针只验证了模型。此次在 ClientPages 装配 SelectTrial 和 ResetTrial，向主面板和候选视图同步同一个展示快照。PracticePane.PublishTimed 记录同一场的单调时钟，点击时用 At(now) 再核验有效期，并检查决策键和合法动作。试打不进入建议或推理。跨线复验应使用正式 PublishTimed 路径，直接注入 Publish 缺少原始时钟。

离屏构建正式 ClientPages，在现有视图树上调用 WPF ButtonBase.OnClick，走“全部”与候选、返回首选的绑定命令。首条 Akagi 发布后点手切二万，Codex 返回后仍为 Trial=True。返回首选显示东，试打五万确认主建议不变、试打上限 76。停止广播后清空，重新发布不恢复。实际舍牌清空，第二巡拒绝旧键及新键配旧五万，上一巡迟返不覆盖当前试打。调用正式 ClearExpired 后两处视图都撤销试打。未调用 Show，未验证物理鼠标命中和窗口视觉布局。

## 时序和次数

单次离屏采样，单位毫秒，从各场测试时钟创建到该次展示方法执行完成，含初始化、调度和探针交互。门控回复，首轮改前 276 / 384 / 393，整改后 180 / 405 / 846，依次为参考、联合返回、舍牌。迟返改前 12 / 97 / 120，整改后 11 / 183 / 213，依次为参考、舍牌、上一巡回填。各场一次请求、一次模拟。首条参考在第 4 行所在 Poll 后即发布，模拟门仍关闭，建议索引 13。前三行没有请求。候选检查发布主选是 Akagi，直接检查 info.Text。原版与候选探针间增加了控件布局、简释交互和断言，以上数据只证明先后顺序，不能证明屏幕首显耗时或性能等同。

跨巡另测第一巡回复延迟，第二巡先返回。10 ms 首条参考，207 ms 舍牌，404 ms 两巡齐备，两请求、两次模拟。当前行含“摸切四筒”，上一巡含“摸切五万”，当前对象、正文和筋的简释保持，模拟失效后关闭简释。检查日志只读、本地 Akagi、注入检查点失败时可见与诊断提示。

标题区现物 → 筋 → 两面 → 返回筋 → 返回现物 → 返回对局助手，原首页控件实例保留。忙碌时无全库按钮，其他页签禁用，简释不解锁，出牌清除。复盘选第 1 局、仅看分歧，第 2/2 条、本局第 3 次舍牌，从两面简释进全库再返回，滚动 45 → 45，原文“你手切东，Akagi 当时建议摸切五万。”不变。另验同牌不同切法和缺参考。1120×470 为故意制造滚动的离屏布局，不作视觉验收。

## 离线复现

在任务树用 PowerShell 执行。仅本次进程使用隔离缓存。

~~~powershell
$dot='../../scratch/tools/dotnet/dotnet.exe'
. ../../scratch/activate.ps1; $env:DOTNET_CLI_HOME="$pwd/scratch/sdk"; $env:NUGET_PACKAGES="$pwd/scratch/packages"; $env:TEMP=$env:TMP=(New-Item -Force -ItemType Directory scratch/tmp).FullName; $f=(Resolve-Path ../../scratch/feed).Path; $a="$pwd/scratch/art"; $b="$a/bin/App/release"; $env:APPDATA=$env:LOCALAPPDATA=$env:DOTNET_CLI_HOME; $cfg="$pwd/scratch/local.config"; if(!(Test-Path $cfg)){Set-Content -Path $cfg -Value '<configuration><packageSources><clear/></packageSources></configuration>'};
& $dot build dotnet/src/App/App.csproj --artifacts-path $a -c Release -p:AkagiLogClient=true -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -v:q -p:RestoreConfigFile=$cfg
& $dot build tests/Joint/CheckJoint.csproj --artifacts-path $a -c Release -p:CandidateDir=$b -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -p:RestoreConfigFile=$cfg -v:q; if(!$LASTEXITCODE){& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --midpoint}
~~~

本次 App、CheckJoint 均零警告零错误。定向 --midpoint 通过。禁用 --window。未跑全测、真实输入、实发、截图或包验收。
