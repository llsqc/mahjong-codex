# 第26批离线验收

总控 integration/control，三条路线各一张三级卡。合入网页 TASK-607 afedc09、复盘 TASK-408 0b0896f、QA TASK-705 f5f705c。未推送。仅合成数据，未启动实机、视觉或模型服务。

## 核验

- Windows x64 本地 feed、锁定还原、Release。dotnet test --no-restore 分别对 Replay 82、WebFlow 208、WebMatch 69、GameState 48、WebStream 37、Scoring 68 项通过，共 512 项无跳过。
- python -B qa/TASK-705/samples.py generate scratch/qa26final 后 check，18 例 4408 行，32 项输入变异被拒。重跑生成请换空目录。样本为双赛制片段，另有第25批长局回归。
- migration/package/Build.ps1 -Task228 -Practice 使用本地 Feed、DotNetHome 和独立 Name，零警告零错误。tests/Batch23E/CheckPractice.csproj 设置 CandidateDir 为包目录，分别设 PRACTICE_OPERATIONS_TEST、PRACTICE_RECOVERY_TEST、PRACTICE_BETWEEN_TEST 为 24、25、26 批合成目录。运行 CheckPractice.dll 包目录，再用 tests/Batch23E/check_package.py 检查包及输出的练习目录。
- 18 例通过。6 例正常终局含直接终局，8 例换座、改分、重复开场或缺行拒绝，4 例截断或开放决策先保留检查点，补全后自动合档、重复导入同号、复制文件隔离。原有首显保留，后缀没有实机首显。合成南二八本场荣和后续南三通过。
- 4 例正常和快速跨局均在建议早于本人摸牌 12 或 8 ms 时补配成功，60 ms 后模拟雀魂摸切，仍能区分 Akagi 手切建议。同局重连吃牌仅精确触发通过，超时、重复、不同牌及开局前响应均隔离。重连候选限 32 条，转入新事件后最多 8 条触发相关事件，日志领先 0–20 ms、本地等待至多 150 ms，不延长原窗口。
- 旧样本 20 场 140 局 13826 事件，1654 次舍牌中匹配 1651 次。操作 30 例 58 项检查，长局 4 完整、8 未完成、30 次新触发通过。独立运行时命令行冷读 20 档、差异、未完成及重建档只读检查通过。以上均为合成测试，不能推算实机漏配率或显示时延。

## 本机候选与边界

工作区 scratch/Batch26-76f1c5ec/MahjongCodex.Practice.exe。ZIP SHA256 A94A930065A5195FE76230EED7DA56B56A52DDA633BAFE1D43CFA9E2249BAFAF。校验 ZIP、清单及解压副本共 534 文件，未带会话记录。未做界面视觉验收、物理断电或实机验证。

同一连接自动续接，证据不足保守停止。退出后由用户在菜单 5 确认原文件和场次才自动合档，不后台扫描。第25批旧检查点缺少新同源标识，不能自动追认。见[使用说明](../../docs/practice.md)。

第六轮待用户确认四人半庄 AI 练习桌、文件与就绪状态。建议继续用雀魂自带自动切牌，区分响应缺失、匹配失败、首显前已出牌和策略分歧。记录局数、终局、重连、正式存档和残留检查点。若未自然重连则该项仍待实机验证。界面优化、Steam 视觉及真实 Codex 联合推理继续暂停。
