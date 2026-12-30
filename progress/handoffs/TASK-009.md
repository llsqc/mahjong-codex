# TASK-009 交接

- REVIEW，dev/task-009，.worktrees/bench，基线 234b56d。
- scripts/bench 下新增离线 Rust 适配、合成局面、图像与 JSON 配对实发及统计。仅改本卡、本交接、tests/TASK-009 和 reports/TASK-009。无共享接口改动或待提交依赖，scratch 构建与临时文件不合并。
- Windows 11，Python 3.13.3，Rust GNU 1.101.0，codex.exe 0.180.0-alpha.5.1。真实 Akagi CPU 同一参考配对，ChatGPT Pro 两组各 30 次，均有效，无超时。额度窗口显示 9%，60 次请求上限已用完，不再实发。
- 见[报告](../../reports/TASK-009/README.md)和[逐次证据](../../reports/TASK-009/campaign.ndjson)。JSON turn P95 4102 ms，图像 5712 ms。含预检分别 14174 和 10288 ms，5 秒内分别 13 和 15 次。请 TASK-022 关注预检耗时。
- 下次在 bench 根先运行 git status -sb，再执行 python -B -m scripts.bench.stats reports/TASK-009/campaign.ndjson。按报告构建后运行 python -B -m unittest discover -s tests/TASK-009 -v，7 项通过，含真实离线复算及模拟失败保护。缺少本地二进制时跳过 Akagi 集成项。
- 无阻塞。仅合成首巡，未测 Steam 实战、画面识别、连续牌局和 M5 时限。网页暂缓。总控可离线验收，勿将合成输入结果外推为实战表现。
