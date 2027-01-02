# TASK-503 对比区中期离屏复验

候选 d7e189c9821d378044dcfa21cec203d605dcdada，基线 67863e5，状态 REVIEW。仅供步骤 0–1 中期展示。未签署正式审核决定，未合并。管理 audit 核对 10 个路径，开发树干净。生产改动仅在 Desktop/Comparison，未修改推理、共享契约、导航和宿主。

## 同一合成手牌

采用 tests/Joint/Program.cs 固定半庄首巡，摸入五万，1p 指示。两个版本均从独立导出的 App 构建加载 Session、JointAnalysis、LivePanel、ComparisonView，使用同一模拟客户端和 14 项实际候选。候选项目的 22 项控件级断言也单独复跑，全部通过。该项目直接注入两个动作，调用数为零，与下表的二级模拟链路分开统计。

| 观察点 | 原版 | 中期候选 |
|---|---|---|
| Akagi 先到 | 打出 五万，正文重复 Akagi 模型参考 | 仅 Akagi 参考，摸切五万 |
| 两方分歧，展开 | 同一 86 张原始理由出现 4 次 | 两种打法都是五向听。手切东的进张上限比摸切五万多10张。 |
| 试打五万，展开 | 牌效 76 张，却附带 3 次打东的 86 张原始理由 | 本巡首选仍为手切东。摸切五万后为五向听，最多还有76张有效进张。 |
| 对家风险 | 未确认现物 · 可见 1 张（含手牌） | 系统估计打出五万时向对家放铳的风险中等。展开可读到五万尚未确认为对家的现物。 |
| 模拟请求与首显 | 请求 1，模拟客户端 1，出牌后当前建议撤销 | 请求 1，模拟客户端 1，出牌后当前建议撤销 |

用未放行的 TaskCompletionSource 暂停模拟应答，先核对 LivePanel 发布的首选为 Akagi 且 joint.Result 为空，再允许模拟应答。两次最终记录的首帧均未附候选详情。离屏回放发布快照，未计量实际窗口首显耗时。右侧表格仍显示手切东的 24 种、86 张上限和摸切五万的 21 种、76 张上限，便于对照。上限不等同于牌山剩余数。

## 本地证据与复跑

desktop 树 scratch/mid503/baseline 和 after 下各有 display.txt、first.png、split.png、split-open.png、trial.png、trial-open.png。只取这些最终文件，文本取可见控件，画面等待离屏布局更新后按 1040 DIP 宽渲染。展开使用控件状态赋值，未发键鼠输入。首轮未等布局稳定导致图底截短，已对两版重跑。probe/Program.cs 为本次只用模拟客户端的独立驱动。src 和 candidate 分别按两个版本 git archive 导出 dotnet/src、dotnet 顶层构建配置和 tools/Practice，候选另含 tests/TASK-503。仅在 scratch 隔离构建，未删除缓存或更改保留版本。

~~~powershell
. ../../scratch/activate.ps1
$feed=(Resolve-Path ../../scratch/feed).Path
$root=(Resolve-Path scratch/mid503).Path
$env:DOTNET_CLI_HOME="$root/sdk"
$env:NUGET_PACKAGES="$root/packages"
# 分别使用 src 或 candidate，以下为候选
Set-Location "$root/candidate"
dotnet restore dotnet/src/App/App.csproj --locked-mode -s $feed -p:NuGetAudit=false
dotnet build dotnet/src/App/App.csproj -c Release --no-restore -m:2
dotnet restore tests/TASK-503/Compare.csproj --locked-mode -s $feed -p:NuGetAudit=false
dotnet build tests/TASK-503/Compare.csproj -c Release --no-restore
dotnet scratch/compare/bin/Release/net10.0-windows/Compare.dll
$candidate=(Resolve-Path dotnet/src/App/bin/Release/net10.0-windows).Path
Set-Location $root
dotnet restore probe/CheckJoint.csproj --locked-mode -s $feed -p:NuGetAudit=false -p:CandidateDir=$candidate
dotnet build probe/CheckJoint.csproj -c Release --no-restore -p:CandidateDir=$candidate
dotnet probe/bin/Release/net10.0-windows/CheckJoint.dll
~~~

未覆盖 features 新装配、上一巡迟到回填、三词查询及复盘往返。待一级协调 visual、qa 跨线复核。未开窗、未测系统 DPI、实机和正式交付，未实发。
