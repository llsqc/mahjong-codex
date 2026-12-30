# TASK-004 四麻独立 CPU 可行性

## 结论与来源

可进入 TASK-021。使用 [作者仓库 v3.10.0](https://github.com/shinkuan/Akagi/tree/b6cc2134527106c0f7f78dcbb095a7783004a89d/native_bot) 的 native_bot 0.1.0，独立 Rust 进程可以在 CPU 上离线运行四麻。没有启动 Akagi GUI、代理、自动操作或云推理。没有读浏览器目录或实战牌谱。

- 本地 D:\tools\akagi-3.10.0-windows-x64 的 README.txt 标注 3.10.0 portable windows-x64。其 AkagiV3 旧地址返回 Repository not found。作者 shinkuan/Akagi 的 v3.10.0 标签、根 Cargo.toml 版本一致。安装目录 LICENSE.txt、NOTICE 与标签文件统一换行后一致。未验证可执行文件签名或其中的嵌入字节。
- configs/config.toml 的 bot.active_4p 为 akagi-native。只汇总 logs/*/bot.log 中 runner constructed bot=akagi-native 且 num_players=4 api_backed=false 的记录共 24 条。构造日志仅说明后端选择，不能证明成功推理。
- defaults.rs 用 include_bytes! 嵌入权重，model.rs 明确使用 Device::Cpu。四麻文件 akagi4p.safetensors 为 2641816 字节，SHA256 为 33C20AABA3F349EF689DF73B726224804DC4AAFF99922093D8F30CC38D709A1D。按标签同时固定编码器和权重，避免旧版末张舍牌特征不兼容。
- [上游许可说明](https://github.com/shinkuan/Akagi/blob/v3.10.0/README.md#license--attribution)、根 LICENSE.txt 和 native_bot/Cargo.toml 均指向 Apache-2.0。该标签将权重作为 crate 内置资源，defaults.rs 说明训练来自天凤日志。未发现单独的权重授权书或训练数据权利链证明。**再分发待核**，发布前由总控核实权重覆盖范围、数据来源与依赖许可，按上游要求携带 LICENSE.txt、NOTICE 并注明改动。构建产物可能嵌有两种权重，禁止直接打包 scratch。此次仅提交探针、依赖锁与测试文档。

## 复现

Windows x64，Python 3.13.3，Rust 1.101.0 stable-x86_64-pc-windows-gnu，Candle 0.9.2，riichienv-core 0.4.8，safetensors 0.6.2 和间接 0.7.0。首次使用系统 TDM-GCC 10.3 链接报 cannot find -lgcc_eh，改用 Rust 自带链接组件。以下在工作树根 PowerShell 执行。源码准备仅首次需要，已准备时跳过 clone 和 restore。安装有同版 GNU Rust 的环境可省略三个本机工具链路径变量 CARGO_HOME、RUSTUP_HOME、PATH。

~~~powershell
git ls-remote --tags https://github.com/shinkuan/Akagi.git '*3.10.0*'
git clone --depth 1 --branch v3.10.0 --single-branch --no-checkout https://github.com/shinkuan/Akagi.git scratch/upstream
if ((git -C scratch/upstream rev-parse HEAD) -ne 'b6cc2134527106c0f7f78dcbb095a7783004a89d') { throw 'unexpected revision' }
git -C scratch/upstream restore --source HEAD --worktree -- native_bot LICENSE.txt NOTICE
Get-FileHash scratch/upstream/native_bot/weights/akagi4p.safetensors
$env:CARGO_HOME="$PWD\scratch\cargo"
$env:RUSTUP_HOME="$PWD\scratch\rustup"
$env:PATH="$env:CARGO_HOME\bin;$env:PATH"
$env:CARGO_TARGET_DIR="$PWD\scratch\target"
$env:RUSTFLAGS='-C link-self-contained=yes'
cargo fetch --locked --manifest-path src/akagi/Cargo.toml --target x86_64-pc-windows-gnu
cargo test --offline --locked --manifest-path src/akagi/Cargo.toml
cargo test --offline --locked --manifest-path scratch/upstream/native_bot/Cargo.toml --test parity parity_4p -- --nocapture
cargo test --offline --locked --manifest-path scratch/upstream/native_bot/Cargo.toml --lib engine::tests
cargo run --offline --locked --manifest-path src/akagi/Cargo.toml
python scripts/manage.py check
git diff --check
~~~

本机首次用 cargo build 联网缓存依赖。上面 fetch 是净目录准备方式。离线指 Cargo 不联网解析依赖，模型走本地 CPU，未做系统断网验收。

## 真实模型实测

独立合成首巡，自己为东家，手牌含赤五万和两张白，摸九万，三家各用 13 个问号。未把 contracts/example.json 的两个候选当完整合法集。每次 reset 后从 start_game、start_kyoku、tsumo 重放。预期非强制决策、82 个有限 logits、候选均为手中舍牌、摸切身份正确、同输入重置后输出一致，均通过。一次 debug 运行加载 2 ms，以下耗时含 reset、喂入、决策与映射，不含进程启动。

|编号|本地赛制与输入|耗时 ms|前三舍牌|首选概率|
|---|---|---:|---|---:|
|synthetic/0/1|east_only 东一|12|摸切9m、7m、6s|0.366334|
|synthetic/1/1|hanchan 南一|10|摸切9m、7m、6s|0.344956|
|synthetic/2/1|hanchan 东一|11|摸切9m、7m、6s|0.366334|

上游 parity_4p 通过，Candle 与随附 PyTorch 参考最大绝对差 1.07e-4，小于 0.002，argmax 一致。上游 engine::tests 8/8 通过，含构造动作和引擎用例。未运行 PyTorch 训练。单次小样本不作延迟 SLA 或策略强度结论。

**双赛制限制**：Engine::new 用 default_tenhou，四麻观测 39×34 含 round_wind 和 kyoku_index，无独立对局长度特征。match_format 保留在本地，只向引擎传真实局风与局号。两种东一全部 logits 相同，南一有变化。无法证明东四是否末局会影响模型，不能把南场等同半庄。规则、延长局和末局判断留在外层。

## 映射与后续边界

本地构造动作单测 4/4 通过，覆盖 37 种牌、赤五、吃法、方向、杠、摸切、立直绑定、和牌及拒绝分支。codec.rs 返回用于比对的字段，未生成正式 Reference。普通牌原样，0m/p/s 对应 5mr/pr/sr，1z–7z 对应 E/S/W/N/P/F/C。

|四麻编码与 BotAction|契约映射|
|---|---|
|0–33 Dahai|discard 保留 tile、tsumogiri。相同牌种共分，上游偏好切普通五|
|37 Reach|riichi 绑定 pai。非首位可能为空，拒绝空牌|
|38–40 Chi、41 Pon|chi、pon 按 target、来牌及实际 consumed 多重集区分，赤牌不合并|
|42–75 杠|按变体区分 daiminkan、ankan、kakan。加杠的 pai 为新增牌，consumed 为原碰三张|
|79 Hora|target 为自己则 tsumo，否则 ron，和牌牌张由可见上下文核验|
|80 Kyushu、81 Pass|九种九牌契约未覆盖，拒绝。Pass 对应 pass。三麻 Kita 拒绝|

Decision.candidates 最多三项且会合并同编码动作。原始 logits 不等于逐合法动作概率。TASK-021 须与可信合法集唯一匹配，歧义、未知编号和缺失事件拒绝，序号断裂丢弃状态并重放可见前缀。请总控与 TASK-007 确定 ranked 是否允许子集、同分动作处理和加杠字段。未测真实客户端、完整跨局回放、超时取消、崩溃恢复或发布环境。
