# TASK-705 局间恢复合成输入

Windows x64，Python 3.13.9 标准库。在工作树根目录执行，生成须选择本树 scratch 下尚不存在的新目录，check 只读。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
python -B qa/TASK-705/samples.py generate scratch/qa705-new
python -B qa/TASK-705/samples.py check scratch/qa705-new
~~~

读取 manifest.json 的 cases。format 为 east_only 或 hanchan，file 相对于清单目录。每例先绑定专用的全限定空文件 scratch/logs/<format>-<case>/inspector.jsonl，再按原顺序追加文件字节并轮询。UTF-8 无 BOM，每条带 LF，清单不写入流。按物理行测试时可用 ts_ms 差值推进合成时钟，不能据此推断生产时延。

## 预期

expected.lines 是从 1 开始的物理行号，含建议。两赛制均使用东一、东二作为合成片段，以 end_game 收束，不模拟赛制全长。首局第 3 行本人摸牌、4 行普通建议、5 行实际切牌。70 次摸打后第 144 行流局，145 行 end_kyoku。四家未听、零增减、无供托。146 行同座 start_game，147 行提前建议，148 行东二庄 1、1 本场。局间边界隔离重连及建议，预期仅 148 行 BetweenHandsResume 为真。由一级暂存建议并在第 155 行本人摸牌时补配。建议手切三万，第 156 行实际摸切，两者不同不算漏配。early_matches 代表预期补配数，不能作为实测结果。

| case | 行数 | 预期 |
|---|---:|---|
| complete | 291 | 比局首早 5ms、比摸牌早 12ms，摸后 60ms 自动切牌，恢复一次，35 次本人舍牌，正式保存一次 |
| fast | 291 | 比局首早 1ms、比摸牌早 8ms，其余同上 |
| direct_end | 147 | 重连后带四家同分 scores 直终局，保存一次。无下一局标志，恢复计数未约定用 null |
| dropped | 290 | 删除首局最后一次摸牌，第 142 行连续舍牌，拒绝 |
| seat_change | 291 | 第 146 行重连座位变 1，拒绝 |
| score_change | 291 | 第 148 行两家分数变更，总分未变，拒绝 |
| duplicate | 292 | 第 147 行重复重连，拒绝 |
| truncated | 156 | 第 19 次本人舍牌后停止，未完成 |
| open_turn | 155 | 第 19 次本人摸牌后停止，尚未舍牌 |

拒绝场的 failure_line 是首次预期发现异常的位置，不消费后续。拒绝及未完成均不应生成正式记录。两种截断均为同赛制 complete 严格字节前缀，持续会话测试可追加剩余字节，不重复已有行。

## 自检与证据

在 qa/TASK-705 加入 Python 模块路径后，可调用 samples.deal(format, number)，number 为 1 或 2。返回四家起手牌、70 次摸牌和 14 张王牌，首张王牌为指示牌。仅用于本地合成构造验证。验证器检查每种牌四张、每门一张赤五、四家各 13 张，全部摸切保持起手不变。各手 4 张互异字牌和 9 张互异中张，补一张无法消除孤张字牌组成标准和形，亦不可能七对子或国士，故均未听。输出中仅本人手牌和摸牌可见，其他三家暗牌为问号。

本树 scratch/qa705-final 与 scratch/qa705-repeat 的 19 份文件逐字节一致。清单 SHA-256 为 259f7be6f27bcfef7214d0d0897a7e08eed410f917159657ebce43b0e9293bcb。生成与复验均返回 0，18 例共 4408 行。两赛制合计 32 个内存变异覆盖座位、隐藏牌、回合、流局、建议、局首、终局，均被拒绝。额外对隔离副本缺件、增件、改清单、已有目录生成、含 .. 路径和截断文件测试，均退出 1。只核验合成输入和预期自洽，未调用生产 Session、检查点、正式存档、界面、实机、推理或任何真实来源。
