# TASK-505 · 第34批桌面文案复验

基线 40c5b53，初版文案与探针提交 98a5f0079a4717ea6734f2854d7dd9cb0ce51e28。第33项以文末 R1 离屏复验为准。以下“改前”按已交付 M1-2 对应代码记录，保留项也列实际全文。A 对应 tests/TASK-504/Program.cs 的原编号检查，B 对应 tests/TASK-505/Program.cs 的编号输出。只改语言和必要的展示条件。未改推理、策略、动作、依赖、查词接口或74词。

| 编号 | 改前 | 实际终稿 | 条件与理由 | 证据 |
|---|---|---|---|---|
|22|手切东和摸切五万都是五向听，但手切东的进张上限多10张。|手切东和摸切五万都是五向听，但手切东的进张上限多10张。|同巡、同向听，首屏直接说差额。|A22|
|23|按整手牌计算，手切东有24种有效进张，最多86张。摸切五万有21种有效进张，最多76张。|按整手牌计算，手切东有24种有效进张，最多86张。摸切五万有21种有效进张，最多76张。|展开补齐两个基数，不推测动机。|A23|
|24|手切东后是四向听，比摸切四筒更接近听牌。|手切东后是四向听，比摸切四筒更接近听牌。|下一巡手切东为35张，向听不同不减张数。|A24、new turn|
|25|手切东和摸切五万后都能听牌，但手切东的进张上限多10张。|手切东和摸切五万后都能听牌，但手切东的进张上限多10张。|两项向听强制置零的展示边界，保留原上限仅供测试，不能从听牌推断有役。|A25|
|26|双方都建议打出五万，但缺少手切或摸切信息，无法比较出牌方式。|双方都建议打出五万，但缺少手切或摸切信息，无法比较出牌方式。|缺标记只比较同牌。领域要求布尔值，因此直接测展示函数，另测合法同牌不同出法。|A26|
|27|目前只能确认两方的建议不同，现有数据不足以判断哪种打法更合适。|目前只能确认两方的建议不同，现有数据不足以判断哪种打法更合适。|缺两行时限制结论，单缺一方另指明动作。|A27、missing row|
|28|点“查看牌理”可查看这项操作的打点信息。|点“查看牌理”可查看这项操作的打点信息。|仅有打点，无顺位信息，指向对应按钮。|A28|
|29|暂时没有这项操作的分析数据。你可以返回首选。|暂时没有这项操作的分析数据。你可以返回首选。|试打缺证据且有返回命令。已有数据时只用候选76张。|A29、trial、return|
|30|宣告立直后，换牌会受到限制。|立直后通常要摸切，不能再随意调整手牌。|合法立直、门前、无已立直或向听冲突。说明限制，保留例外。听牌后的牌数称待牌。|B30、ready.png|
|31|选择默听可以保留换牌空间。|如果想保留调整手牌的余地，可以选择默听。|门前、未立直、零向听且同牌同出法可立直。核验原文含未确认和牌役时保留“目前尚未确认是否有役。”|B31-yaku、locked、missing、solo|
|32|碰二筒后，手牌将失去门前状态。过牌将放弃本次碰的机会，保留门前状态。|碰二筒可以凑成一副刻子，但会失去门前状态。如果这次不碰，就能保留门前状态。|只有碰与过且仍门前时用第二句。已副露不再声称门前，多种鸣牌并列。|B32、open、many、call.png|
|33|若放弃这次荣和，你将进入临时振听，自己下次摸牌前无法荣和。|如果这次放弃荣和，你会进入临时振听。解除前，所有待牌都不能荣和。|同次可荣和且本人未立直。练习房解除条件未核实，按词条24只说明影响范围。已立直和未知另分支。|R1 B33、locked、unknown、pon|
|34|如果打出东，系统估计你向对家放铳的风险为中等。|如果打出东，系统估计你向对家放铳的风险为中等。|估计明确对象。独立压力样例中东仅对对家是现物，下家风险较高。|A34、two threats|
|35|目前还不能确认东是对家的现物。算上你手里的牌，目前能看到1张东。|目前还不能确认东是对家的现物。算上你手里的牌，目前能看到1张东。|未确认现物与可见数分别表达，不据此推断危险度。|A35|
|36|对家立直后，已经有人打出过与东同种的牌，对家当时没有荣和。|对家立直后，已经有人打出过与东同种的牌，对家当时没有荣和。|限定同种牌通过的对象和时间，兼容普通五与赤五。|A36|
|37|查看风险依据 ＋ ／ 收起风险依据 −|查看风险依据 ＋ ／ 收起风险依据 −|指明展开对象，与查看牌理区分。|A37 open、close|
|38|同分 · 顺位未知|同分，顺位待定|本人同分不按座次猜名次。缺持点仍为“顺位未知”。|B38/39|
|39|暂列第 2 · 落后 2,000 点|暂列第2，距上一名还差2,000点|按最近更高分计算。上方有并列改为“暂列第3，距上一档分数还差2,000点”。独自领先为“暂列第1”。|B38/39、narrow.png、Task211|

