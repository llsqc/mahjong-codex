# TASK-606 练习桌恢复与响应隔离

Windows x64，.NET 10，原有依赖。仅合成事件与模拟服务。

## 复验

在开发树根运行。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/appdata"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
New-Item -ItemType Directory -Force scratch/appdata,scratch/packages | Out-Null
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
foreach($p in 'WebMatch.Tests','WebFlow.Tests'){dotnet restore "dotnet/tests/$p" --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false}
dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter FullyQualifiedName~Task606
dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter 'FullyQualifiedName~Task606|FullyQualifiedName~Task602|FullyQualifiedName~Task603|FullyQualifiedName~Task604|FullyQualifiedName~WebFlow.Tests.FlowTests'
dotnet test dotnet/tests/WebMatch.Tests --no-restore
python -B scripts/manage.py check
git diff --check
~~~

## 结果与调用

- WebFlow 新增 14 项，连同旧练习与模拟回归共 70 通过。WebMatch 新增 13 项，含既有回归共 69 通过。两套共 139 项，零失败、零跳过。首次编译的局部变量重名和 Pending 构造参数已修正。
- 每个实时来源单独创建 MahjongCodex.WebFlow.PracticeBoundary，按原 Session 顺序调用 Forward(input, out var row)。返回 false 不喂流，Muted 时由调用者执行 Flow.SuspendReference()。返回 true 用重编号后的 row 喂流，仅在下游实际接受 MJAI 事件后调用 Remember(row.Data.GetProperty("event"))。Muted 时禁止展示或登记新建议。Recoveries 为恢复次数。分歧、来源重置或缺行抛 InvalidDataException，调用者终止该会话。输入须为已投影的 WebRow。
- 从 start_game 核实本人和完整事件。整场及尚未结束的当前局前缀逐事件比较，忽略外层时间戳和响应。较短前缀若仍可能属于整场重放，保持静默直到整场通过或拒绝。截断不计成功；保留原首段孤儿隔离计数。恢复后本人摸牌、吃碰或他家舍牌、加杠、暗杠才解静默。早于恢复触发时间戳的响应不转发。
- 重复对手舍牌要求前次已匹配、同局同前次事件及该对手有摸牌或吃碰推进，时间戳须越过上次，旧响应不可串巡。上一舍牌窗口已匹配时，允许紧邻的本人摸牌或吃碰提前响应，需原快照、前缀恰增一个事件、时间顺序与 500 毫秒限制。现有来源、合法性、五秒期限与重复摸牌保护保留。
- 覆盖双赛制、同局多次、整场、历史响应、同分异局、换座、截断、分歧、跳号、失同步、重复舍牌、相邻响应及反例。未改 tools，未验一级切换、真实日志、实机、界面、真实推理、跨线长局及整包。拒绝不能唯一确认的恢复，不以同分或超时猜测。
