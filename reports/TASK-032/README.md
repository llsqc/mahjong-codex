# TASK-032 离线验证

Windows 11 10.0.26100，Python 3.13.3，基线 1dd1f22。使用本仓库 domain、replay、rules.match、mahjong 的 shanten、defense 和 scoring，无新增依赖。仅使用 tests/TASK-032/test_memory.py 中构造的四人合成 MJAI 行。source_seq 为逻辑时钟，无等待、网络、推理或额度调用。

## 复现

在 PowerShell 运行

```powershell
Set-Location -LiteralPath 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\memory'
& 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe' -B -m unittest discover -s tests/TASK-032 -v
& 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe' -B scripts/manage.py check
git diff --check
git diff --cached --check
```

## 预期与实测

13 项通过。管理检查通过，差异检查无空白错误。

| 场景 | 预期与观察一致 |
|---|---|
| 改选、打点和搭子 | 同前缀打九万维持听牌，保留六七索及役牌目标，自摸估计 1500–1500。改打白后向听升高、役牌目标消失、打点未知。保留赤五与保留普通五向听相同，前者估值更高 |
| 防守 | 对一家立直，一向听谨慎、二向听及以上转守。两家立直时一向听转守。对手打普通五，同色赤五只列为该家现物。自家立直锁定，未知里宝不估分 |
| 连庄、换局、终局 | 和牌及流局停止出摘要，end_kyoku 仅留下一局游标。连庄从 game/2/8 重建，与独立开局策略相同。东四按东风、半庄、未知分别为 last、regular、unknown |
| 跨比赛 | 拒绝不同比赛编号，close 后拒绝更新。新实例不继承旧赛制或策略 |
| 可见性与顺序 | 换对手暗手、暗摸和后续行不改变共同前缀。未遮蔽暗摸、缺号、重复、错局、漏自家舍牌、未知自牌或摸切矛盾均拒绝，错误行不推进游标 |
| 副露 | 碰后取消门清目标，加杠、翻宝牌和岭上摸牌后仍保留役牌目标 |

首轮 10 项通过。抽查发现三组搭子候选均落在成顺部分，已对成顺内的搭子降序并增加断言。补测赤五、双立直威胁及缺动作与局界复用后共 13 项。

## 使用边界

- 每场创建 StrategyMemory(match_id)，从 TASK-008 的首个 start_kyoku 起按行调用 update(prefix)。仅接收受信 Replay 投影，禁止拼接未来事件。end_game 无 Prefix，调用方在结束、退出或切场时调用 close 并换新实例。遇 ValueError 暂停使用旧摘要，补回正确行或从头重建。依赖 Replay 的连续数字手局编号。规则合法性和完整事件识别由上游负责。
- Summary 只含 decision_id、strategy、changed。变化字段相对上一条可见行，开局统一 opening。对局内保留当前 Prefix 以校验追加关系，输出无事件历史。局内策略和完整 State、Akagi 参考分开使用，未改 v1 请求。比赛点数和公开行为累计由外层保留。
- 目标役种和最多三组可重叠搭子为候选。转守阈值是本地启发式，仅按对手立直舍牌及向听触发。现物按座位取自身牌河证据，未宣称对全桌安全。打点为听牌后枚举公开计数未耗尽的普通非赤自摸牌所得最小与最大收入，按仓库计分规则含本场，不含供托和特殊和牌事件。无依据返回 None，不读牌山、里宝或实际结果。
- 未验证真实对局、策略收益、全链路延迟、云端或视觉环境。用户暂停的所有验证及全局测试入口均未运行。
