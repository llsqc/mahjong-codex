# TASK-411 离线验收

## 诊断

JointAnalysis.WarmAsync 原先将返回 ValueTask 的委托传入 Task.Run，生成 Task<ValueTask>。WhenAll 只等外层，第二通道仍在读取初始化响应时已提示就绪。此时首次请求可能遇到 DecisionClient.busy，在进入计时与记录 FailureCode 前被拒绝。旧调度将该失败归为 invalid，且同一决策不会重发。双 DecisionClient 内存协议测试延迟第二条响应，修复前实际报 premature warmup。改为显式等待内层，修复后同时验证两条通道可再次使用，模型隐藏时 model_unavailable 传回预热调用方。

原模型 gpt-6-luna、订阅、工具隔离、权限及合法动作校验均保留。协议只提取白名单错误标签，不透出原文或附加值。预热成功不能保证后续 thread/start 和 turn/start 成功。本卡没有对真实服务做确认，不能认定预热竞争是唯一原因。

## 离线复现

Windows x64，.NET 10，工作树 feat-411，合成 chi.jsonl 从 control 的 qa24final/east_only 复制到本树 scratch/qa24final/east_only。使用本地包缓存与离线源。

```powershell
. ../../scratch/activate.ps1
$feed=(Resolve-Path ../../scratch/feed).Path
$art=Join-Path $PWD scratch/build411
$env:NUGET_PACKAGES=(Resolve-Path ../control/scratch/packages).Path
dotnet build dotnet/src/App -c Release --artifacts-path $art -p:AkagiLogClient=true -p:RestoreLockedMode=true -p:NuGetAudit=false --source $feed
dotnet build tests/Joint -c Release --artifacts-path $art "-p:CandidateDir=$art/bin/App/release" -p:RestoreLockedMode=true -p:NuGetAudit=false --source $feed
dotnet "$art/bin/CheckJoint/release/CheckJoint.dll"
```

单卡与 scratch/combined-7c9a2b88（在基线副本叠加 411、412 源码）均构建 0 警告 0 错误。无参数合成首巡通过，另通过 warm ready、warm rejected、expired、reverse、retire、fail、illegal、cancel、chi、redact、quota。单卡保留旧快照期限，联合态按 MaxValue 标志从实际提交计算资源上限，验证虚拟时钟 7 秒后匹配、再等 6 秒返回依旧实时，乱序只回看、下次本人舍牌撤销、拒绝取消也不影响新巡。两小时传输保护及非练习时限不改。

另在锁定还原后对 Codex.Tests、Decision.Tests 运行 dotnet test --no-restore -c Release（同一还原输出目录，筛选 FullyQualifiedName~ClientTests|FullyQualifiedName~DecisionTests|FullyQualifiedName~WarmupTests），分别通过 76、91，零跳过。未开窗、联网、查账号、读取实局或启动真实推理。
