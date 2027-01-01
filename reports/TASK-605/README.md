# TASK-605 练习桌 MJAI 操作匹配

在 ops605 树根使用 Windows x64、.NET 10 和本机离线 feed。所有手牌、MJAI 和窗口均为合成数据，Tail 仅读写本树 scratch 临时合成 JSONL。测试无网络或推理。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
New-Item -ItemType Directory -Force scratch/appdata,scratch/packages | Out-Null
$env:APPDATA="$PWD/scratch/appdata"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
'<configuration><packageSources><clear/><add key="offline" value="D:/MahjongCodex/scratch/feed"/></packageSources></configuration>' | Set-Content scratch/offline.config
foreach($p in 'WebFlow','WebMatch','WebStream'){
    dotnet restore "dotnet/tests/$p.Tests" --locked-mode --configfile scratch/offline.config -p:NuGetAudit=false
}
dotnet test dotnet/tests/WebMatch.Tests --no-restore
dotnet test dotnet/tests/WebStream.Tests --no-restore --filter 'FullyQualifiedName~TailTests|FullyQualifiedName~GuardTests'
dotnet test dotnet/tests/WebFlow.Tests --no-restore --filter 'FullyQualifiedName~Task604|FullyQualifiedName~Task603|FullyQualifiedName~Task602'
python -B scripts/manage.py check
git diff --check
~~~

## 结果和约束

- WebMatch 56 通过，含 48 个旧测试和 8 个新增用例。WebStream 的 Tail 与 Guard 24 通过。WebFlow 练习桌 36 通过。共 116 通过，0 失败，0 跳过。原测试不变。
- WebStream 仅投影响应中的操作字段，保留已有坐标交给 Matcher，拒绝触发事件携带矛盾字段。Tail 合成文件验证明确立直牌与摸切、矛盾目标、和牌普通五与赤五、唯一吃法、私有元数据隔离。
- WebMatch 将消费牌按编码排序保留重数。早到和即时响应共用语义匹配，仅接受与当前触发和合法集唯一一致的动作。省略参数不能消除歧义，不能补造触发。核对过、荣和、自摸、立直、吃碰与各杠、抢杠，合法和牌动作无牌值时仍核对触发牌。保留来源、历史、早到限时、过期、乱序、重复及重放检查。
- 人工 TableSnapshot 仅验证可信合法集输入后的绑定，不验证规则推导或实际按钮。现有 PracticeFlow 已转发匹配结果，不改 Tracker、规则开关、账本及装配。待一级接入新窗口后联测。未验真实日志、实机、界面、推理和便携包。
