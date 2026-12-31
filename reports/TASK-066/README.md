# TASK-066 常驻 CPU 对照

Windows x64，Python 3.13.3，Rust 1.101.0 GNU，debug，Akagi 3.10.0 native_bot 0.1.0，Candle 0.9.2。仅使用 021 合成夹具、008 可见前缀和 018 完整动作枚举。权重来源及许可见 [021](../TASK-021/README.md)，四麻 SHA256 已核对。

## 接入

~~~python
from src.akagi.resident import ResidentClient

with ResidentClient() as client:
    for prefix, legal in checkpoints:
        ref = client.decide(prefix, prefix.decision_id, legal, timeout_ms=1500, cancel=cancel)
~~~

显式构造，可传 worker 路径。默认 akagi.decide 仍为单次调用。常驻模式要求新二进制支持 --resident，可信本机管道按行传 JSON。客户端串行处理，核对递增 serial，成功回复还须通过 021 的决策编号、窗口和合法签名映射。每轮重新指定座位、reset 后从局首完整重放。调用方须同步提供同快照 Result，展示前仍须核对版本。关闭会取消在途请求并等待释放，关闭后不可再用。时限包含排队、编码和解码，进程创建与回收可增加返回延迟。排队放弃不影响占用者。已取得锁的请求失败则回收自身子进程，下次调用重建，无自动重试。

## 真实 CPU 实测

每组新建一个客户端，循环五个检查点，共 21 次，每次先跑本树单次调用再跑常驻。perf_counter 计 decide 毫秒，排除枚举。首轮含进程启动和模型加载，后 20 次确认仍是同一子进程。下表为最终复跑。

|首轮场景|首轮|暖态中位|暖态最大|单次中位（21 次）|
|---|---:|---:|---:|---:|
|东风东一|59.84|11.11|11.33|53.61|
|半庄东一|54.60|11.11|11.54|53.90|

42/42 完整 Reference 一致且合法。东风 case/1/1、第二巡 case/1/9、半庄 long/1/1 和南一 long/2/4 均为 a12 a10 a9。换座后半庄 call/1/2 为 a1 a0。另对主树原版 021 单次程序独立比对 5/5 一致。真实子进程空闲时由测试终止，下一轮重建结果相同，退出上下文后进程已结束且管道关闭。

## 故障与范围

066 Python 6/6（真实 2、故障和校验 4），021 回归 15/15，Rust worker 1/1。替身 Python 子进程注入异常退出、非法首选、错误编号、旧序号、阻塞、取消、排队超时、在途关闭和重复关闭。模拟时钟让有效回复到达时已超时，拒绝并重启。未诱发原生推理崩溃。短合成前缀不足以证明长局、实战或端到端时限。上游无独立赛制长度输入，按实际场风局号重放。未运行游戏、视觉、捕获、云端或额度验证，未接入 Codex。

## 复现

在 resident 根目录 PowerShell 执行。首次准备沿用 009 脚本的缓存复制步骤，仅构建本卡 worker。

~~~powershell
$cache="$PWD\..\akagi\scratch"
New-Item -ItemType Directory -Force scratch/upstream,scratch/cargo | Out-Null
if (!(Test-Path scratch/upstream/native_bot)) { Copy-Item -Recurse "$cache\upstream\native_bot" scratch/upstream }
if (!(Test-Path scratch/cargo/registry)) { Copy-Item -Recurse "$cache\cargo\registry" scratch/cargo }
if ((Get-FileHash scratch/upstream/native_bot/weights/akagi4p.safetensors).Hash -ne '33C20AABA3F349EF689DF73B726224804DC4AAFF99922093D8F30CC38D709A1D') { throw 'weights' }
$env:CARGO_HOME="$PWD\scratch\cargo"
$env:CARGO_TARGET_DIR="$PWD\scratch\target"
$env:TMP="$PWD\scratch"
$env:TEMP=$env:TMP
$env:RUSTFLAGS='-C link-self-contained=yes'
$env:PATH="$cache\rustup\toolchains\stable-x86_64-pc-windows-gnu\bin;$env:PATH"
cargo build --offline --locked --manifest-path src/akagi/Cargo.toml --bin akagi-worker
cargo test --offline --locked --manifest-path src/akagi/Cargo.toml --bin akagi-worker
foreach ($task in '066','021') {
    ../env/.venv/Scripts/python.exe -B -m unittest discover -s "tests/TASK-$task" -v
}
python -B -c "import sys; sys.path.insert(0,'tests/TASK-066'); from test_resident import checkpoints,legal,resident,akagi
with resident.ResidentClient() as client:
    for p in checkpoints():
        args = p, p.decision_id, legal(p)
        old = akagi.decide(*args, worker=r'..\..\scratch\target\debug\akagi-worker.exe')
        assert old == client.decide(*args)
        print(p.decision_id,old.ranked)"
python scripts/manage.py check
git diff --check
~~~
