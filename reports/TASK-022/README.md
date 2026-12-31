# TASK-022 决策客户端离线验收

Windows 11 10.0.26100，Python 3.13.3 标准库，dev/task-022 基线 6efe53f。仅在 client 根执行。无新依赖。

## 本机协议核对

```powershell
codex --version
codex.exe --version
codex.exe app-server --help
codex.exe app-server generate-json-schema --experimental --out scratch/task022-schema
```

裸 codex 为 0.137.0，Windows 客户端沿用 009 的 codex.exe 0.180.0-alpha.5.1。核对本地生成的 v2 ThreadStartParams/Response、ThreadUnsubscribeParams、TurnStartParams、账号及额度通知。使用 stdio、experimentalApi、isolatedDynamicTools、allowProviderModelFallback=false 和 outputSchema。生成目录忽略。没有启动真实决策服务、访问真实账户、发送任何模型请求或追加 009 样本。没有实测登录、云端隔离、真实断网恢复、Steam 时限或性能收益。后续实发需总控另行安排额度。

## 离线复现

```powershell
python -B -W error::ResourceWarning -m unittest discover -s tests/TASK-022 -v
foreach ($task in '003','007','009','018') { python -B -m unittest discover -s "tests/TASK-$task" -v }
python scripts/manage.py check
git diff --check
git diff --cached --check
```

合成输入来自 contracts/example.json 的 state，补充房规、余牌、立直及历史标志，由 018 实际枚举摸牌和立直动作，构造 007 Request 和单项 Akagi 排序。未使用样例 answer 或原候选集。peer.py 是本机 Python 子进程，只操作标准流和临时方法名计数文件。

| 检查 | 预期与实际相符 |
|---|---|
| 预热及连续三次决策 | 1 次 initialize，4 次鉴权与额度读取，3 次新建临时线程、MCP 检查和推理，2 次取消旧订阅。跨手局、提前 delta、旧线程和异序消息均正确归属 |
| 拒绝发送 | 动作不全或不一致、过期、预取消、初始化错误、非 JSON、隐藏模型、API 账号、额度未知或耗尽、隔离不成立、线程编号复用、MCP 残留均未向对应轮发起 turn。可禁用的 MCP 仅在预检重启一次 |
| 拒绝结果 | 审批请求、工具事件、账号或额度异常通知、改路由、RPC 拒绝、拒答文本、未知动作或事实、错误决策编号、两个终稿、仅评论、失败终态都没有答案 |
| 边界与恢复 | 同编号、前导零等价编号、倒序、并发被拒。断线不重发，下一编号新进程恢复。已收到终稿但完成事件迟到仍超时。取消中止进程。模拟 3 秒停止读管道时 400 ms 截止生效，无阻塞到服务恢复 |
| 回归 | 022 通过 15 项。003 通过 4，007 通过 18，009 通过 6，018 通过 21。009 的 test_real_akagi_and_inputs 因本树无构建产物跳过，未复算真实 Akagi |

一次模拟记录如下，单位 ms，四舍五入。仅验证字段和计时范围，不能用于预测真实服务表现。

| 步骤 | 初始化 | 隔离 | 鉴权 | 额度 | 推理 | 首段 | 总计 |
|---|---:|---:|---:|---:|---:|---:|---:|
| warmup | 40.788 | 0.763 | 0.326 | 0.289 | 0 | — | 42.204 |
| m/h/1 | 0 | 0.582 | 0.342 | 0.279 | 0.485 | 0.399 | 1.949 |

## 023 接入

从 src.codex_client.client 导入 DecisionClient。调度器持有一个实例，在工作线程调用 warmup(deadline=...)，再按编号调用 decide(request, legal, deadline=..., cancel=...)。deadline 是 time.monotonic() 绝对秒，cancel 为 threading.Event，可省略。legal 传同一快照的 018 Result，必须由调用者独立枚举。退出时 close() 或使用上下文管理器。close 等当前调用退出，提前停止应先设置取消信号。

- 每次核验 ChatGPT pro/prolite、主次额度、隔离线程和空 MCP 列表。只允许固定模型，无 API 回退。初始化含模型列表，隔离含配置检查和线程准备。first_ms 从 turn/start 到首个非空 delta，缺 delta 时取终稿到达时间。inference 含等待完整终态和答案校验。elapsed_ms 还含本地验证和失败清理，可能超过截止。sent 表示已向写入队列提交一次，不保证服务器已收到。
- Outcome.status 为 ok 或契约错误分类，code 为原因码。仅成功决策有 answer。日志按需提取编号、状态和计时，勿序列化完整答案。去重按客户端生命周期内比赛及手局的最大序号，已受理编号即使取消或失败也不再尝试。busy 表示未受理，不排队。调用者负责跨实例去重、局界取消和展示前原子终态核对。理由语义由 024 核验。
- 取消、断线或异常时终止本地进程，不能保证已经发送的服务端计算停止。无后台重试。旧临时线程在下一次建线程前取消订阅，关闭进程时一并释放。

## 总控离线联测
在主树编译 TASK-021 worker 后，执行 python -B -m unittest discover -s tests/TASK-022 -v，16 项通过。test_offline_chain.py 使用合成首巡、真实本地 Akagi、规则候选与防守事实、模拟 App Server，验证预热、返回动作和重复拦截。无真实云端计时，未进行画面相关验证。
