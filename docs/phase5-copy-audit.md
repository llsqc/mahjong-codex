# 第五阶段 · 当前交付版文案审查

2027-01-02　｜　Batch32-Layout-1　｜　开发基线 ad53013 · 总控业务 c2c418c

## 建议先处理哪几项

**先避免误导，再改善解释，最后统一短标签。** 70 项审查意见包括 5 项 P0、53 项 P1、12 项 P2。43 项以改字为主，27 项需要按状态选文、补字段或调整展示。相同机制在不同入口分别列出，数量不能当作独立缺陷数。

| 先看 | 容易产生的误解 | 验收场景 |
|---|---|---|
| 09 | 已关闭自动发现，保存后仍要求刷新 | 开关各保存一次。关闭时应引导手动选文件，开启时才引导刷新。 |
| 10 | 保存路径或启动失败，却收到保护导出文件的提示 | 分别模拟保存、启动失败。只提当前操作，不判断文件已被覆盖。 |
| 40 | 同名筛选在逐巡和恢复明细里得到不同范围 | 用同时含实时和重建片段的记录，核对同一范围的结果。重建缺少显示时间不能证明当时未显示。 |
| 41 | 无法读档时，界面仍让用户切换筛选 | 分别模拟文件无法读取、正常读取但无匹配项，两者只出现对应说明。 |
| 55 | 内部操作码、未知结果和缺失耗时直接显示给玩家 | 覆盖可选、被动、未知、中断与流局等记录。没有时间就不加毫秒单位。未知不作过牌。 |

## 阅读口径

- **原文来源**　沿正式桌面入口检查对局助手、偏好设置、分析、逐巡复盘、恢复明细和知识库界面。对照[第32批验收](layout-review.md)、[第31批验收](full-delivery-review.md)、[文案规范](analysis-copy-draft.md)和[知识库设计](mahjong-library-draft.md)。分析文本结合既有合成窗口样例，其他分支以源码为准。没有重新开窗、读取真实日志或发起推理。
- **对照表**　“当前”列保留现有字串、选段或动态模板，合并展示时用“／”分隔，空格和换行做了整理。花括号代表运行时字段，带示范数值的建议稿只说明写法。“建议”列全部未实施。末列链接指向本次业务基线对应文件的行号，首项是主出处，其他是触发条件。
- **优先级**　P0 可能误导下一步操作或对记录的理解，P1 影响解释、术语和阅读连贯性，P2 为可选精简。文字项仍需核对布局。分支项不能整句无条件替换。
- **范围**　不把演示模式、旧命令行、内部诊断和未接入入口当成默认界面。恢复明细实际调用 PracticeReview.Write，故纳入审查。知识库只审入口、检索、收藏、通用说明和代表性词例，49 条规则、牌例与别名逐条校对留至第六阶段。未逐一触发系统对话框及所有异常组合。

## 推荐保留的表达

1. 保留“本巡概览”“本巡建议”“候选分析”的分工，以及“手切东”“摸切五万”等动作标签。按钮和表头不必强行扩成完整句。
2. “两种打法都是五向听。手切东的进张上限比摸切五万多10张。”已经完整。第23项只建议在展开比较时补两个基数。上限并非牌山存量，差值不能证明更安全、和牌率更高或模型选择的动机。
3. 风险摘要和展开依据已经分层。沿用“风险等级是估计，无法据此确定放铳概率。未见的进张也可能在他家手中。”不能仅凭一张可见牌推断具体对手的手牌。
4. 实时对比两方建议，复盘比较实际舍牌与存档参考。旧记录里没有的当巡理由、首显时间、风险和候选数据一律不补写。授权确认保留发送内容、接收方、调用次数与订阅影响。

## 问题清单与修改前后对照

### 1. 入口与设置（12 项）

