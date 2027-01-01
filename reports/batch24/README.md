# 第24批 · 四麻操作与规则离线验收

总控 integration/control 581b66b，本地未推送。仅网页、核心、QA 三个二级，每线自行创建一名三级，三级均已停工解绑。一级按已复验 SHA 合入。

|路线|任务及开发|路线验收合入|一级合入|
|---|---|---|---|
|网页|[605](../TASK-605/README.md) 26d857d|9741ff1|581fba1|
|核心|[406](../TASK-406/verification.md) 33d18b0|efea45d|9b918c8|
|QA|[703](../TASK-703/README.md) 50b0370|cf0b211|4f5bc1a|

## 结论和边界

- 开启练习专用规则窗口，区分多吃法、赤五、碰、明暗加杠、立直及强制动作、自摸、荣和、过、抢杠。检查食替、振听、过和解除及立直后限制。用本地规则推导选项，无法证明网页实际按钮。只匹配当前合法集可唯一确定的建议。超时、重复或歧义可无提示。
- v3 存档分开记录建议、首显、实际、打断和未知，旧档仍可读。不能由推进推断点过。九种九牌仅记录候选和明确流局，不发布不完整的建议。舍牌界面保持原范围。见[练习说明](../../docs/practice.md)。
- 六套 Release 离线复测 446 通过，失败和跳过均为 0。Replay 67、WebFlow 170、WebMatch 56、GameState 48、WebStream 37、Scoring 68。
- 合成东风与半庄共 20 场 140 局 13826 事件。1654 次本人舍牌均与输入相符，1651 次绑定注入参考（包含一次刻意分歧）。第13场碰后、第14场吃后测试器未注入参考，第20场第9局首巡有九种九牌候选，保守不提示。均回读核实。此处不能推断实机效果。私有运行时独立进程冷开 20 场、逐行及分歧检查通过，无写入。
- 另有 30 个单局样本、414 行、56 条模拟参考，QA 拒绝 54 个反例。通过空文件绑定后逐行追加，经实际 Session 和存档重开通过 58 个检查点，覆盖未舍牌荣和、建议过实际碰、临时振听恢复、国士抢暗杠等。额外 5 个流局标记测试仅验证投影与未知值过滤，不证明流局成立。过期、回灌、分歧前缀拒绝、双响与模拟启动器检查通过。

## 本地复验

在 control 树加载 ../../scratch/activate.ps1，使用 ../../scratch/feed 和锁定依赖。以下使用新的样本目录及已构建候选。

~~~powershell
python -B qa/TASK-703/samples.py generate scratch/qa24-recheck
python -B qa/TASK-703/samples.py check scratch/qa24-recheck
$dir=(Resolve-Path scratch/Batch24-2e869787).Path
$feed=(Resolve-Path ../../scratch/feed).Path
dotnet restore tests/Batch23E/CheckPractice.csproj --locked-mode --source $feed -p:NuGetAudit=false -v:q
if($LASTEXITCODE){throw 'restore'}
dotnet build tests/Batch23E/CheckPractice.csproj --no-restore -c Release "-p:CandidateDir=$dir" -v:q
if($LASTEXITCODE){throw 'build'}
$env:PRACTICE_OPERATIONS_TEST=(Resolve-Path scratch/qa24-recheck).Path
$out=dotnet tests/Batch23E/bin/Release/net10.0-windows/CheckPractice.dll $dir
 $out
 if($LASTEXITCODE){throw 'fixture failed'}
$fixture=$out[0]
python -B tests/Batch23E/check_package.py $dir "scratch/$fixture"
if($LASTEXITCODE){throw 'cli'}
~~~

本机 scratch/Batch24-2e869787.zip，SHA256 16C693B17D05E563D6008EED96EF5A6AAEA3AF5615F0CC9320F0EB0F4AFA62B0。CRC、533 项清单和清单本身共 534 个文件，工作区根 scratch 独立解压逐文件一致，无日志或用户配置。便携目录独立，旧记录不会自动合并。

## 第四轮待确认

待用户确认 Akagi 四人 AI 练习桌赛制、最新会话、尚未发牌，再连接并等提示开局。建议半庄增加动作机会，正常打牌即可。逐类比对触发、参考和首显时机、玩家动作、结算及重开。没有出现的动作保留未验证。未启动实机、界面优化、Steam 视觉或真实 Codex 联合推理。
