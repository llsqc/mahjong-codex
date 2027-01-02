# TASK-413 完整阶段 · 路线开发自测

本卡从 f863d4332811ba499635748254f323ae2a933408 继续。授权依据见 046da90 的 docs/full-delivery-scope.md，管理路线委托见 245f329。范围调整单独提交 013a41d。开发提交 4eea45e，整改后的代码为 ac0fb5e9c484a6d4aa712955140a75b956b2fa1f。此次仅做本卡自测，未签跨线结论。

## 接口与数据

- 在 ClientPages 创建正式窗口后，将 Func<string,FrameworkElement> 注册为 window.Resources["MahjongCodex.TermText"]。挂入该窗口的控件可用 TryFindResource 查找。传入已排版正文，返回自动换行的 WPF 容器。无匹配时保留原文。正文采用 Hyperlink，按最长词优先，每个区域每个词只关联首次出现。单字歧义词如“吃”“符”在缺乏动作或计数上下文时保留普通文本。无新的分析调用。
- 同时只展开一处简释。正文同巡刷新保留仍存在的术语，换巡、失效、最小化或离开复盘条目时清除。停止仍通过原撤销路径。对局中不进入全库。复盘允许从正文进入词条，保留原控件和滚动位置。
- 七类数据编译在 MahjongTerms.cs 中，不依赖外部下载。每个词条有稳定编号、分类、别名、日文、罗马字、定义、适用边界、牌例、文字、分析和关联编号。每张示意图按实际牌码生成牌名和重点，局部手牌、牌河与完整手牌在说明中区分。数量检查合并赤五和普通五。规则差异在有关词条单列。
- 收藏写入应用目录的 mahjong-favorites-v1.txt，每行只有一个词条编号。先写同目录新文件，完成后替换。损坏的收藏不覆盖，写入失败提示仅在当前窗口保留，本机不记录查询和牌局。只在用户操作收藏时写入。
- 入口仍在未连接对局助手与逐巡复盘标题。宽屏显示目录和正文，内容区低于 820 DIP 时切换为目录或详情。移除固定三词按钮、实战页首重复局况与点数。保留宝牌指示。引导、设置、确认、错误、临时记录风险、复盘摘要与回看按可核验信息显示。订阅确认仍说明发送对象、手牌、公开局面、合法动作、计算事实、Akagi 参考、每个有效决策最多一次与当前订阅影响。

## 校对记录

|类别|数量|核对重点与本地参考|
|---|---:|---|
|牌效|6|对照 Tiles/TileMath 与 Decision/Evidence 的向听及可见牌计数。完整一向听例为三面子、二三索与白东，摸白切东后听一四索。未见上限不等同于牌山余量。|
|牌形与待牌|7|按 Scoring/Shapes 的面子、雀头及待牌关系区分嵌张、边张、双碰、单骑与两面。局部示例说明其余面子假设。|
|防守|7|对照 Strategy/Defense 与 Scoring/Rules 的牌河和振听边界。无筋示例前三张属对家牌河，重点一筒为己方拟打牌。壁、筋与 One Chance 不承诺安全。|
|立直与振听|6|按 Scoring/Rules、Moves 的门前、舍牌与过和限制。立直后放过荣和与未立直临时振听分列。|
|操作与副露|9|按 Domain/Moves 与 Scoring/Moves 的牌源、组合和动作边界。两张同牌区分具体摸入张，暗杠保留门前。|
|役种与计分|9|按 Scoring/Yaku、Payments 的役、符、奖励和支付边界，赤五与普通五按同种牌处理。食断、赤五和供托规则差异单列。|
|局面与策略|5|按 Strategy/Placement 与点数增减核对顺位、打点与局部示例。押引、染手和弃和均为示意，不代入实局。|

## 复现与实测

在本卡根目录用 PowerShell 和仓库已有 .NET 10.0.405 x64、Python 3.13，锁定本地源。三个开关各自只使用独立合成目录。窗口项需要对应的合成窗口授权。

~~~powershell
$dot='../../scratch/tools/dotnet/dotnet.exe'
. ../../scratch/activate.ps1; $env:DOTNET_CLI_HOME="$pwd/scratch/sdk"; $env:NUGET_PACKAGES="$pwd/scratch/packages"; $env:TEMP=$env:TMP=(New-Item -Force -ItemType Directory scratch/tmp).FullName; $f=(Resolve-Path ../../scratch/feed).Path; $a="$pwd/scratch/art"; $b="$a/bin/App/release"; $env:APPDATA=$env:LOCALAPPDATA=$env:DOTNET_CLI_HOME; $cfg="$pwd/scratch/local.config"; if(!(Test-Path $cfg)){Set-Content -Path $cfg -Value '<configuration><packageSources><clear/></packageSources></configuration>'};
& $dot build dotnet/src/App/App.csproj --artifacts-path $a -c Release -p:AkagiLogClient=true -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -v:q -p:RestoreConfigFile=$cfg
& $dot build tests/Joint/CheckJoint.csproj --artifacts-path $a -c Release -p:CandidateDir=$b -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -p:RestoreConfigFile=$cfg -v:q
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --library
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --midpoint
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --window
& ../../scratch/tools/python/python.exe -B scripts/manage.py check
git diff --check f863d43..HEAD
~~~

