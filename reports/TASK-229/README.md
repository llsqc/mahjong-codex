# TASK-229 合成对局逐巡验证

## 复现

Windows x64，PowerShell 7，.NET SDK 10.0.405。各自工作树根执行，使用本树忽略的 scratch/artifacts，仅读指定冻结库。首次沙箱无法读取 Windows SDK 目录，按授权在沙箱外运行以下定向命令。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
dotnet restore tests/TASK-229 --artifacts-path scratch/artifacts --source D:/MahjongCodex/scratch/feed --locked-mode -p:NuGetAudit=false
dotnet build tests/TASK-229 --artifacts-path scratch/artifacts --no-restore -p:NuGetAudit=false -v:q
dotnet scratch/artifacts/bin/CursorChecks/debug/CursorChecks.dll D:/MahjongCodex/scratch/demo-v1
~~~

## 方法与结果

测试先调用 DemoLibrary.LoadAsync 验证 20 份合成文件哈希，通过 ReplayIndex 和 Simulation 得到基准，再独立将 events 包装成从 1 起的 WebRow，固定 Seen 和测试时钟为零。生产游标同步调用 Tracker.Feed，并按 Simulation 检查时间和顺序，按 ReplayIndex 检查座位、旁注及 IsCurrent。每次 Next 返回时同时核对基准序号、EventCount 和实际枚举次数，验证无预读。仅在 Tracker 接受 end_game 且无尾随记录后返回 false。终局后再次调用保持 false，异常后不能恢复。

锁定还原成功，编译零警告零错误，定向测试退出码 0。20 场共 13,826 个事件、1,498 个决策，序号及计数零差异。

| 场次 | 事件 | 决策 | 场次 | 事件 | 决策 |
|---|---:|---:|---|---:|---:|
| 01 | 480 | 51 | 11 | 524 | 59 |
| 02 | 484 | 55 | 12 | 852 | 96 |
| 03 | 486 | 57 | 13 | 540 | 53 |
| 04 | 508 | 59 | 14 | 890 | 98 |
| 05 | 504 | 53 | 15 | 540 | 57 |
| 06 | 934 | 101 | 16 | 846 | 91 |
| 07 | 892 | 92 | 17 | 416 | 44 |
| 08 | 914 | 108 | 18 | 912 | 100 |
| 09 | 932 | 97 | 19 | 458 | 50 |
| 10 | 884 | 90 | 20 | 830 | 87 |

13 项异常按预期错误码拒绝，均释放枚举器并禁止恢复。覆盖空流、首序号、重复、跳号、换代、座位、旁注、缺终局、局中终局、尾随、重复终局、未来时间和时间倒退。另验证恰到五秒时跳过失效决策、暂停释放、重复释放、释放后调用及上游取消传播。

## 边界

仅验证单读者合成流。游标不判断冻结文件哈希或对照原场长度，来源完整性由上游提供。未联调 TASK-600、桌面、存档或整包。未做实机、日志、推理、账号和额度验证。
