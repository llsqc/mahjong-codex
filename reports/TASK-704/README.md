# TASK-704 双赛制长局重连样本

## 生成和复验

在本项目指定工作树根目录执行，Python 3.13.9 标准库，无发布依赖。生成目录必须是当前 scratch 下尚不存在的本地目录。仅从 ../../scratch/demo-v1 读取冻结合成 demo-01 和 demo-06，先比对 reports/TASK-121/demo-v1-hashes.json，取 events，不输出 annotations。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
python -B qa/TASK-704/samples.py generate scratch/qa704-new
python -B qa/TASK-704/samples.py check scratch/qa704-new
Get-FileHash scratch/qa704-new/manifest.json
~~~

generate 自动执行检查，check 可重复只读运行。本树 scratch/qa704 与 scratch/qa704-repeat 分别生成，13 份文件逐字节相同。末次 scratch/qa704-verified 复测两条命令均退出 0，PASS formats=2 cases=12 lines=10306 rejected=30，清单 SHA-256 为 bceb674fa08cd434971a8c3085a808d43607a13bf5adf6a6941c1c919119811b。

## 一级接入

遍历 manifest.json 的 cases，format 为 east_only 或 hanchan，file 相对清单定位。每例独立，先绑定本地专用全限定路径 scratch/logs/<format>-<case>/inspector.jsonl 的空文件，再原样追加所选 JSONL 并轮询。UTF-8 无 BOM，每行均已带 LF，清单不写入流。truncated 和 mid_replay 分别是同赛制 reconnect 的严格字节前缀，可在持续会话中追加 reconnect 跳过既有字节后的剩余部分。若新建会话则独立回灌，不能把半截数据当作新场开头。

预期在 cases[].expected。下表的行数为物理行，事件为已接受的原始 MJAI 事件数 source_events，历史为待隔离建议 historical_reactions，恢复为预期成功次数 recoveries。fresh_reactions 是原始建议行数，不保证生产能匹配每条。hands 按 start_kyoku 计已开始局数，self_discards 只计原流本人舍牌。完整终局 formal_saves=1，其他均为 0。

| 样本 | 东风 行/事件/历史/恢复 | 半庄 行/事件/历史/恢复 | 预期 |
|---|---|---|---|
| clean | 538/480/0/0 | 1048/934/0/0 | 完整无重连对照 |
| reconnect | 708/480/20/4 | 1216/934/20/4 | 完整，历史不新增建议或舍牌 |
| truncated | 657/434/20/4 | 1169/892/20/4 | 末局第 8 次本人舍牌后停，保留未完成状态 |
| divergent | 549/400/11/2 | 1061/858/11/2 | 第 3 次重连最后一行翻转上家舍牌 tsumogiri，应拒绝 |
| seat_change | 519/400/8/2 | 1031/858/8/2 | 第 3 次重连 start_game.id 从 0 变 1，应拒绝 |
| mid_replay | 649/432/19/3 | 1161/890/19/3 | 第 4 次补发尚未追平，保持静默，不计新恢复 |

东风 5 局 57 次本人舍牌，半庄 9 局 112 次。原流每个本人摸牌后插入一条模拟建议摸切刚摸到的牌，不取未来动作，不代替实际选择。含自摸和牌前的模拟舍牌建议。源事件与建议计数均不代表生产动作窗口的数量。

每次补发一个同座 start_game，再发本局 start_kyoku 至当前已见末尾的完整前缀，不补此前局。东风按 2、3、5、5 局，半庄按 2、5、9、9 局，分别在本人第 4、4、4、8 次摸牌前。重放历史建议使用当前模拟时间戳，并于追平后、新触发前再次补发一条。必须依据边界隔离，不能仅过滤较早时间戳。

expected.segments 的 start_line 是重连起点，through_line 是最后一个成功核对的重放事件。ignore_lines 含补发建议及追平后的 late_line。fresh_trigger_line、fresh_reply_line 为随后新触发与建议。failure_line 与 error_line 只在分歧或换座时指明拒绝行。上述物理行均从 1 开始，含全部建议。source_first、source_last 为应重放的冻结事件闭区间，through_seq 为实际核对至的事件，fresh_trigger_seq 为随后新摸牌，均是冻结 events 从 1 开始的序号。

## 边界与反例

独立扫描器逐个核对冻结事件、当前局起止、触发引用、完整重连及末局重复、截断点和拒绝点。两赛制各 15 个变异，含本人变化、错误局首、嵌套重连、分歧、遗漏或错配历史建议、新触发错配、时间错误、缺终局或重复终局，均拒绝。额外用本树隔离副本删除文件、改清单、改座位、增额外文件、传入含 .. 路径、向已存在目录生成，均退出 1，原样本未变。

仅证明合成流和预期自洽。未调用生产 Session、PracticeBoundary、检查点、正式历史或模型，未读真实日志与用户存档，未验实机、界面或跨线装配。时间间隔为合成值。
