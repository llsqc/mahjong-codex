# TASK-503 对比区中期证据

仅合成离屏。开发基线 67863e5。测试重用 tests/Joint/Program.cs 的半庄首巡手牌、摸入五万和 1p 指示牌，选取摸切五万与手切东两项动作，链接只读 TurnEvidence.Immediate 实算候选。按 Joint 合成例注入 Akagi 与 Codex 已核验结果，未调用客户端。复现了展示输入，不代表装配或真实耗时。

## 改前改后

以下摘自离屏 ComparisonView 展开后的实际文本树。强制展开只用于检查隐藏内容，截图中开关文案不代表鼠标操作。

| 状态 | 原显示 | 候选 |
|---|---|---|
| 先到 | 打出 五万，另列“Akagi 模型参考”及“首选 · Akagi · 打 五万 · 摸切　理由 Akagi 模型参考” | 仅 Akagi 参考 / 摸切五万 |
| 分歧 | “舍牌后向听数为5，改善牌中未见86张（含他家暗手等）。”出现 4 次 | 手切东后为五向听，最多还有86张有效进张。展开为“两种打法都是五向听。手切东的进张上限比摸切五万多10张。” |
| 试打 | 同一首选理由仍出现 3 次 | 本巡首选仍为手切东。摸切五万后为五向听，最多还有76张有效进张。 |
| 一致 | 同一理由出现 2 次 | 与 Akagi 一致。手切东后为五向听，最多还有86张有效进张。 |
| 缺证据 | 打点范围 未知　顺位目标 未知 | 两方建议不同，目前没有足够的信息比较这两种打法。 |
| 切到五万牌河依据 | 依据 舍5m，同种牌已知可见1张（含手牌）。对座位2（未立直）未确认现物。 | 五万尚未确认为对家的现物。计入手牌，与五万同种的牌已知可见1张。五万是无筋中张，系统估计风险时已考虑这一点。 |

改前、改后均先调用 Present 注入一次 Akagi 动作，在尚未生成候选或注入 Codex 时已完成首帧渲染。随后计算一次两动作牌效并注入一次分歧结果。各自模拟客户端与真实客户端调用均为 0，未测 Joint 服务调用或实机首显时间。两侧均为五向听，东 24 种、上限 86 张，五万 21 种、上限 76 张。试打区没有首选理由，右侧候选表仍列出两项指标供对照。无来源时不宣称联合分析中。试打不修改首选。更换决策或过期按宿主传入的有效快照撤销。

## 复跑

在 desktop503 树根执行。系统 Windows x64，.NET 10，锁定离线依赖。输出图片只写本树 scratch/compare/frames。无需窗口。

~~~powershell
. ../../scratch/activate.ps1
$env:DOTNET_CLI_HOME="$PWD/scratch/home"
$env:NUGET_PACKAGES="$PWD/scratch/packages"
dotnet restore tests/TASK-503/Compare.csproj --locked-mode --source ../../scratch/feed -p:NuGetAudit=false
dotnet build tests/TASK-503/Compare.csproj -c Release --no-restore -v:q
dotnet scratch/compare/bin/Release/net10.0-windows/Compare.dll
~~~

改前复现使用 git archive 67863e5 导出 dotnet/src 下 Desktop、Domain、Strategy、Tiles、App/UI/TurnEvidence.cs 和 dotnet/Directory.*.props、global.json 到独立 scratch/pre，复制本卡 tests/TASK-503。相同离线源、构建命令加 -p:DefineConstants=BASELINE，以编译时排除仅新版可用的断言。首次尝试仅在运行时跳过断言，因旧 API 缺少新属性而无法编译，已改用编译条件后复跑。原文见 scratch/baseline-joint.txt 与 scratch/result.txt。基线图 scratch/pre/scratch/compare/frames。

Release 两次均零警告零错误。新版 22 项检查通过，覆盖先显、分歧、试打、一致、缺/重复证据、过期、换巡、两家立直、现物与未确认、同牌手摸切及赤五。附加压力例更改对家牌河与立直标记并重算牌效，与上表首巡分开。仅控件级检查，未验证全链路服务、出牌回填、复盘往返、实窗 DPI、外部数据或正式交付。待 desktop、visual、qa 复核，保持 REVIEW。
