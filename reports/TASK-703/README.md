# TASK-703 双赛制练习桌操作回归

## 生成与复验

基线 b08c296e65ad2e093eb6e7dca103c7eede60742d，Windows x64，PowerShell 7，Python 3.13.9 标准库。只生成合成输入和测试预期，未加载生产 Session 或调用推理。选用 Python 进行开发期样本生成、状态核对和变异测试，不引入发布依赖。代码在 qa/TASK-703/。在本工作树根目录执行，生成目录须为当前 scratch 下尚不存在的本地目录。generate 会自动执行一次 check，check 可重复只读运行。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
python -B qa/TASK-703/samples.py generate scratch/qa703-final
python -B qa/TASK-703/samples.py check scratch/qa703-final
Get-FileHash scratch/qa703-final/manifest.json
~~~

两命令均退出 0，输出 PASS formats=2 cases=30 rows=414 reactions=56 checks=58 rejected=54。以 scratch/qa703-repeat 再生成，31 份文件逐字节一致，每个 file 的 SHA-256 与清单相符。manifest.json 哈希为 9F0D0F51EE6CD0702EBC8BEE169A7404186ADF1C991B67024D4D92314C967DAF。生成物在本地忽略目录，提交生成器和校验器。

## 一级接入

manifest.json 的 schema=1、synthetic=true。遍历 cases，按 format 选择 east_only 或 hanchan，file 是相对清单目录的 JSONL 路径。每例是全新会话的一局合成片段，含 start_game 至 end_game，非整场长度基准。按既有 SessionFile 约束，在本树专用 scratch/logs/<format>-<case>/inspector.jsonl 新建空文件，先绑定该文件，再按原顺序追加样本 UTF-8 字节及换行并轮询。每例独立使用新 Session 和临时存档根。直接传入样本文件名会违反路径约束，先写内容再绑定会跳过已有行。无需将 manifest 写入输入流。

每条检查的 trigger、reaction、actual 是从 1 开始且包含 bot_reaction 的物理行号。suggested 是机器建议原对象，played 是已观察玩家事件，缺失用 null。evidence 为 observed、unknown 或 diagnostic。checks 仅列目标观察点，不枚举全部合法动作。terminal 是该例原始结果事件；未提供积分变动或对家暗牌。ts_ms 为合成顺序时间，不能直接作为实际时延。自己固定座 0，东风用东场、半庄用南场。

| case | 关键预期，两赛制相同 |
|---|---|
| chi | 第 4 行上家打四万，三种吃法，实际用三万与赤五万吃，第 8 行手切西 |
| pon | 建议 none，实际第 6 行碰五筒，消耗赤五筒与普通五筒 |
| daiminkan | 第 6 行明杠，包含赤五筒，翻指示牌后岭上摸打 |
| ankan | 第 5 行本人暗杠五万，包含赤五万，随后岭上摸打 |
| kakan | 先碰，第 17 行本人以赤五筒加杠，consumed 为原碰三张 |
| reach | 第 5 行宣言，第 6 行弃北，第 7 行成立，听一四索，第 16 行锁定摸切 |
| pass | 有碰机会，建议 none，后续进入本人摸牌，没有明确玩家按过事件，实际选择未知 |
| ron / tsumo | 白刻子，四索成和，分别核对他家与本人目标 |
| nine / unknown | 首巡九种幺九，建议流局。原始结果分别有 kyushukyuhai 和无 reason，均不把机器建议当作玩家按钮 |
| four_winds | 四家首舍西，无副露，原始 reason 为 sufonrenta |
| rob_added / rob_closed | 他家加杠被荣和、国士缺一万抢暗杠。后者为特定规则预期 |
| furiten | 第 4 行可荣和，无明确玩家选择。第 7 行一索不能荣和，经过本人摸打后第 16 行四索荣和 |

仅在合成输入中约定 ryukyoku.reason 的上述两个标识，未断言实际来源的字段。当前只读基线 WebStream/Projection.cs 会丢弃流局 reason 和 hora.pai。若整合仍丢失原因，只能确认流局和候选条件，不应追认具体原因或个人选择。九种九牌为候选诊断，不能据此要求完整操作窗口。部分样例没有本人舍牌，当前 Session 可能不生成复盘槽。

## 核验范围

verify.py 逐行核验时间、边界、隐藏牌、摸打与副露顺序、手牌有效张数、牌数上限及赤五、消费牌和目标、立直听口、已知和牌结构、临时振听及指定抢杠、流局条件、建议与动作证据。每赛制 27 个内存变异分别破坏触发、行号、宣言、牌面、手牌数量与可见性、目标、结果等，全部拒绝。check 另核目录清单和逐字节确定性。

这是特定样本的自洽检查，不是完整规则引擎。未重建对手暗手、牌山或番符支付，未验生产动作枚举、建议实际绑定、Session、界面、真实日志或真实推理。整合后由一级另验。未改旧基线及公共工程。
