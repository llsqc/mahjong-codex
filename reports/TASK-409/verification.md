# TASK-409 离线复验

旧 Tick 在当前建议不再有效时调用 Clear，因此本人出牌即取消。单一信号量和客户端 busy 限制禁止双请求。原调度器及响应检查约 4.5 秒截止，在其后返回的合法答案没有回看通道。这是代码层原因，未检查真实牌局，不能断言实机服务是否曾返回。

练习专用入口保留实时提交门槛、原上下文、证据和动作校验，已发请求由上层按实际舍牌淘汰，另受练习会话原两小时总时限约束。两路订阅分别预检和隔离工作目录，被取消的客户端直接废弃，未返回的任务不能占用下一巡。会话、局、恢复或停止时清理。相同舍牌序号内后续决策替换前一决策，例如吃后切牌。只保留本巡、上一巡各一个结果。旧版非练习入口期限不变。

Windows x64，SDK 10.0.405。在任务工作树运行，使用仓库管理方指定的合成 chi 样本。

~~~powershell
. ../../scratch/activate.ps1
$art=Join-Path $PWD scratch/build409
$feed=(Resolve-Path ../../scratch/feed).Path
New-Item scratch/qa24final/east_only -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath ../control/scratch/qa24final/east_only/chi.jsonl -Destination scratch/qa24final/east_only/
dotnet build dotnet/src/App -c Release --artifacts-path $art -p:AkagiLogClient=true -p:RestoreLockedMode=true -p:NuGetAudit=false --source $feed -v:q
dotnet build tests/Joint -c Release --artifacts-path $art "-p:CandidateDir=$art/bin/App/release" -p:RestoreLockedMode=true -p:NuGetAudit=false --source $feed -v:q
dotnet "$art/bin/CheckJoint/release/CheckJoint.dll"
~~~

两次构建零错误零警告。基础场景及七项分支通过，失败 0。无参考不发送，控制时钟前进六秒后仅回看，实时截止前 250 毫秒仍保持有效，第二巡先回第一巡后回互不覆盖，第二次舍牌取消，旧请求拒绝取消时新巡仍可完成，不重试。模拟失败、非法结果、出牌后不再发布实时建议及吃后舍牌通过。未进行真实订阅、进程并发、额度、真实日志、窗口或游戏测试。