| 编号与优先级 | 当前 | 建议 | 问题及适用条件 | 来源 |
|---|---|---|---|---|
| 01 · P2 · 文字 | 准备开始对局 | 准备连接练习桌 | 标题没有交代本页要完成的动作。 | [PracticeDesk L169](../dotnet/src/App/Unified/PracticeDesk.cs#L169) |
| 02 · P1 · 文字 | 选文件 | 选择日志文件 | 点开后选定文件会直接进入确认框。若保留短按钮，在旁写“选定文件后，核对路径并确认开始分析”。 | [PracticeDesk L179](../dotnet/src/App/Unified/PracticeDesk.cs#L179) · [PracticeWindow L196](../tools/Practice/PracticeWindow.cs#L196) |
| 03 · P1 · 文字 | 看到“已连接”并提示等待开局后再发牌。助手只读取新增记录，不操作网页。 | 请等到助手显示“已连接”和“等待开局”后再发牌。助手只读取所选日志中新追加的一场练习，不会操作网页。 | 把时机与数据范围放在同一处。 | [PracticeDesk L185](../dotnet/src/App/Unified/PracticeDesk.cs#L185) · [PracticeWindow L192](../tools/Practice/PracticeWindow.cs#L192) |
| 04 · P1 · 文字 | 会话按最近写入时间排列。请核对练习桌，连接后再发牌。 | 最近写入的会话排在最前面。请核对目录和时间，确认是本次练习后再开始分析。 | 最新一条可能已自动选中，时间最新不能证明选对了桌。 | [PracticeWindow L169](../tools/Practice/PracticeWindow.cs#L169) · [PracticeWindow L166](../tools/Practice/PracticeWindow.cs#L166) |
| 05 · P1 · 文字 | 无法自动发现。请手动选文件或检查 Akagi 路径。 | 未能查找练习会话。请手动选择 inspector.jsonl，或到“偏好设置”检查日志目录。 | 说清查找对象和设置入口，与“未发现会话”区分。 | [PracticeWindow L171](../tools/Practice/PracticeWindow.cs#L171) · [ClientPages L141](../dotnet/src/App/Unified/ClientPages.cs#L141) |
| 06 · P2 · 文字 | 这些偏好只在本次运行期间生效。每场练习开始前都会请你确认设置。选择仅本地 Akagi 时不会调用 Codex。 | 赛制、分析方式和窗口置顶仅在本次运行期间有效。每场开始前仍需确认。选择“仅本地 Akagi”时不会调用 Codex。 | 避免把另行保存的路径也理解为临时设置。 保存设置仅用于下方的 Akagi 配置。 | [PracticeDesk L155](../dotnet/src/App/Unified/PracticeDesk.cs#L155) · [ClientPages L215](../dotnet/src/App/Unified/ClientPages.cs#L215) |
| 07 · P2 · 文字 | 高级设置  ·  完整 Akagi 路径 ／ 启动完整 Akagi ／ 确认启动原版 Akagi | 高级设置 · 原版 Akagi 路径 ／ 启动原版 Akagi ／ 确认启动原版 Akagi | 统一同一程序的名称。若以后支持多种发行版，另列版本信息。 | [ClientPages L141](../dotnet/src/App/Unified/ClientPages.cs#L141) · [ClientPages L216](../dotnet/src/App/Unified/ClientPages.cs#L216) · [ClientPages L219](../dotnet/src/App/Unified/ClientPages.cs#L219) |
| 08 · P1 · 文字 | 自动发现最新会话 | 刷新时查找最近的练习会话 | 实际刷新最多列出 10 个候选，并非自动连接。 | [ClientPages L197](../dotnet/src/App/Unified/ClientPages.cs#L197) · [PracticeWindow L162](../tools/Practice/PracticeWindow.cs#L162) |
| 09 · P0 · 分支 | 设置已保存。请返回对局助手，刷新会话后选择本次练习。 | 开启时：设置已保存。请回到“对局助手”，刷新并选择本次练习。关闭时：设置已保存。自动发现已关闭，请回到“对局助手”手动选择日志文件。 | 保存后无条件要求刷新，关闭自动发现时刷新会直接返回。按已保存的 Discover 分支。 | [ClientPages L215](../dotnet/src/App/Unified/ClientPages.cs#L215) · [PracticeWindow L161](../tools/Practice/PracticeWindow.cs#L161) |
| 10 · P0 · 分支 | 无法读写本机文件。请检查文件位置和目录权限。导出时会保留同名文件。 | 保存失败时：未能保存 Akagi 设置。请检查设置目录的写入权限后重试。启动失败时：未能启动 Akagi。请检查程序位置和访问权限。 | 通用异常把导出说明带到路径设置等无关操作。按调用动作给出提示，适用的导出保护信息留在导出操作。 | [ClientPages L189](../dotnet/src/App/Unified/ClientPages.cs#L189) · [ClientPages L215](../dotnet/src/App/Unified/ClientPages.cs#L215) · [ClientPages L216](../dotnet/src/App/Unified/ClientPages.cs#L216) |
| 11 · P1 · 分支 | 无法完成这项操作。请核对文件路径、练习记录和局巡范围后重试。 | 读取记录时：无法打开所选练习记录。请确认文件仍在原目录，并检查记录是否完整。 | 不能在所有场景都让用户检查三个无关对象。此文只用于读档失败。 | [ClientPages L189](../dotnet/src/App/Unified/ClientPages.cs#L189) · [ReviewPages L60](../dotnet/src/App/Unified/ReviewPages.cs#L60) |
| 12 · P1 · 文字 | 助手会把你的手牌、公开局面、合法动作、计算事实和 Akagi 参考发送给 Codex。每个有效决策最多请求一次，消耗当前订阅额度。 | 联合分析会将你的手牌、公开局面、合法动作、本地计算结果和 Akagi 的建议发送给 Codex。每次有效决策最多请求一次，会消耗当前订阅额度。 | “计算事实”像内部字段。整框必须保留所选路径、赛制、读取范围、本地保存内容、不代操作和取消选项。 | [PracticeWindow L190](../tools/Practice/PracticeWindow.cs#L190) · [PracticeWindow L192](../tools/Practice/PracticeWindow.cs#L192) |

### 2. 实时状态与异常（9 项）

| 编号与优先级 | 当前 | 建议 | 问题及适用条件 | 来源 |
|---|---|---|---|---|
| 13 · P1 · 文字 | 正在检查 Codex 订阅与隔离环境，请等待就绪后再发牌。 | 正在检查 Codex 订阅和隔离环境。请等到助手显示已连接并等待开局后再发牌。 | 预检完成与连接成功是两个时点。 | [PracticeWindow L278](../tools/Practice/PracticeWindow.cs#L278) |
| 14 · P2 · 文字 | 本巡 Codex 建议手切东。Akagi 建议摸切五万。 | 本巡，Codex 建议手切东，Akagi 建议摸切五万。 | 第32批合成窗口。合成样例。并列句共用巡次，保留来源和手切、摸切。 | [PracticeCopy L42](../dotnet/src/App/Unified/PracticeCopy.cs#L42) · [PracticeCopy L52](../dotnet/src/App/Unified/PracticeCopy.cs#L52) |
| 15 · P1 · 文字 | 本巡建议已失效，仅供回看。 ／ 上一巡仅供回看。 | 本巡的建议已失效，请勿再按此操作。 ／ 上一巡的建议仅供回看。 | 分别说明本巡过期与上一巡回看，不能把失效建议作为当前指令。 | [PracticeCopy L52](../dotnet/src/App/Unified/PracticeCopy.cs#L52) · [PracticeCopy L69](../dotnet/src/App/Unified/PracticeCopy.cs#L69) |
| 16 · P1 · 文字 | 上一巡仅供回看。Akagi 建议摸切五万。Codex 仍在分析上一巡。 | 上一巡，Akagi 建议摸切五万。Codex 对该巡的分析仍在进行，结果仅供回看。 | 合成样例。明确迟返结果属于已经结束的那一巡。 | [PracticeCopy L69](../dotnet/src/App/Unified/PracticeCopy.cs#L69) · [PracticeCopy L71](../dotnet/src/App/Unified/PracticeCopy.cs#L71) |
| 17 · P1 · 文字 | Codex 未能及时返回结果（timeout），本巡仍显示 Akagi 的建议。 | Codex 未能在本巡时限内返回结果，当前仍显示 Akagi 的建议。（错误码：timeout） | 优先读到影响。只在参考仍有效时这样写，保留诊断码。 | [PracticeCopy L57](../dotnet/src/App/Unified/PracticeCopy.cs#L57) |
| 18 · P1 · 分支 | 本场 Codex 暂停（{Failure}）· 仅显示 Akagi | 本场联合分析已暂停。接下来只显示 Akagi 的建议。（原因：{Failure}） | 这是状态源模板，有建议时部分已有转换。核对无建议分支，不把整场暂停写成本巡超时。 | [PracticeCopy L60](../dotnet/src/App/Unified/PracticeCopy.cs#L60) · [JointAnalysis L203](../tools/Practice/JointAnalysis.cs#L203) |
| 19 · P1 · 分支 | 本场已停止或超时。请在逐巡复盘的“记录恢复与明细”中查看未完成记录。 | 主动停止时：已停止本场分析。如需查找临时记录，请打开“逐巡复盘”中的“记录恢复与明细”。超时时：本场分析已超时，连接已停止。请到“逐巡复盘”的“记录恢复与明细”查找临时记录。 | 只有可靠的取消来源才能区分。无法判断时用“本场分析已停止”并保留入口。 | [PracticeWindow L393](../tools/Practice/PracticeWindow.cs#L393) · [PracticeWindow L250](../tools/Practice/PracticeWindow.cs#L250) |
| 20 · P1 · 文字 | 本场结束，无本人舍牌 | 本场练习已结束，记录中没有你的舍牌。 | 用记录范围限定结论，避免断言玩家从未操作。 | [PracticeWindow L258](../tools/Practice/PracticeWindow.cs#L258) |
| 21 · P1 · 文字 | Codex 预检失败（{e.Code}）。本场未开始联合分析，请检查客户端或选择仅本地 Akagi。 | 联合分析未能启动。请检查 Codex 客户端后重试，或选择“仅本地 Akagi”。（预检错误码：{e.Code}） | 先告诉用户本场是否已开始，不把失败归因于未经确认的账号问题。 | [PracticeWindow L389](../tools/Practice/PracticeWindow.cs#L389) |

### 3. 本巡建议、打法比较与风险（18 项）

| 编号与优先级 | 当前 | 建议 | 问题及适用条件 | 来源 |
|---|---|---|---|---|
| 22 · P1 · 文字 | 手切东后为五向听，最多还有86张有效进张。 | 手切东后为五向听。按目前可见的牌计算，最多还有86张有效进张。 | 第32批合成窗口。合成首选。只在需要解释上限时加限定，已显示同一解释的卡片可保留原句。 | [ComparisonCopy L59](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L59) · [ComparisonCopy L62](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L62) |
| 23 · P1 · 分支 | 两种打法都是五向听。手切东的进张上限比摸切五万多10张。 | 两种打法都是五向听。手切东的进张上限为86张，比摸切五万的76张多10张。 | 第32批合成窗口。合成分歧。展开层列出两个基数，首屏不重复。只比较同巡、同向听、同口径的两项上限，不推断模型动机。 | [ComparisonCopy L87](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L87) · [ComparisonCopy L90](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L90) |
| 24 · P1 · 分支 | {c.Play}后为{Shape(x)}，{a.Play}后为{Shape(y)}。 | 手切东后为四向听，摸切四筒后为五向听。就向听数而言，手切东离听牌更近一步。 | 示范代入，非实测牌局。仅对相差一向听的情况说“一步”，不能据此断定综合收益更高。 | [ComparisonCopy L87](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L87) |
| 25 · P1 · 分支 | 两种打法都是{Shape(x)}。 | 向听数为零时：两种打法打出后都能听牌。 | 避免生成“两种打法都是听牌”，也不要把听牌写成已具备和牌条件。 | [ComparisonCopy L87](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L87) · [ComparisonCopy L13](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L13) |
| 26 · P1 · 分支 | 双方都选择了{c.ShortLabel}，无法比较出牌方式。 | 双方建议打出同一种牌，但缺少手切或摸切信息，无法比较出牌方式。 | 仅用于动作相同而标记缺失的比较分支。能写具体牌名时保留。 | [ComparisonCopy L84](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L84) |
| 27 · P1 · 分支 | 目前没有足够的信息比较这两种打法。 | 目前只能确认两方的建议不同，现有数据不足以判断哪种打法更合适。 | 仅适用于确有分歧又没有可比依据的状态。缺某一项时明确写缺什么。 | [ComparisonCopy L98](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L98) |
| 28 · P1 · 分支 | 可展开查看这项操作的打点或顺位信息。 | 点“查看牌理”可查看这项操作的打点或顺位信息。 | 复用可见按钮名。只展示实际存在的字段，若无详情入口则不提示点击。 | [ComparisonCopy L69](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L69) · [ComparisonView L102](../dotnet/src/Desktop/Comparison/ComparisonView.xaml.cs#L102) · [ComparisonCopy L144](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L144) |
| 29 · P1 · 分支 | 尚无这项候选操作的分析数据。 | 暂时没有这项操作的分析数据。你可以返回首选，或试打其他候选牌。 | 仅在实际提供返回和试打按钮的舍牌场景使用。鸣牌场景不能引导试打舍牌。 | [ComparisonCopy L70](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L70) |
| 30 · P1 · 文字 | 宣告立直后，换牌会受到限制。 | 立直后，通常要摸切，不能再随意调整手牌。 | 说明“限制”具体指什么，保留例外空间。不要写成此后任何牌都必须摸切。 | [ComparisonCopy L47](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L47) |
| 31 · P1 · 分支 | 选择默听可以保留换牌空间。 | 这次可以立直，也可以先默听。默听能保留调整牌形的机会。 | 仅当同一出牌方式确有两种合法选择。未确认有役时保留原有提示，不能承诺可以荣和。 | [ComparisonCopy L51](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L51) · [ComparisonCopy L122](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L122) |
| 32 · P2 · 分支 | 过牌将放弃本次碰的机会，保留门前状态。 | 这次不碰，手牌仍保持门前状态。 | 仅用于可碰且仍门前的合成样例。多种鸣牌并存时应列齐，能荣和时优先说明过和后果。 | [ComparisonCopy L40](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L40) · [ComparisonCopy L41](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L41) |
| 33 · P1 · 文字 | 若放弃这次荣和，你将进入临时振听，自己下次摸牌前无法荣和。 | 如果这次放弃荣和，在你下次摸牌前就不能再荣和。这段状态称为临时振听。 | 保留准确的解除条件，仅在确认未立直时使用。立直振听仍需另写本局限制。 | [ComparisonCopy L27](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L27) |
| 34 · P1 · 文字 | 系统估计打出东时向对家放铳的风险中等。 | 如果打出东，系统估计你向对家放铳的风险为中等。 | 合成样例。明确放铳方和目标。依据留在展开层。 | [ComparisonCopy L160](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L160) · [ComparisonCopy L168](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L168) · [ComparisonCopy L173](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L173) |
| 35 · P1 · 文字 | 东尚未确认为对家的现物。计入手牌，与东同种的牌已知可见1张。 | 目前还不能确认东是对家的现物。算上你手里的牌，目前能看到1张东。 | 合成风险依据。可见数是事实，不能直接解释为对家持有对子或风险等级的唯一成因。 | [ComparisonCopy L168](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L168) · [ComparisonCopy L173](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L173) |
| 36 · P2 · 分支 | {seat}立直后，已有同种牌通过，未被{seat}荣和。 | 对家立直后，已经有人打出过这张牌，对家当时没有荣和。 | 展开层示例。前句已有牌名才用“这张牌”，否则写出具体牌名。仅指这一家。 | [ComparisonCopy L167](../dotnet/src/Desktop/Comparison/ComparisonCopy.cs#L167) |
| 37 · P2 · 文字 | 判断依据 ＋ ／ 收起 − | 查看风险依据 ＋ ／ 收起风险依据 − | 旁边另有“查看牌理”。让展开和收起都说明控制哪个区域，窄屏需量宽。 | [ComparisonView L101](../dotnet/src/Desktop/Comparison/ComparisonView.xaml.cs#L101) |
| 38 · P2 · 文字 | 同分 · 顺位未知 | 与其他玩家同分，暂无法确定顺位 | 这是状态标签，允许简短。空间紧时保留“同分，顺位待定”，不擅自按座次判名次。 | [HomeModel L103](../dotnet/src/Desktop/MainPanel/HomeModel.cs#L103) |
| 39 · P2 · 分支 | 暂列第 {above.Length + 1} · 落后 {above.Min() - (long)mine:N0} 点 | 暂列第2，距上一名还差2,000点 | 示范代入。明确比较对象是最近的更高分，非一律距离第一名。若上方存在同分，改用“距上一档分数”。 | [HomeModel L104](../dotnet/src/Desktop/MainPanel/HomeModel.cs#L104) |

### 4. 逐巡复盘、时延与记录恢复（20 项）

| 编号与优先级 | 当前 | 建议 | 问题及适用条件 | 来源 |
|---|---|---|---|---|
| 40 · P0 · 分支 | 提示异常 | 两处统一用“提示异常”。筛选说明写“仅检查实时记录。日志重建部分无法确认当时的显示情况，不计入提示异常。” | 逐巡筛选不排除重建段，明细筛选排除重建段。重建段的显示时间按存档约束为空。优先统一为只统计实机段，重建仍可从全部舍牌查看，改筛选须另行开发。 | [PracticeNavigation L39](../tools/Practice/PracticeNavigation.cs#L39) · [PracticeNavigation L88](../tools/Practice/PracticeNavigation.cs#L88) · [PracticeFrames L68](../tools/Practice/PracticeFrames.cs#L68) · [PracticeReview L74](../tools/Practice/PracticeReview.cs#L74) · [PracticeChecks L11](../dotnet/src/Replay/PracticeChecks.cs#L11) |
| 41 · P0 · 分支 | 没有可显示的舍牌 ／ 请切换筛选或对局 ／ 无法读取这份存档。请重新选择练习记录。 | 读取失败时：无法读取这份练习记录。请重新选择记录，或检查存档目录的权限。 | 读档失败和筛选为空走同一张卡。失败时去掉切换筛选的引导，避免误导排查。 | [PracticeNavigation L111](../tools/Practice/PracticeNavigation.cs#L111) · [PracticeNavigation L107](../tools/Practice/PracticeNavigation.cs#L107) |
| 42 · P1 · 分支 | 没有可显示的舍牌 ／ 请切换筛选或对局 ／ 本次筛选没有结果。请选择其他局次或切换到全部舍牌。 | 本局没有符合条件的舍牌。请选择其他局次，或切换到“全部舍牌”。 | 只留一处提示。范围是全部局次时把“本局”换成“本场”。 | [PracticeNavigation L107](../tools/Practice/PracticeNavigation.cs#L107) · [PracticeNavigation L111](../tools/Practice/PracticeNavigation.cs#L111) |
| 43 · P1 · 文字 | #{slot} · 已匹配 {…}/{count} 次 · 分歧 {…} 次 | 第12场 · 全场20次舍牌中，18次有同巡参考，4次与参考不同 | 示范数值。切换局次和筛选时这是全场汇总，不可误读成命中率、采纳率或当前结果数。 | [PracticeNavigation L72](../tools/Practice/PracticeNavigation.cs#L72) · [PracticeNavigation L103](../tools/Practice/PracticeNavigation.cs#L103) |
| 44 · P1 · 文字 | 匹配只表示收到了同巡参考。分歧包括不同的舍牌和同牌的不同出法，不能据此判断对错。 | 有同巡参考，表示这一巡收到了 Akagi 的建议。打出的牌不同，或同一张牌的手切、摸切方式不同，都算分歧。分歧本身不能说明哪一方打错了。 | 与汇总术语一致。建议放在筛选说明中，避免每巡重复长段落。 | [PracticeDesk L280](../dotnet/src/App/Unified/PracticeDesk.cs#L280) |
| 45 · P1 · 分支 | 上一巡 ／ 下一巡 | 筛选时：上一条 ／ 下一条。查看全部时：上一巡 ／ 下一巡。 | 筛选后跳转的是相邻结果，可能跨局或跨多次舍牌。 | [PracticeNavigation L41](../tools/Practice/PracticeNavigation.cs#L41) · [PracticeNavigation L42](../tools/Practice/PracticeNavigation.cs#L42) · [PracticeNavigation L84](../tools/Practice/PracticeNavigation.cs#L84) |
| 46 · P1 · 分支 | 2 / 2 · 本局第 3 次舍牌 第 1 局 | 第1局 · 本局第3次舍牌 · 第2条分歧，共2条 | 合成样例。只在“仅看分歧”下称分歧。保留有记录时的局名、点数变化和结果。 | [PracticeNavigation L127](../tools/Practice/PracticeNavigation.cs#L127) |
| 47 · P1 · 分支 | 记录中没有首次显示时间。 ／ 本巡根据日志重建，无法确认当时的显示时间。 | 本巡由日志重建，无法确认建议当时的首次显示时间。 | 同一重建巡两个条件都成立时合并。未记录时间不等于当时未显示。 | [PracticeCopy L94](../dotnet/src/App/Unified/PracticeCopy.cs#L94) · [PracticeNavigation L128](../tools/Practice/PracticeNavigation.cs#L128) |
| 48 · P1 · 分支 | 本人 {r.Scores[self]} → 局末未知 | 本局开始时你有25,000点，记录中缺少局末点数。 | 示范数值。仅局末缺失时用整句，有完整点数保留简洁变化指标。 | [PracticeReview L19](../tools/Practice/PracticeReview.cs#L19) · [PracticeReview L21](../tools/Practice/PracticeReview.cs#L21) |
| 49 · P1 · 分支 | 提示异常 · 无匹配、无首显、过期或首显距出牌不足 250 ms    统计按全场计算 | 这里只列出实机记录中出现以下情况的舍牌：没有同巡参考、应有计时却未记录首次显示时间、出牌时建议已过期，或建议首次显示后不足250毫秒就出牌。下方统计仍按全场计算。 | 限恢复明细，按有时延详情的记录解释显示条件，不能把日志空值表述为未显示。 | [PracticeReview L49](../tools/Practice/PracticeReview.cs#L49) |
| 50 · P1 · 文字 | 同牌重复，响应早于触发，已隔离 | 同一张牌重复出现，收到的建议早于本次动作记录，因此未将它用于这一巡。 | 交代隔离对象与影响，不猜测原因。 | [PracticeReview L37](../tools/Practice/PracticeReview.cs#L37) |
| 51 · P1 · 文字 | 无合法决策窗口 | 系统未能确定这一巡的决策时点，无法匹配建议。 | 缺少决策标识或未建立对应记录都可能触发 no_window，不能推断玩家没有合法操作。 | [PracticeReview L38](../tools/Practice/PracticeReview.cs#L38) · [PracticeFlow L109](../dotnet/src/WebFlow/PracticeFlow.cs#L109) · [PracticeFlow L196](../dotnet/src/WebFlow/PracticeFlow.cs#L196) · [PracticeFlow L205](../dotnet/src/WebFlow/PracticeFlow.cs#L205) |
| 52 · P1 · 文字 | 本人舍牌 {index} 次，分歧 {changed} 次，无匹配 {missing} 次。分歧仅比较舍牌和摸切，不代表失误。 | 全场共舍牌20次，其中2次没有同巡参考，4次与参考不同。分歧只比较打出的牌以及手切、摸切方式，不能据此认定失误。 | 示范数值。保留赤五与普通五的区别。 | [PracticeReview L88](../tools/Practice/PracticeReview.cs#L88) |
| 53 · P1 · 文字 | 普通舍牌匹配 {rate}    立直宣言 {declared}    立直后摸切 {locked}    历史恢复 {game.Recoveries} | 普通舍牌中，有同巡参考的占18/20（90%）。另有1次立直宣言、3次立直后摸切。历史恢复次数为0。 | 示范数值。保留普通舍牌分母，零分母继续显示“无普通舍牌”。 | [PracticeReview L95](../tools/Practice/PracticeReview.cs#L95) |
| 54 · P1 · 分支 | 已匹配 {index-missing}    已输出 {delays.Length}    出牌时已过期 {…}    首显 P95 {…} ms | 有同巡参考 {n} 次，记录到首次显示时间 {m} 次，出牌时建议已过期 {k} 次。首次显示耗时的第95百分位为 {t} 毫秒。 | “已输出”实际按 DisplayMs 非空统计。无样本时只写“没有可用的首次显示时间记录”。 | [PracticeReview L106](../tools/Practice/PracticeReview.cs#L106) · [PracticeReview L107](../tools/Practice/PracticeReview.cs#L107) |
| 55 · P0 · 分支 | 第{op.Hand}局 #{op.Seq}  {op.Scope}  建议 {…}  实际 {op.Actual??op.Outcome}  匹配 {…} ms  首显 {…} ms | 第1局 · 事件12 · 可选操作。未记录建议，无法确认实际操作。匹配耗时和首次显示时间均未记录。 | 示范缺失分支。当前会直接显示 choice、unknown 等内部值和“— ms”。需为操作、范围、结果分别映射，未知保留诊断值，绝不能把 unknown 译为“过牌”。 | [ReviewPages L66](../dotnet/src/App/Unified/ReviewPages.cs#L66) · [PracticeOperation L44](../dotnet/src/Replay/PracticeOperation.cs#L44) · [PracticeOperation L45](../dotnet/src/Replay/PracticeOperation.cs#L45) |
| 56 · P1 · 分支 | 未完成检查点 ／ 练习记录 #0 | 未完成的练习记录 · {已显示的记录短编号} | 临时记录用占位场次0调用明细输出。应使用已有标识，避免被误当成正式第0场。 | [ReviewPages L38](../dotnet/src/App/Unified/ReviewPages.cs#L38) · [ReviewPages L63](../dotnet/src/App/Unified/ReviewPages.cs#L63) · [PracticeReview L50](../tools/Practice/PracticeReview.cs#L50) |
| 57 · P1 · 文字 | 请确认这是你授权读取的 AI 练习日志。核实来源一致后，助手会合并记录并清理对应检查点。若没有对应记录，将另存为重建档。 | 请核对上方文件、赛制和场次，并确认授权读取这场 AI 练习。来源核对一致后，助手会合并记录并删除对应的临时检查点。找不到对应记录时，会另存为重建档。 | 把清理的后果说清楚。保留实际路径、赛制、场次和取消操作。 | [ReviewPages L77](../dotnet/src/App/Unified/ReviewPages.cs#L77) |
| 58 · P2 · 文字 | 记录恢复与明细 ／ 练习明细与恢复 ／ 未完成检查点 | 记录恢复与明细 ／ 选择记录 ／ 未完成的练习记录 | 统一入口和展开区域叫法。技术名词“检查点”可在恢复确认时解释。 | [ReviewPages L19](../dotnet/src/App/Unified/ReviewPages.cs#L19) · [ReviewPages L99](../dotnet/src/App/Unified/ReviewPages.cs#L99) · [ClientPages L148](../dotnet/src/App/Unified/ClientPages.cs#L148) |
| 59 · P1 · 文字 | 重建未完成。请确认日志包含完整对局，并核对场次和检查点。 | 未能完成重建。请确认日志包含从开局到结束的完整记录，并核对文件内的场次。若要恢复未完成的练习，还需确认临时记录来自同一场。 | 区分重建与恢复的条件，不能承诺失败时一定未写入文件。 | [ReviewPages L93](../dotnet/src/App/Unified/ReviewPages.cs#L93) |

### 5. 知识库入口、查询与释义（11 项）

| 编号与优先级 | 当前 | 建议 | 问题及适用条件 | 来源 |
|---|---|---|---|---|
| 60 · P2 · 文字 | 输入中文、日文或罗马字 | 可输入中文名、日文名、别名或罗马字，例如“现物”或“genbutsu”。 | 提示已支持的别名检索。窄屏若过长，删去示例即可。 | [PracticeLibrary L115](../dotnet/src/App/Unified/PracticeLibrary.cs#L115) |
| 61 · P1 · 文字 | 浏览全部 | 退出收藏筛选 | 现有按钮只关闭收藏筛选，不会清空关键词和分类。改名即可匹配当前行为。 | [PracticeLibrary L206](../dotnet/src/App/Unified/PracticeLibrary.cs#L206) · [PracticeLibrary L104](../dotnet/src/App/Unified/PracticeLibrary.cs#L104) · [PracticeLibrary L216](../dotnet/src/App/Unified/PracticeLibrary.cs#L216) |
| 62 · P1 · 文字 | 还没有收藏。选择“浏览全部”查看词条。 | 你还没有收藏词条。选择“清除条件”可查看全部词条。 | “清除条件”确实同时清除分类、关键词和收藏限定。与上一项配套。 | [PracticeLibrary L216](../dotnet/src/App/Unified/PracticeLibrary.cs#L216) · [PracticeLibrary L196](../dotnet/src/App/Unified/PracticeLibrary.cs#L196) |
| 63 · P1 · 文字 | 没有找到匹配词条，请清除条件再试。 | 当前条件下没有匹配的词条。可以换个关键词，或选择“清除条件”重新查找。 | 保留用户尝试修改单个条件的路径。 | [PracticeLibrary L216](../dotnet/src/App/Unified/PracticeLibrary.cs#L216) |
| 64 · P1 · 文字 | 无法读取原有收藏。仍可查词，本次更改仅在当前窗口保留。 | 无法读取原有收藏，你仍可正常查词。在这个窗口里新增的收藏只保留到窗口关闭。 | 说明不影响查词与何时失效，不声称原收藏已经丢失。 | [PracticeLibrary L46](../dotnet/src/App/Unified/PracticeLibrary.cs#L46) |
| 65 · P1 · 文字 | 收藏未能写入本机。本次更改暂时保留在当前窗口，请检查目录写入权限。 | 这次收藏更改尚未保存到本机。关闭窗口后可能丢失，请检查收藏目录的写入权限。 | 仅写入失败时使用。不要承诺自动重试或已覆盖原文件。 | [PracticeLibrary L71](../dotnet/src/App/Unified/PracticeLibrary.cs#L71) |
| 66 · P2 · 文字 | 返回目录 ／ 返回上一词 | 返回目录 ／ 返回上一个词条 | 两种返回目标不同，保持目录按钮简短，连续阅读时明确回到上一个词条。 | [PracticeLibrary L257](../dotnet/src/App/Unified/PracticeLibrary.cs#L257) · [PracticeLibrary L259](../dotnet/src/App/Unified/PracticeLibrary.cs#L259) |
| 67 · P1 · 文字 | 牌例　【 】标出关键牌 | 牌例下方用【】标出关键牌。 | 说明括号标在文字牌名上。不要统一称作待摸入的牌，防守例的关键牌可能已在牌河中。 | [PracticeLibrary L281](../dotnet/src/App/Unified/PracticeLibrary.cs#L281) |
| 68 · P1 · 文字 | 局部搭子。四筒和六筒中间缺五筒。 | 手里原有四筒和六筒。图中标出的五筒是示例中摸入的牌，三张牌可以组成顺子。 | 牌图同时展示三张。保留下方“整手牌向听数下降”的限定，不能把局部成组直接等同于有效进张。 | [MahjongTerms L33](../dotnet/src/App/Unified/MahjongTerms.cs#L33) |
| 69 · P1 · 文字 | 某家自己打过的牌，对这家就是现物。受舍牌振听限制，对方不能荣和这张牌。 | 某家打过的牌就是这家的现物。受舍牌振听限制，这家不能荣和你打出的同种牌。 | 点明限制对象。通用简释保留定义，不把示例牌代入实战；另外两家的风险仍需单独判断。 | [MahjongTerms L64](../dotnet/src/App/Unified/MahjongTerms.cs#L64) |
| 70 · P1 · 文字 | 校对依据　四人日麻 · 公开牌数量与振听限制 | 适用范围：四人日麻。相关规则：公开牌数量与振听限制。 | 这里引用的是分类说明，没有逐条列出规则出处。第六阶段再核对每条依据。 | [PracticeLibrary L296](../dotnet/src/App/Unified/PracticeLibrary.cs#L296) · [MahjongTerms L18](../dotnet/src/App/Unified/MahjongTerms.cs#L18) |

## 后续顺序

先决定第40项的筛选范围。建议两个入口均只把实机记录纳入提示异常，重建部分仍可从全部舍牌查看。再按第09、10、41、55项核对状态与示例，确定每个入口的操作词。随后用同一局面连续阅读首选、展开比较、风险、试打、回看和复盘，删去重复说明。第六阶段复核词条，尤其是“对子”与“雀头”的别名边界、示例牌与原手牌的区别、规则出处。尚未授权实施。