App 与 CheckJoint 构建均零警告零错误。定向结果如下。

|检查|观察结果|
|---|---|
|--library|49 个独立编号与逐词正文、七类数量、所有别名与目标、复合词优先、输入法合成事件、双栏与窄屏、关联返回、无结果与空收藏重进、收藏持久化、损坏文件保护及写入受阻均通过。|
|--midpoint|先到参考、分歧、正式按钮试打二万和五万、返回首选、停止、出牌、旧键与非法动作、跨巡迟返、过期、临时记录提示、超时与暂停均通过。复盘仅看分歧第 2/2 条、本局第 3 次舍牌，手切正文进库后返回，滚动 45 → 45。|
|--window|自建合成候选窗口，168 DPI。1440×900 的知识库双栏和 580×740 的目录、详情以 Enter / Esc / Esc 走通，返回仍保留所选会话。1440×900 与 1120×760 的即时参考、双巡、迟返、长决策、撤销、存档往返和同批响应舍牌均通过。|

末轮离屏采样包括初始化、模拟门控及按钮交互。首轮 303 ms 即发布摸切五万，765 ms 模拟返回手切东，1821 ms 出牌。迟返场为 20、493、516 ms。各场一次模拟。跨巡为 20、455、883 ms，两次模拟。前三条记录无请求，第 4 条所在 Poll 直接发布 Akagi，未等候模拟返回。数值不代表实机首显。试打五万仍为 21 种、最多 76 张，首选手切东的 86 张只在相应详情或回看出现。正文示例为“本巡 Codex 建议手切东。Akagi 建议摸切五万。”

迭代时发现 WPF 句首或独立词条的文本范围可能漏读首尾词，补齐边界 Run 后逐词检查通过。首次复盘测试仅读取 TextBlock.Text，现用 TextRange 核对带链接的真实行文。窄屏牌例增加 20 DIP 顶部间距，复看 dictionary-narrow.png，四万上方三角与说明已分开。原合成窗口内容截图留在本卡 scratch，未入仓。

## 边界与待验

仅使用 WPF 合成事件，未接触系统输入或实际输入法。收藏故障通过目录占位和无效文件注入，未改全局权限。词库内嵌，检查了静态记录有效性和未识别文字回退，未损坏程序二进制。未跑无参数 Joint 分支，因其所用外部合成 chi 样本未在本卡树提供。未全测、实发、读取真实会话、推送、清理或发布。仍需 features 独立复验及 visual、qa 对同一联合候选签署复核，包括跨模块正文、实际交付包、125% 等条件。

## 视觉退回后的滚动与焦点复测

基于 2b3680a 原树继续。按上面的隔离构建步骤重建 App 和 CheckJoint，新增以下定向命令，限已授权的自建合成窗口。

~~~powershell
& $dot "$a/bin/CheckJoint/release/CheckJoint.dll" --library-window
~~~

- 原版自建窗口在 1120×760、168 DPI 冷开等待 800 ms 后，外层 Scroll 偏移 50.97 DIP，返回按钮顶部相对视口为 −28 DIP。首次聚焦当时发生在控件挂载前。
- 保留列表内部自动显示选中行的行为。目录未取得键盘焦点时，在 ListBox 处终止向外传播的 RequestBringIntoView。键盘浏览仍允许页面配合移动。首页进入时在搜索框首次 Loaded 后尝试聚焦一次，已有页面内焦点时不抢焦点。未添加定时回顶或应用级滚动处理。
- 修改后分别新建 1120×760 和 760×720 客户区的自有合成窗口，168 DPI。冷开、查询 genbutsu、清除和重查“现”四步偏移均为 0，返回按钮顶部均为 22.86 DIP。冷开与清除后的搜索焦点断言通过，窄屏向下键进入结果列表。页面主动滚至 95 DIP 后保持，现物进入筋后返回 95 DIP。复盘在 95 DIP 从“摸切”简释进库，词条页顶部偏移为 0，返回还原 95 DIP 与原记录。
- 同一构建的 --library、--midpoint 和 --window 均通过。两项构建零警告零错误。原 120 DPI 问题需由独立视觉路线在新版共同候选上重测。本树未调整系统缩放。旧审核结论不移用。
