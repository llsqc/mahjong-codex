# TASK-009 合成四麻配对基准

## 输入和边界

仅面向 Steam 首版的合成输入实验。每个局面都是独立的东一局庄家首次摸牌，四家各 25000 点，无本场、供托、牌河或副露。东风战、半庄战交替各 15 个。Python 3.13.3 用 9000 至 9029 为种子，从 34 种普通牌不放回取 14 种，另选宝牌指示牌。手牌不含重复牌，排除九种九牌，TASK-016 确认向听数大于 0，故无暗杠、立直或自摸和牌，只比较 14 个舍牌。这个分布偏向散手。

TASK-008 Replay 对仅含 start_game、start_kyoku、tsumo 的合成输入作视角投影，他家各 13 个问号。同一可见前缀送真实 Akagi CPU，逐局 reset，检查 82 个有限 logits、非强制决策及首选一致。TASK-004 codec 签名与 TASK-007 Action 唯一匹配，按原顺序保留候选子集，无伪造概率。两路共用同一 Request 的编号和 ranked。Akagi 不接收赛制长度特征，参见 [TASK-004](../TASK-004/README.md)。

- 图像组将 state、actions 替换为内存生成的 1024×520 PNG。牌面用契约牌码，A 至 N 在图中标记候选，N 为摸切。无额外牌面文本。
- JSON 组提交完整 v1 Request。两组指令、事实、参考和输出 schema 相同，均无 answer、deadline_ms 或私人输入。结果通过 Answer.from_json 和 Request.validate_answer 校验。非法指返回内容或引用违反契约，未评价理由语义、牌力或识图正确率。
- 每路独立常驻 codex.exe app-server，每次新建隔离的临时线程，空工具、只读、无网络工具。沿用 TASK-003 启动、预检及 stdio。gpt-6-luna，low。每次 turn 前重新核实 ChatGPT Pro 账户和额度窗口。无 API 回退、充值或额外额度操作。只记录脱敏字段。
- 首对按图像、JSON 串行执行，两者通过才继续，随后交替交换顺序。单次 turn 30 秒截止，预检 RPC 单项 20 秒。首次异常即停止，无应用层重试。每个进程第一条为冷，其余为暖，未控制操作系统或服务端缓存。冷样本每路仅一个。

## 计时和复现

[逐次记录](campaign.ndjson) 每行一次尝试。setup_ms 从输入就绪计至建线程、隔离和账号额度检查完毕，冷进程还含启动。first_ms、turn_ms 从 turn/start 发送前分别计至首段非空文本和完整校验。total_ms 从输入就绪计至校验完成，不含 Akagi、构图、序列化输入准备或退出。akagi_us 单独记录每对共享的 reset、喂入、决策及签名耗时，单位微秒。计时用单调时钟，分位取最近秩。失败计入尝试分母，延迟统计仅取成功项。5 秒列仅作观察，未模拟实际操作截止或兜底。

Windows 11 10.0.26100、Python 3.13.3、NumPy 2.3.2、OpenCV 5.1.0、codex-cli 0.180.0-alpha.5.1、Rust GNU 1.101.0。Akagi v3.10.0 b6cc2134527106c0f7f78dcbb095a7783004a89d，权重 SHA256 为 33C20AABA3F349EF689DF73B726224804DC4AAFF99922093D8F30CC38D709A1D。使用 TASK-004 的 Cargo.lock 和 TASK-006 环境，无新增共享依赖。仅本地验证，不分发上游权重。

在主线或 bench 工作树根运行。主线使用 .worktrees/akagi/scratch 缓存。基准程序使用独立 scratch/bench-target，避免与 004 同名探针冲突。构建脚本需要相邻 akagi 树已准备 TASK-004 的源码、registry 和 GNU 工具链。只复制 native_bot 和 registry 到本树 scratch，工具链只读调用。

~~~powershell
pwsh -NoProfile -File scripts/bench/build.ps1
python -B -m unittest discover -s tests/TASK-009 -v
python -B -m scripts.bench.stats reports/TASK-009/campaign.ndjson
python -B scripts/manage.py check
git diff --check
git diff --cached --check
~~~

实发命令为 `../env/.venv/Scripts/python.exe -B -m scripts.bench.live`。仅在另获额度授权的新实验中执行，使用已登录宿主。固定输出 scratch/campaign.ndjson，独占创建防止重复运行。上面的离线命令无需登录。

未覆盖实际 Steam 画面、采集或识别、网页、真实牌谱、中后巡、赤牌、副露、跨局连续上下文、网络故障恢复、其他模型和正式 M5 验收。

## 2026-12-30 实测结果

30 对全部完成，首对 bench00/1/2 同选 N。共 60 次 turn/start，已用完本轮请求上限。两路各成功 30/30，非法率各 0/30，超时各 0/30，其他失败各 0/30。每次请求前均为 chatgpt/prolite，可见一个窗口，读数均为已用 9%。该显示精度无法推断实际消耗量，未核查后台账单。

单位毫秒。每格依次为 P50 / P95，冷进程直接列单次观测。最后两列为 5 秒内完成校验的次数。

|路径|样本|预检|首段|turn|含预检总耗时|turn ≤5s|总耗时 ≤5s|
|---|---:|---:|---:|---:|---:|---:|---:|
|图像冷|1|10281|5074|5712|15993|0|0|
|图像暖|29|1817 / 5030|2444 / 4808|3469 / 5672|4899 / 9984|27|15|
|图像全部|30|1817 / 5357|2444 / 5074|3469 / 5712|4899 / 10288|27|15|
|JSON 冷|1|9628|3687|4546|14174|1|0|
|JSON 暖|29|2290 / 7855|2125 / 3369|2865 / 4098|5511 / 10222|29|13|
|JSON 全部|30|2290 / 9628|2125 / 3687|2865 / 4102|5511 / 14174|30|13|

Akagi 本地 P50 / P95 为 11.535 / 12.082 ms。两路动作一致 28/30。bench04 的 JSON 和 bench20 的图像选择 M，均为合法非首选。逐对计算图像总耗时减 JSON 总耗时，P50 为 -193 ms，P95 为 4485 ms。

本轮 JSON 的 turn 中位数低 604 ms，含预检总耗时中位数却高 612 ms。两路均有显著预检开销，单轮小样本无法将总耗时差异归因于输入形式。建议 TASK-022 单独评估线程建立和额度查询开销，并保留账号、额度和工具隔离保护。

本地 7 项测试通过，含重新推理并逐条核对参考、记录配对和 60 次上限。模拟部分覆盖账号与额度拒绝、首对超时停止、独占日志、编号错误及失败分母。模拟数据未计入实测。管理检查 OK 41 tasks 12 done，差异空白检查通过。
