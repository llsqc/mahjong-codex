# 第28批 · Akagi 本机独立引擎

总控 integration/control 直属整合，无新增会话。只涉及专用网页、四麻模型和第27批联合推理入口。使用见 [practice](../../docs/practice.md)。

## 实现和边界

- Windows x64 由 PracticeBrowser 启动专用的 Chrome 或 Edge，使用独立用户目录、隐私窗口及本机临时调试端口。只选择该实例的 game.maj-soul.com/1/ 页面。停止时退出专用进程。不要在此实例打开其他网页。
- 沿用 Chromium 接入思路，网页读取层重新实现。没有打包上游完整 Tauri、代理或网络解析栈。VisibleActions.js 在页面中临时包装具名 Action*.play 展示回调，保留参数、返回值及原处理逻辑，提取已解析动作中的必要字段。此接口并非稳定的公开协议。缺少回调、座位、页签失效或不连续时停止。未确认真实网站命名、加载顺序、登录跳转及终局通知。若不自动结束，请停止本场。不会自动从完整 Akagi 接管。
- C# MajsoulActions 按 [Akagi 3.10.0 桥接约定](https://github.com/shinkuan/Akagi/tree/b6cc2134527106c0f7f78dcbb095a7783004a89d/src/bridge/majsoul) 投影成四人可见 MJAI，沿用 Tracker 及合法动作校验。LocalWorker 在本地通过标准输入输出调用既有 066 常驻 Rust 进程，按决策编号和当前快照绑定，停止或新动作使旧结果失效。只在有合法参考时进入原 JointAnalysis。独立路径不读 inspector.jsonl，不写复盘档。完整备用程序在工作区 scratch/Akagi，未改动。
- 首次实机待用户就绪。仅验证能否识别一桌、首个有效操作的模型参考和 Codex 结果，不用模拟结果估计线上表现。

## 复建与验收

1. 参考 [004](../TASK-004/README.md) 固定 shinkuan/Akagi v3.10.0 提交和四麻模型 SHA256，使用本项目 src/akagi/Cargo.lock。Rust 1.101.0 windows-gnu，设置 RUSTFLAGS=-C link-self-contained=yes、CARGO_PROFILE_RELEASE_STRIP=symbols、CARGO_TARGET_DIR 指向本树 scratch/target。执行 cargo build --offline --release --locked --manifest-path src/akagi/Cargo.toml --bin akagi-worker。
2. 本地将 akagi-worker.exe 和上游 LICENSE.txt、NOTICE 放在交付目录旁的 AkagiCore28。本机 worker 14,219,264 字节，SHA256 F3684999F8214ED6DF880FD3A7811E26B6D9681B7CEAF4B60FB170873DBF20BD。构建前设置进程环境变量 MahjongAkagiCoreHash 为本次 worker 的 SHA256，大写十六进制。沿用 migration/package/Build.ps1 -Task228 -Practice，配置本地 Feed、DotNetHome 和独立 Name。未设置摘要时不显示独立入口。模型、上游代码、二进制和个人数据不入库，模型不进便携 ZIP，不对外分发。
3. 离线定向 dotnet test，Domain 50、Akagi 27、WebStream 37、GameState 48、WebFlow 208，共 370 项通过，无跳过。便携版构建零警告零错误。工作区 scratch/Batch28-1e220fbf，ZIP SHA256 F19D2CD5B180350084E01B3F974C0ECE676790A94052F36D86BEAA24B28F7BA6，清单与解压后 534 个文件核对一致。
4. tests/Direct/CheckDirect.csproj 设置 CandidateDir 为最终目录，独立 artifacts 路径，CheckDirect.dll 接受 worker 绝对路径、便携版目录两个参数。检查模型摘要和 WPF 入口，合成东风、半庄、赤五吃牌、吃后第二次推理、立直、暗杠及补牌、缺行和三麻拒绝、出牌清除。无头 Chrome 在本机合成 HTML 上提供模拟展示回调，走实际浏览器通信、本地 CPU、模拟 Codex。没有连接雀魂、读取实战日志、发起真实推理或变更全局设置。本轮只核对独立入口，不作全套视觉验收。
