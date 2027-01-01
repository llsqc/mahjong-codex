# TASK-408 合成整场恢复定向验证

## 使用约定

一级先停止并排空同一 id 的写入，确认重建来源、同一场次和终局。双方使用同一输入序号坐标。调用示例见 dotnet/tests/Replay.Tests/PracticeRecoveryTests.cs。

~~~csharp
long slot = PracticeJournal.SaveRecovered(root, id, rebuilt);
PracticeGame game = PracticeJournal.Open(root, slot)!;
int liveDiscards = game.LivePlays!.Value;
int liveOperations = game.LiveOperations!.Value;
~~~

- 正式 v4 复用原目录与 2 MiB 限制。两个边界是分别从零开始计数的原舍牌数和原闭合操作数。旧 v1–3 读取边界均为 null。普通写入拒绝自填边界。v1 无法证明场次与手牌，允许照旧读取，拒绝以它为依据自动合档。检查点和重建均须有 Details、Rounds 且重建每局结算已知。
- 比较赛制、座位、每局场风局号本场、开局与已知结束分数、已知结果。实际舍牌、摸切、牌序、手牌、摸牌、宝牌和操作机会须一致。只允许末局结果尚未确定。动作列表逐项核对触发、参与座、牌、范围、选项集合和闭合事实，末项非 result 且 Outcome 为 unknown、Actual 为空的当前局机会可延长到闭合，归重建。禁止在已结算局补舍牌，或在两列表的已知前缀中插入另一类新动作，允许吃碰同序开启新机会。
- 不将玩家动作与建议差异当成漏配。原前缀保留原建议、匹配、首显及耗时，后缀保留重建建议和匹配但移除首显。恢复次数取两次观察的最大值。调用方应按两个边界分开统计时间。
- Windows 本地同一检查点使用独占临时锁，冲突可重试。同目录刷新临时文件后无覆盖移动，正式落盘后回读比对再清除该检查点。正式目录每 id 永久保留一份 40 字节 .recovered 凭据，含槽号和绑定 id 与正文的摘要，不参与历史。请与正式记录共同保留。摘要仅检测损坏。
- 缺失、冲突或校验失败抛 InvalidDataException，文件系统异常透传。清除受阻时正式档可能已存在，保留检查点并用相同输入重试；不得回退为第二次普通 Save。重试要求合档正文相同，预约槽空时续写、已提交时复验原槽、确认是正常非恢复档抢占时才另选槽。坏凭据、不可读槽或不同恢复内容保守拒绝。成功清理后无检查点再次调用会拒绝。

## 命令和结果

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/local"
$env:DOTNET_CLI_HOME="$PWD/scratch/local"
New-Item -ItemType Directory -Force scratch | Out-Null
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/Replay.Tests --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false
dotnet test dotnet/tests/Replay.Tests --no-restore --filter FullyQualifiedName~Practice -v:q
~~~

Windows x64 / .NET SDK 10.0.405。离线锁定还原成功。旧 25 项及新增 9 项共 34 通过，0 失败、0 跳过。新增覆盖建议差异、未闭合机会、开局与流局标记、证据冲突、跨列表回填、吃碰边界、同 id 并发、清除失败重试及普通档抢占。测试宿主提示使用默认临时目录。仅合成输入。未做跨进程、断电、恶意并发替换、整包、实机或真实来源测试。预约冲突为构造磁盘状态验证。跨进程由上级独立复测。
