# TASK-003 本机连接探针

## 环境与复现

Windows 11 10.0.26100，Python 3.13.3（标准库，PSF 许可）。工作目录为本分支根目录。TASK-002 的 contracts/example.json 是唯一输入。预期仅发送八个 Request 字段，不发送 answer、deadline_ms、真实画面或凭据。使用固定样例，禁止改成私人数据。无新增 Python 包，无安装或全局设置变更。

```powershell
git status -sb
python -m unittest discover -s tests/TASK-003 -v
codex --version
codex.exe --version
codex.exe login status
codex.exe app-server --help
codex.exe app-server generate-ts --experimental --out scratch/native
python -m src.codex_client.probe --cli codex.exe
python -m src.codex_client.probe --cli codex.exe --live --timeout 30
python scripts/manage.py check
git diff --check
```

最后一个探针命令才发送合成决策，使用 ChatGPT 套餐额度。缺少 CLI 时由总控确认版本再安装。已装 npm 包 @openai/codex@0.137.0 的 package.json 标为 Apache-2.0，可用 npm install --prefix scratch/cli @openai/codex@0.137.0 复现旧版环境。新版来自本机 Codex Desktop 随附的独立 CLI，复现需匹配 codex.exe 版本。未核验桌面分发包再分发许可，不打包二进制。无共享依赖改动。

## 实机排查

- 沙箱内两个 CLI 均为 Not logged in，stdio 的 account/read 也未登录。经授权在宿主运行，codex login status 显示 Logged in using ChatGPT，account/read 返回 chatgpt/prolite。[官方映射](https://github.com/openai/codex/blob/main/codex-rs/protocol/src/auth.rs)将 ProLite 显示为 Pro。只允许 chatgpt 下的 pro 和 prolite。未读取令牌文件或接入桌面会话。
- 旧版 npm CLI 输出 scratch/ts 和 scratch/exp 的本地协议。初次 config/read 检出启用的 MCP，改按服务名逐个覆盖为 disabled 后重新初始化并检查。mcpServerStatus/list 仍列两个无活动信息、工具和资源的条目。旧版 model/list 返回 gpt-5.5、gpt-5.4、gpt-5.4-mini、gpt-5.3-codex、gpt-5.2。sample/1/8 用 gpt-5.4-mini 三次未收到文本，分别耗时 4570、3099、3631 ms，第三次提取到 HTTP 400、model、not supported。gpt-5.5 耗时 2975 ms，同为 HTTP 400，含 account。仅记录错误标签，未保留原始敏感消息。
- codex.exe 0.180.0-alpha.5.1 的 model/list 返回 gpt-6.3-astra、gpt-6.2-astra、gpt-6.2-sol、gpt-6.1-terra、gpt-6.1-sol、gpt-6-astra、gpt-6-sol、gpt-6-luna、gpt-5.6-luna。使用新协议的 isolatedDynamicTools 和空工具集，必须收到隔离确认。旧版缺此字段，最终版探针不支持旧版实发。thread/start 首次只提供 baseInstructions 及随后省略指令均被拒绝。明确同时提供 baseInstructions 与 developerInstructions 后通过。

## 实机通过记录

同一 stdio 进程完成最终握手、账号和额度检查、模型枚举、临时会话及一次 turn。发现有启用的 MCP 时先关闭探测进程，按进程级配置禁用后再启动最终进程。未改用户配置。服务端确认工具隔离，空环境、空动态工具、只读沙箱、无网络工具、MCP 条目 0。调用方不执行模型文本。以下为真实成功记录的脱敏字段，单位毫秒。

| 决策 | 账号 | 额度窗口已用 | 模型 | 推理 | 初始化及预检 | 首段文本 | 完整校验 | 总耗时 |
|---|---|---|---|---|---:|---:|---:|---:|
| sample/1/8 | chatgpt/prolite | 8% | gpt-6-luna | low | 16363 | 2044 | 2815 | 19219 |

预期返回同一决策的合法动作、已知事实编号和非空理由。实测 turn/completed 成功，action_id=a（打九万），fact_ids=[f1]，理由 13 字，未留原文。模型取 thread/start 并监听 model/rerouted。首段和完整校验从 turn/start 发送前按单调时钟计，首段指首个非空 agentMessage delta，非网络首包。总耗时包括启动、预检、建线程、工具检查、推理和退出。超时设为 30 秒。仅本次常驻请求低于 5 秒，冷启动超出。ChatGPT 路径与可用额度已核实，未核对后台账单。无 API 密钥回退。

## 离线验证与边界

unittest 4 项通过。模拟子进程覆盖成功、交错和迟到事件、提前到达的 delta、初始化拒绝、非 JSON、API 账号、未登录、额度耗尽、隔离未生效、工具暴露、服务端审批请求、RPC 拒绝、失败通知、断线、过期编号及超时。失败均无动作输出。另用固定时钟验证截止边界，拒绝未知动作、事实、字段及无效理由。管理检查 OK 41 tasks 2 done，git diff --check 通过。

无本卡真实验证阻塞。未测真实断网、超时、多轮恢复、用户主动取消、M1 两路各 30 次及真实牌局。此探针仅做一次固定决策，进程随测试结束释放。后续 TASK-022 负责跨决策常驻、取消和重连，TASK-007 负责正式嵌套类型验证。实验协议变动需重新生成并比对类型。
