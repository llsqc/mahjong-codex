# TASK-021 本地 CPU 适配器验证

Windows x64，Python 3.13.3（只读 env 虚拟环境），Rust stable 1.101.0 GNU，Akagi v3.10.0 native_bot 0.1.0，Candle 0.9.2。沿用 [004 来源、版本及许可核查](../TASK-004/README.md)。本树四麻权重 SHA256 复核为 33C20AABA3F349EF689DF73B726224804DC4AAFF99922093D8F30CC38D709A1D。只用本地 CPU，未发起云端推理。

## 接入

`src.akagi.decide(prefix, decision_id, legal, timeout_ms=1500, cancel=None, worker=WORKER)` 返回领域 Reference。传入 TASK-008 Replay 从局首产生的 Prefix、该检查点的 prefix.decision_id 和同一时刻 TASK-018 enumerate_actions 返回的完整 Result。Result 本身不携带编号，调用方必须同步快照，不能复用上一帧枚举。支持 threading.Event 取消。默认 worker 指向本树 scratch/target/debug，部署时显式传可信可执行文件路径。

每次调用以独立子进程 reset 并重放单局，成本含冷启动。只发编号、座位和白名单事件，对手起手及摸牌写问号。局内 Event 从 Replay 的 0 开始，source_seq 可跨局。仅在摸牌、吃碰后、他家舍牌或抢杠窗口调用。尾部只有标记、已终局、缺少必需开局信息、断序均拒绝。无旧结果缓存。AdapterError.code 为 invalid、unsupported、unavailable、cancelled 或 timeout。失败后由调用方在预算内重新提交完整前缀，版本变化须取消并在展示前核对编号。超时包括准备和解码，进程创建和清理可能增加返回延迟。

仅接受能唯一映射的首选。按上游顺序保留最多三项，次选缺牌、歧义、不合法或重复时省略。保留赤牌、吃法和摸切身份，不填补上游合并的动作或概率。其他合法动作仍由规则层保留。

## 复现

在 adapter 根目录 PowerShell 执行。首行使用原有 009 脚本从只读缓存准备本树依赖并构建基准探针。若无兄弟树缓存，先按 004 准备源码、GNU 工具链和 Cargo 缓存，调整 PATH 并跳过 009。缺少 worker 时 NativeCPU 会跳过，不能计为通过。

~~~powershell
pwsh -File scripts/bench/build.ps1
$env:CARGO_HOME="$PWD\scratch\cargo"
$env:PATH="$PWD\..\akagi\scratch\rustup\toolchains\stable-x86_64-pc-windows-gnu\bin;$env:PATH"
$env:CARGO_TARGET_DIR="$PWD\scratch\target"
$env:RUSTFLAGS='-C link-self-contained=yes'
cargo build --offline --locked --manifest-path src/akagi/Cargo.toml --bin akagi-worker
cargo test --offline --locked --manifest-path src/akagi/Cargo.toml
cargo run --offline --locked --manifest-path src/akagi/Cargo.toml
foreach ($task in '021','009','007','008','018') {
    ../env/.venv/Scripts/python.exe -B -m unittest discover -s "tests/TASK-$task" -v
}
python scripts/manage.py check
git diff --check
~~~

## 真实 CPU，输入为合成可见事件

NativeCPU 3/3，通过 Replay、独立规则枚举和真实子进程。下表为一次运行的 decide 总耗时，不含动作枚举。多局样例只截取决策点并构造局界，未回放完整实战。

|检查点|场景|ms|实际 ranked|
|---|---|---:|---|
|case/1/1|东风东一|55|a12 a10 a9|
|long/1/1|半庄东一|55|a12 a10 a9|
|long/2/4|切换南一|54|a12 a10 a9|
|long/1/1|重置后东一|53|a12 a10 a9|
|call/1/2|座位 1，遮蔽上家摸牌，吃或过|57|a1 a0|
|restore/1/9|断序被拒、指定缺失程序失败，恢复完整第二巡|54|a12 a10 a9|

预期均为编号一致的合法非空子集，重置前后相同，实测符合。004 原探针复跑两次东一 logits 相同，南一不同，摸切九万概率从 0.366334 变为 0.344956。上游没有独立赛制长度输入，保留真实场风和局号，不推断末局策略。004 映射 4/4，009 本地回归 7/7（含真实 CPU 30 个开局及既有记录检查），007、008、018 分别 18/18、8/8、21/21。

## 模拟及故障注入

Simulated 12/12。构造签名验证赤五、吃法、立直歧义、非法首选不递补、和牌上下文、排序去重、错误编号及畸形回复。构造事件验证遮蔽、断序、终局和标记顺序。模拟时钟测试迟到，替身 Python 子进程以 os._exit(2) 异常退出、休眠或输出坏数据，验证不可用、超时、取消和重试。未诱发 native_bot 自身崩溃。

未测 Steam、净机、系统断网、长局性能、全部杠和和牌的真实模型场景。权重及含权重程序均不提交，再分发仍需许可核查。
