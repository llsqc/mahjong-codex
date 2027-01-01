# TASK-412 离线验收

Windows x64 .NET 10。使用本机离线源 $feed，在独立 scratch 合并 TASK-411 的候选代码后验证。$art 指定独立输出绝对路径。

~~~powershell
dotnet build dotnet/src/App -c Release --artifacts-path $art -p:AkagiLogClient=true -p:RestoreLockedMode=true -p:NuGetAudit=false --source $feed
dotnet build tests/Joint -c Release --artifacts-path $art -p:AkagiLogClient=true -p:RestoreLockedMode=true -p:NuGetAudit=false --source $feed "-p:CandidateDir=$art/bin/App/release"
dotnet "$art/bin/CheckJoint/release/CheckJoint.dll" --window
~~~

- 仅合成数据与模拟推理。屏幕外不激活 WPF 四组通过。覆盖双巡、乱序、舍牌轮换、同批反应与舍牌、超过 6 秒仍可高亮和接收结果、实际舍牌撤销高亮以及长时建议与操作存档回读。
- Replay.Tests 过滤 FullyQualifiedName~Practice 通过 34/34，WebMatch.Tests 通过 69/69。构建输出路径应以 dotnet 结束以便定位测试文件。
- 本机验收截图位于 feat-412/scratch/check412-ae87987e/scratch/joint-9b53efaf9c0b49f3b31cc1e1f370f324。内容视口 1440×900、1120×760 DIP，系统 168 DPI，截图 96 DPI。见 six-seconds.png、late-answer.png、after-discard.png、two-turns.png、two-turns-compact.png。
- 未验证其他缩放、实际牌局或真实推理。交付版独立视觉复核待办。
