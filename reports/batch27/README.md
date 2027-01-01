# 第27批 · 单巡联合分析

仅总控 integration/control 直属整合。用户授权本轮真实推理，沿用本机 ChatGPT 订阅，不重开 TASK-070。仅限用户选择的四人 AI 练习桌，未启动真实游戏。使用说明见 [practice](../../docs/practice.md)。

## 验证范围

- 本机 codex-cli 0.180.0-alpha.5.1，gpt-6-luna，临时只读线程，工具隔离预检。固定合成四人半庄，使用模拟的 Akagi 响应。开发构建预热 3491 ms，真实 turn/start 1 次，接受合法结果 1 次，从合成触发至决策约 4285 ms。选择摸切五万，与参考一致。未重复实发。单个样例不能推断实机速度或整场成功率。
- 定向 dotnet test -c Release 使用本地 feed 锁定依赖。Codex 103、Decision 91、WebFlow 208，共 402 项通过，无跳过。
- 用 migration/package/Build.ps1 -Task228 -Practice 打包。tests/Joint/CheckJoint.csproj 指定 CandidateDir 为包目录并使用独立 artifacts 路径。先按第24批生成 scratch/qa24final。CheckJoint.dll 无参数为模拟，核对无参考不发、同巡只发一次、改选、非法动作及失败回退、已出牌迟到丢弃、吃后继续舍牌。--window 仅在本机用合成数据和模拟客户端驱动打包后的 WPF 窗口。核对了联合提示来源、手切东高亮、中文理由、参考及出牌清除。未做全套界面验收。--warm 为真实订阅预检，--one-synthetic-turn 会实发，仅在明确授权时单独执行，不加入自动测试。
- 本机 scratch/Batch27-10e70d73/MahjongCodex.Practice.exe。ZIP SHA256 74F7570FAECBB36E8DF661D1F5EDE9C90220839FE227C4C4B2919221470E00C7。清单和解压后 534 个文件核对通过。未携带凭据、日志和个人存档。

## 实机待验

用户确认后选择指定会话，按场启用联合分析。先验证自然摸牌时能否在行动前看到 Codex 动作和理由。关闭自动切牌可避免窗口过早结束。若只出现 Akagi 兜底，检查预热、时限和服务结果。没有实际试过连续真实多巡、断线实发及实机首显。不自动推送、发布或启动其他工作。
