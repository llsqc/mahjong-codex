# TASK-031 后台摸牌预计算离线验证

基线 1dd1f22，dev/task-031，Windows 11 build 26100，CPython 3.13.3。只读使用 env 的解释器，标准库 unittest 和基线内 domain、shanten、ukeire、actions、defense（TASK-020）。无新增包或共享接口改动。输入全部为测试内合成牌局、可见事件和本地模拟和牌资格，无账号、真实牌谱或外部服务。逻辑版本按整数推进，线程交错由 Event 门控，超时只防测试挂死，无真实时钟判定或休眠。

## 复现

在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\precompute 执行

~~~powershell
..\env\.venv\Scripts\python.exe -B -m unittest discover -s tests/TASK-031 -v
..\env\.venv\Scripts\python.exe -B scripts/manage.py check
git diff --check
git diff --cached --check
~~~

## 结果

8 项通过。每次 compare 都用实摸或响应快照独立调用 calculate、enumerate_actions、for_discards、defense_facts，与缓存按版本、快照、三形向听、完整 Result、每个动作 ID 的进张和每条防守事实逐项比对。使用相同底层算法，验证缓存等价性，不能独立证明算法本身正确。

|测试|预期和实测一致|
|---|---|
|every_draw|独立生成 34 基础种、37 个实体选项，37/37 逐项相等且动作完整。赤五摸切和普通五手切分别存在，映射不可写|
|limits|四张耗尽、指定赤牌配额、未知配额、无剩余、冲突配额、未知手牌和重复摸牌均按边界排除或拒绝|
|calls_and_added_kan|同一来牌的吃、碰、大明杠、荣和、过及另一副露牌局的加杠全量相等。资格回调不符拒绝复用|
|event_safety_and_lock|立直锁定仅摸切，过水状态和立直后通过的现物与事件全算相等|
|replace_cancel_and_close|阻塞旧计算，取消队列任务，回调可查询状态，旧写入、迟到取消、越序版本、快照变化和关闭后提交均受控|
|cancel_during_confirmation|实摸核实时取消，返回未命中|
|opponent_change_and_last_draw|手牌倒序、对手新增舍牌后向听不变，进张总余量减一，现物更新，末巡禁止暗杠|
|partial_history_and_rejected_update|保留历史不全原因，禁赤规则无赤五命中，新版输入无效也不再提供旧结果|

首轮 6 项中响应测试失败。合成手牌也可荣和，预计算未传资格函数得到 win_unknown，全算允许荣和但按钮缺失得到 buttons。已补齐同一资格函数和荣和按钮，增加不同资格时拒绝命中的断言，扩展后全部通过。

## 使用边界

DrawCache.start 接受有效 13 张的摸前快照。每次改变对手行为、局实例、规则、事件或资格上下文都要递增版本。对手操作可能影响所有分支的余量、现物及合法性，因此整版失效并逐项重建，先处理可选的当前响应 Window，再投影下一次己方摸牌。附带事件须是同局可见前缀。remaining 已知时减一，未知保留未知。reds 按万筒索给出配额，未指定时不猜赤牌数量。候选列表不能作为概率。

实摸用父版本、完整实际 State 和确认 Window 调 lookup，摸牌已包含在 hand。传入纯本地资格函数，响应复用须传同一函数对象。实摸重新枚举动作，按实际 ID 和动作核验缓存绑定。快照严格相等，手牌顺序改变也会未命中。未命中走全算，命中仍须 result.require_complete() 和使用前 current(version) 检查。调用方用 cancel(version) 作废，close() 回收。运行中取消在单项边界生效，队列取消可令 Future 抛 CancelledError。通过 Future.result() 检查后台异常。

未做调度器接线、性能或真实时限测量、真实服务、云端、游戏、图像或捕获验证。后台没有服务客户端，资格函数只用于实际响应和实摸确认。未运行全局测试入口。
