# MahjongCopilot 0.6.0 输出调查

## 结论

有可复用的决策时点文本记录，尚无证据证明存在稳定、完整、实时的外部订阅 API。适合作为独立的可选输入源验证，不可直接替换 Akagi 的 JSONL 监听器。只考虑用户明确指定的普通日志，不读原始通信或登录记录。

## 证据

- 作者 [v0.6.0](https://github.com/latorc/MahjongCopilot/releases/tag/v0.6.0) 对应提交 1d0fc88c1a2b059c22950ce12f9f6ae8f0829e5b。本机版本文件、打包模块和关键日志标记与源码相符，未确认二进制可复现性。
- [程序入口](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/main.py#L26-L31) 启用 [UTF-8 文件日志](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/common/log_helper.py#L22-L48)。在用户打开主界面后确认安装目录下生成 log/majsoul_copilot_*.log。普通日志混有其他诊断信息，禁止整份导入、回传或提交。
- [决策调用](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/game/game_state.py#L591-L624) 在调用前写 Bot in 或 Bot in (batch)，后者的事件跨多行，格式为 Python 字典文本。非空返回写 Bot out，记录早于展示信息换算。不要假定有完整的候选概率、理由或唯一关联编号。返回空和返回类型为 none 的动作不同。
- [开局](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/game/game_state.py#L284-L336) 包括本人手牌、隐藏的他家手牌、局次、分数与宝牌。普通事件可在本方有操作机会时才成批送达。[批处理](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/bot/bot.py#L65-L75) 仅返回最后的响应，[立直](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/bot/bot.py#L128-L142) 可附带后续舍牌。局末可能清空未投递队列，结束事件并不保证写出。不要用该日志推断连续逐帧牌桌或准确的操作剩余时间。
- [模型工厂](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/bot/factory.py) 提供 Local、AkagiOT、MJAPI。外部后端由程序调用，未发现第三方可直接旁听内置模型结果的公开订阅服务。程序内部队列及 GUI 展示也不等同于外部接口。

## 实机边界

本机为 Local，models 目录无权重，启动时报告找不到四人、三人模型，未创建有效 Bot。[本地模型初始化](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/bot/local/bot_local.py#L20-L43) 要求至少一种可用模型，[GameState](https://github.com/latorc/MahjongCopilot/blob/v0.6.0/game/game_state.py#L58-L61) 拒绝空 Bot。即使只取 Bot in 也不能假定无模型时可用。四人验证只需可用四人后端。未进入对局，未测输出覆盖率、延迟和重连。没有修改设置、安装权重、请求远程模型、检查账号或额度。

## 推荐验证顺序

1. 单独实现普通文本适配器。合成样例覆盖非 JSON 字典、残行、异常、断局与同步回放。仅接受限定长度、深度和字段的基础数据，拒绝执行表达式。忽略其他日志，尤其登录和同步原文。
2. 以同一局同一批的最后有效事件作为候选触发点。先更新状态再核对座位、合法动作、窗口和时效。禁止跨批绑定，错误、无输出、歧义和过期时清除旧建议。明确区分日志来源与推荐引擎。
3. 有可用四人模型后再由用户选择练习场景，实测写入时机、错配和断线，仍禁真实 Codex 联测。若缺少合法窗口或可信局界则只供复盘。网页 TASK-073–078 与 Steam 视觉线均不依赖本次调查。
