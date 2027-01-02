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

## 完整交付续派定向复测

续派基线 d7e189c，沿用以上构建命令和探针，不覆盖中期证据。当前程序默认输出改至 scratch/compare/full。按上文激活与离线构建后，在开发树根执行以下命令。第二条仅限获准运行自建合成窗时使用。

~~~powershell
dotnet scratch/compare/bin/Release/net10.0-windows/Compare.dll | Tee-Object scratch/full-result.txt
dotnet scratch/compare/bin/Release/net10.0-windows/Compare.dll --window | Tee-Object scratch/full-window.txt
~~~

Release 零警告、零错误。无参数 22+15 项通过。加 --window 为相同的中期 22 项和 21 项续派检查，共 43 项通过。自建 MainPanelWindow 仅放 ComparisonView 与测试命令，展示用快照为合成输入。按钮验证使用已绑定命令及 WPF 路由事件。只以 RenderTargetBitmap 绘制该窗客户区和窗口自身背景。当前 WPF 缩放 175%，未改系统设置，未缩放截图。

| 文件（scratch/compare/full） | 窗口 DIP | 客户区像素 | 内容 |
|---|---|---|---|
| wide.png | 1440×900 | 2496×1511 | 分歧展开 |
| compact.png | 1120×760 | 1936×1266 | 全部四个候选、试打与返回 |
| narrow.png | 800×720 | 1376×1196 | 长正文换行 |
| call.png | 1120×760 | 1936×1266 | 碰与过牌比较 |

沿用 Joint 首巡动作及首显顺序。展开仍为“两种打法都是五向听。手切东的进张上限比摸切五万多10张。”试打只在候选表保留首选数据，分析正文为“摸切五万后为五向听，最多还有76张有效进张。”进入试打后首选预估打点随之隐藏。无对比控件时仍能访问旧操作列表。新增样例均仅检查展示逻辑，不测试引擎合法性或真实首显耗时，模拟和真实模型调用均为 0。

- 两家立直另行计算，牌河多一张东，五万上限变为 75 张。原中期风险句现移到推荐正文，实际为“对家已立直，东是对家的现物。下家已立直，系统估计打出东时向下家放铳的风险较高。”对家依据为“对家此前打出过与东同种的牌。计入手牌，与东同种的牌已知可见2张。”不再重复安全句。
- 测试用鸣牌事实“用2p、2p碰座位1的2p，失去门前状态。”呈现为“碰二筒后，手牌将失去门前状态。”展开“过牌将放弃本次碰的机会，保留门前状态。”另测过荣和、立直与默听、已知自舍振听。测试中的立直数据为独立注入的展示边界。
- 先注入快照再把控件挂入自建窗口。窗口资源提供可换行 TextBlock 作为假工厂，检查推荐、分歧、风险依据收到原文，状态更新不重建相同正文，换巡移除旧元素，撤销清空，未挂载或工厂抛错时保留文本。未依赖另一开发线代码。
- 开发过程中修正了可空立直状态的语法歧义，后续核图将鸣牌展示样例改为持有两张二筒的 13 张手牌，补齐必填 draw 空值后复跑通过。客户区导出补上窗口自身背景。
- 待共同交付版验证真实查词控件及键盘交互、复盘衔接、125% 与现有缩放的逐页对照。上述自测不能替代 desktop、visual、qa 独立审核。
