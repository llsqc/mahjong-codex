# TASK-415 第33批 M1 定向自测

生产与探针提交 6445f0dd5f9cebd45ec588ef1ea03bcba3160a98，含前序 da8721c8720ca73eddfc4e4672e651a143830226。下文所有 M1 项均对应此代码。以合成窗口、输入、模拟服务和本地空目录复核，正式包与 D1 图形装配待联合验证。

## 词条与交互

- [逐词核对](catalog.md)对应 7.3 的编号 1–74。10 类依次为 11、13、6、12、9、8、4、5、3、3 条。按编号将正文和关联与本机样稿比对，保留 49 个旧 ID，新增 25 个 ID。204 条关联只指向已收录词条，遍历现物可达 74 项，探针逐个核对关联按钮。产品仅使用随程序集构建的 C# 记录。
- 21 幅分组示例含样稿范围内 19 幅及补充的一向听、普通五与赤五，另有顺位点差表。按每组 0 基下标标记。平和按 3+3+3+3+2 共 14 张展示，和牌张二筒。现物区分对家舍牌和自己的候选。立直牌例分保留、打出、两种待牌。34 加杠被抢不能补摸，35 大明杠不恢复门前。四个正文调整分别为 04 补整手限制、14 解释舍牌振听并折叠立直后的通过牌、24 不对未知房规承诺解除时点、46 将两种点差移入表内。分类依据、经验推演和房规限制见词条的折叠区。
- D1 按 TileFace 所在程序集的固定类型缓存 Groups 和 Table 强类型委托。当前树未包含 TASK-504，验证文字回退按角色逐组展示、表格按每行标题和值呈现，不合入其他路线。需在联合包核对图形组件、读屏、焦点和实际比例。
- 两条路径均逐层返回。现物 → 舍牌振听 → 牌河 → 可见牌，立直 → 默听 → 有役 → 役牌。词条简释可打开详情。正文长词优先，跳过示例路径、文件名、昵称和诊断码，避免“隔壁”“符合”“一番话”误识别。未识别内容保留原文。
- 检索测试逐项校验词名、稳定编号及所有别名，含「現物」「げんぶつ」「GeN butsu」「riichi」「トイツ」「toitsu」。对子独立，役种返回本期四项。合成 IME 开始与提交只影响结果列表，确认选择再切换文章。宽度判断输入 819/820/821 DIP 验证单栏和双栏。实窗按 Down、Enter、Esc 返回原会话选择。
- 冷开、查询、清条件、再查询，1120×760 与 760×720 DIP 客户区，168 DPI，页首偏移均 0，来源按钮顶部 22.86 DIP。展开规则与别名后，关联往返分别恢复 66.86、95 DIP，复盘往返均恢复 95 DIP。早期测试发现复盘只恢复位置，焦点未回原词。调整为原视觉树重新挂载后恢复焦点，实窗追加 IsKeyboardFocused 断言通过。离屏复盘第1局第3次舍牌、分歧2/2、滚动45→45，筛选和原文未变。

## 按计划附录核验文案

| 项 | 触发与实际显示 | 检查结果与决定 |
|---|---|---|
| 09 | 开启后“设置已保存。请回到‘对局助手’，刷新并选择本次练习。”关闭后提示点击“选文件”手动选择本次练习的日志 | 两次实际保存并重读本卡合成设置。关闭无刷新提示 |
| 10 | 非法路径保存提示“未能保存 Akagi 设置。请检查路径和设置目录的写入权限后重试。”启动提示“未能启动 Akagi。请检查程序位置和访问权限。” | 经按钮进入本地路径校验，未执行进程探测或启动。两者均无导出提示 |
| 10 | JournalCommands 导出无效编号提示“导出失败。请检查记录、目录权限和文件名。已有同名文件不会被覆盖。” | 同名哨兵不变。保留 CreateNew 和异常传播。统一界面无导出按钮，旧命令行宿主的通用错误输出未改 |
| 14 | Akagi 建议摸切五万，Codex 还在分析。→ Codex 建议手切东，Akagi 建议摸切五万。 | 单巡不重复标题，两巡同时显示时保留“本巡” |
| 15 | 本巡建议已失效，仅供回看。当时 Codex 建议手切东，Akagi 建议摸切四筒。若手切东，手牌会是四向听，未见的有效进张最多有35张。 | 失效清空试打，保留可核验依据与未知格式。上一巡五向听最多86张单列 |
| 16 | 上一巡 Akagi 建议摸切五万。Codex 对上一巡的分析尚未完成，结果仅供回看。 | 迟返仅更新上一巡，下一巡仍显示四筒参考 |
| 17 | Codex 未能在本巡时限内返回结果，当前仍显示 Akagi 的建议。（错误码：timeout） | 仅在有效参考上显示，busy 与暂停分支独立 |
| 40 | 仅检查实时记录。重建的舍牌无法确认当时的显示情况，仍可在全部舍牌中查看。 | 逐巡与明细共享 LiveIssue。合成5实时+1重建，分别为249毫秒、250毫秒、无匹配、无首显、已过期、重建。异常同得第1、3、4、5条，全部6条，纯重建异常0。明细重建行不重复“未记录显示” |
| 41 | 读档失败“无法读取这份练习记录。请重新选择记录，或检查存档目录的访问权限。”空记录“这份练习记录没有本人舍牌。”空筛选“本次筛选没有结果。请选择其他局次或切换到全部舍牌。” | 缺失编号、空列表、无分歧分别核验，避免失败误导筛选 |
| 55 | 可选操作。未记录建议，无法确认实际操作。匹配耗时未记录，首次显示时间未记录。 | unknown 无过牌和毫秒。被动且明确 pass 才按记录显示实际过牌。中断、未观察到响应、荒牌流局有独立说明。匹配和首显均 0 时都显示0毫秒，匹配123毫秒而未首显时只显示前者数字 |
| 60 | 可输入中文名、日文名、别名或罗马字 | 检索结果不替换当前正文 |
| 61 | 退出收藏筛选 | 退出只切换收藏，关键词分类独立 |
| 62 | 你还没有收藏词条。选择“清除条件”可查看全部词条。 | 取消最后收藏保留原词，重进仍提示不在结果中 |
| 63 | 当前条件下没有匹配的词条。可以换个关键词，或选择“清除条件”重新查找。 | 空结果保留阅读位置，可直接重搜 |
| 64 | 无法读取原有收藏，你仍可正常查词。这个窗口里的收藏更改只保留到窗口关闭。 | 畸形收藏不覆盖，仍能打开关联 |
| 65 | 这次收藏更改尚未保存到本机。关闭窗口后可能丢失，请检查收藏目录的写入权限。 | 同名目录模拟写失败，内存收藏保留 |
| 66 | 返回目录、返回「现物」、返回复盘、返回对局助手 | 按目标分别返回，焦点与折叠实窗通过 |
| 67 | 对家的牌河节选、你准备打出等角色标签 | 按角色取代统一提示，文字回退保留关键牌括号 |
| 68 | 原来手里有四筒和六筒，新摸入的五筒补成了顺子。只有整手牌的向听数也随之下降，五筒才算有效进张。 | 分原有搭子、新摸入、补成顺子展示 |
| 69 | 某家打过的牌就是对这家的现物。受舍牌振听限制，这家不能荣和你打出的同种牌。 | 其他两家另判，立直后通过牌见补充 |
| 70 | 规则补充与出处 | 避免把经验作为确定房规。规则示例沿用复审资料，未联网查证或核实特定练习房 |