B33 已立直为“你已立直。如果这次放弃荣和，就会进入立直振听，本局不能再荣和。”未知为“如果这次放弃荣和，你会进入振听。由于无法确认你是否已立直，也无法判断振听会持续多久。”选择碰且同一来牌可荣和时先说明放弃荣和。B31 锁定状态与动作列表不一致、缺向听时，比较区为“现有信息不足以比较立直和默听。”这些是显示分支的合成输入，未测试合法动作生成器。B 的手牌通过 State.ValidateAction，候选向听和上限由测试指定。A 的首巡、压力、下一巡分别调用既有 TurnEvidence.Immediate，五万上限按局面分别为76和75张，下一巡东为35张。

## 在 desktop505 根复跑

~~~powershell
. ../../scratch/activate.ps1
$env:DOTNET_CLI_HOME="$PWD/scratch/home"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
dotnet restore dotnet/tests/Desktop.Tests/Desktop.Tests.csproj --locked-mode --source ../../scratch/feed -p:NuGetAudit=false
dotnet test dotnet/tests/Desktop.Tests/Desktop.Tests.csproj --no-restore -c Release --filter "FullyQualifiedName~Task211Tests.HomeUsesOnlyCurrentFactsAndSeparatesDuplicateDraw" -v:q
dotnet restore tests/TASK-504/Check.csproj --source ../../scratch/feed -p:NuGetAudit=false
dotnet build tests/TASK-504/Check.csproj -c Release --no-restore -v:q
dotnet scratch/m1/bin/Release/net10.0-windows/Check.dll
dotnet restore tests/TASK-505/Copy.csproj --source ../../scratch/feed -p:NuGetAudit=false
dotnet build tests/TASK-505/Copy.csproj -c Release --no-restore -v:q
dotnet scratch/copy/bin/Release/net10.0-windows/Copy.dll
dotnet scratch/copy/bin/Release/net10.0-windows/Copy.dll --window
~~~

最后一条仅限获准的合成窗口，程序持有 Local\MahjongCodex.CheckJoint.WindowFocus 互斥锁，仅绘制自己的客户区。系统缩放175%。scratch/copy 内 ready.png 1440×900、call.png 1120×760、ron.png 760×720、narrow.png 580×740 额外125%布局。确认标题唯一、顺位单行、正文挂载，窄窗核实数字与点字同排。首次导出漏算布局变换，已按变换后的客户区重新生成。构建初测 switch 的可空下标需括号，已修正。

最终 Release 两探针零警告错误。旧211单例基线第46行失败，试打既有逻辑隐藏打点，旧期望“打点未知”。改成断言确在试打且打点为空，顺位由前缀改精确全文，复跑1/1通过，见 scratch/old211.txt、scratch/new211.txt。A 81/81，见 scratch/m1-after.txt。B 离屏23/23，含窗口31/31，见 scratch/copy/text.txt、window.txt。无真实客户端或模拟请求。未测游戏、真实数据、全量回归、宿主最终装配、完整交付包与逐页视觉。待 desktop、visual、qa 独立复核。

## 第33项 QA 退回修订 R1

dce1f4b 的“如果这次放弃荣和，在你下次摸牌前就不能再荣和。这段状态称为临时振听。”指定了练习房未核实的解除时间。未立直过牌现按表中第33项逐字核对。同牌碰的全文为“如果这次放弃荣和，你会进入临时振听。解除前，所有待牌都不能荣和。碰二筒可以凑成一副刻子，但会失去门前状态。”已立直、未知分支不变。

沿用上文激活与离线 restore，复跑下列定向命令。Release 零警告错误，23/23 通过。未开窗，旧 scratch/copy 截图与输出只证明初版，更新后的窗口待二级复验。

~~~powershell
dotnet build tests/TASK-505/Copy.csproj --no-restore -c Release -v:q -o scratch/copy-r1
dotnet scratch/copy-r1/Copy.dll | Tee-Object scratch/copy-r1/text.txt
~~~
