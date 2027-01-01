# TASK-603 同巡证据定向报告

开发树 evidence603，分支 dev/task-603。使用既有 net10.0 和合成 WebRow，未改 TASK-602 测试、共享工程或合法性判断。

## 本树复验

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
$env:APPDATA="$PWD/scratch/appdata"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
New-Item -ItemType Directory -Force scratch/appdata,scratch/packages | Out-Null
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
dotnet restore dotnet/tests/WebFlow.Tests --configfile scratch/offline.config --locked-mode -p:NuGetAudit=false
dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter "FullyQualifiedName~Task603|FullyQualifiedName~Task602"
python -B scripts/manage.py check
git diff --check
~~~

24 项通过，0 失败，0 跳过，含原 12 项与新增 12 项。验证过期与迟到、非法参考、首次显示和未显示、延迟处理、立直宣言及锁定后分类、跨局重置、吃碰重新计时、失同步清理与已完成列表隔离。

## 计时与限制

以本人摸牌或吃碰的 Seen 为起点，使用注入时钟在首次合法绑定、首显回执和舍牌 Feed 时分别取值，毫秒向下取整。4999 毫秒可绑定，5000 毫秒起撤销实时建议，不接受迟到参考与回执。已绑定建议保留到本巡舍牌。思考时长上限 7200000 毫秒，超限封顶。按单消费者顺序调用，一级在实际显示后调用 MarkDisplayed。

初次立直测试预期摸牌时可获得合法参考，实际 Tracker.Decision 生成的空按钮集与 Scoring 需要的立直按钮不一致，无法开放建议窗口。保留保护，改为核对无参考、宣言仍保留本巡思考时长、接受后锁定及跨局复位。代码允许已绑定证据跨 reach，受当前基线限制未直接验证带建议的立直。吃碰已验计时，合法动作扩展与带建议绑定待一级。未验重放、存档、真实日志、实机、推理、界面与跨线装配。
