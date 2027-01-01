# TASK-410 两巡展示离线验证

Windows x64、.NET 10、C# WPF。仅使用 tests/Joint 合成日志与 Probe，未调用真实服务，未访问实际牌局。单卡依赖 TASK-409 的 CurrentAnswer、PreviousResult、PreviousThinking 和双客户端构造器。代码在各卡目录保持隔离。

## 复现

在已合并两卡的候选根目录执行，使用本机隔离的 .NET SDK 和本地包源。先在个人 scratch 用接口占位验证编译和早期显示，随后复制本卡工作树的 dotnet 和 tools/Practice，在该临时副本采用 TASK-409 的 Scheduler、JointAnalysis。首次增量构建读取旧 Decision，换全新 artifacts 后通过。以下对应组合版命令，$art 为新的 scratch 子目录，$feed 为离线 feed。

~~~powershell
dotnet build dotnet/src/App -c Release --artifacts-path $art -p:AkagiLogClient=true -p:RestoreLockedMode=true -p:NuGetAudit=false --source $feed
dotnet build tests/Joint -c Release --artifacts-path $art "-p:CandidateDir=$art/bin/App/release" -p:RestoreLockedMode=true -p:NuGetAudit=false --source $feed
dotnet "$art/bin/CheckJoint/release/CheckJoint.dll" --window
~~~

两个工程均为 0 错误、0 警告。WPF 4 组检查全部通过。先显示 Akagi 并在 Codex 返回后同时显示双方结论，出牌及对手动作保留历史，下一次本人舍牌轮换。上一巡后返回时无需新增日志即可刷新对应文字，不改变本巡选择和高亮。操作时限后只保留分析文字。快速舍牌与参考同批也保留文字。

## 界面边界

屏幕外不激活窗口，系统 168 DPI。实测内容尺寸 1440×900 和 1120×760 DIP，RenderTargetBitmap 输出为对应像素，96 DPI。截图在 feat-410 的 scratch/joint-b9128eac7d42495884f0f89d331cf528/。two-turns-compact.png 上两行文字可见，上一巡标明仅供回看。当前行仍驱动原牌面，上一巡无高亮。另见 two-turns.png、previous-pending.png、late-answer.png、expired.png。未验证真实响应时间、125% 缩放和最终交付版原型对照，交上级独立复验。