## 离线复现

在 feat-415 根目录运行。两个 Release 构建 0 警告、0 错误。仅本机 feed 与隔离缓存。

```powershell
$dot='../../scratch/tools/dotnet/dotnet.exe'
. ../../scratch/activate.ps1;
$env:DOTNET_CLI_HOME="$pwd/scratch/sdk";
$env:NUGET_PACKAGES="$pwd/scratch/packages";
$env:TEMP=$env:TMP=(New-Item -Force -ItemType Directory scratch/tmp).FullName;
$f=(Resolve-Path ../../scratch/feed).Path;
$a="$pwd/scratch/art";
$b="$a/bin/App/release";
$env:APPDATA=$env:LOCALAPPDATA=$env:DOTNET_CLI_HOME;
$cfg="$pwd/scratch/local.config";
if(!(Test-Path $cfg)){Set-Content -Path $cfg -Value '<configuration><packageSources><clear/></packageSources></configuration>'};
& $dot build dotnet/src/App/App.csproj --artifacts-path $a -c Release -p:AkagiLogClient=true -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -v:q -p:RestoreConfigFile=$cfg;
if(!$LASTEXITCODE){& $dot build tests/Joint/CheckJoint.csproj --artifacts-path $a -c Release -p:CandidateDir=$b -p:TargetPlatformDisplayName=Windows -p:RestoreLockedMode=true -p:NuGetAudit=false --source $f -p:RestoreConfigFile=$cfg -v:q}
foreach($probe in '--library','--midpoint','--window','--library-window','--layout'){
    & $dot "$a/bin/CheckJoint/release/CheckJoint.dll" $probe
}
```

原基线 0ff04a2ae9667d4b9cc196f238b1321e15858a46 的 --library 49词、7类及 --midpoint 通过。首轮 Akagi 331ms，联合 798ms。候选一次观察为333ms、952ms，均为合成分段放行，首显不等 Codex。计时受调度和测试等待影响，不能推断实际性能。首巡请求1次，双巡共2次。首选86、试打76、下一巡35，实战查词无完整词条入口，无额外请求。

## 探针与证据

下列均在本树 scratch，未提交截图。五项均通过。除窗口截图外，输出由控制台返回。

| 探针 | 本地目录 | 观察 |
|---|---|---|
| --library | joint-9dc4093cb3e748f1a4654f72154da5e1 | 全词条、收藏与故障、目录和两条阅读路径、09/10/40/41/55 的控件、文案和合成分支。混合样例通过向逐巡注入 PracticeGame 和正式明细 Write 核对，未将注入视为持久化验收 |
| --midpoint | joint-8ee9f70e57e2494aac078395b2edfdd2 | 同巡、试打、撤销、跨巡、迟返、过期、错误与旧档返回 |
| --library-window | joint-e916252bdb9044b792d81d43ece2abf6 | 冷开、焦点、折叠和非零滚动 |
| --window | joint-fe84173bac51410da83866bd0aa35c8a | dictionary-wide、dictionary-query、dictionary-narrow、dictionary-riichi、dictionary-ukeire、dictionary-furiten、dictionary-juni、dictionary-pinfu、dictionary-pinfu-125 等 PNG。125 为 LayoutTransform 模拟，不改真实 DPI。实际宿主 168 DPI，客户区 1440×900、1120×760、580×740 DIP |
| --layout | joint-d27ad3411fdd4af596608f1963c60f04 | 外窗 1120×760 DIP 的 outer1120.png，正文“多10张。”同排，标题各一次，试打不串数，多值 1350 组通过。另已适配联合版从 ExplanationBody 检查差值，从 DifferenceBody 检查24种86张、21种76张，待联合复验 |

未做实际输入法、真实服务、真实日志、真实对局或全测。尚需同包复核新桌面文案、图形 D1 与旧版对照，不提前进入后续词条。
