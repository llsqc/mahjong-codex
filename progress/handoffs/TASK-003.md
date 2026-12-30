# TASK-003 交接

- REVIEW，dev/task-003，工作树 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\codex，基线 ad0fece。
- 已实现单次合成四麻 stdio 探针。只接受 ChatGPT Pro 两个协议标识，检查额度、模型与工具隔离，按线程、轮次、决策编号校验响应。旧版模型遭 HTTP 400 拒绝，新版独立 CLI 成功。
- 文件为 src/codex_client/probe.py、tests/TASK-003/{fake.py,test_probe.py}、reports/TASK-003/README.md、本卡和本交接。无共享接口请求，无计划外待提交文件。scratch 下生成协议仅供本地核对。
- Windows 11，Python 3.13.3，codex.exe 0.180.0-alpha.5.1。python -m unittest discover -s tests/TASK-003 -v 四项通过。宿主执行 python -m src.codex_client.probe --cli codex.exe --live，gpt-6-luna 首段 2044 ms，完整 2815 ms，含初始化 19219 ms。完整命令、失败记录和依赖见报告。
- 本卡无阻塞。沙箱显示未登录，复测须在授权宿主使用已登录的独立 CLI。禁止复制凭据。未验证账单、多轮、真实断网、取消及批量时延。
- 重新打开上述工作树先运行 git status -sb，再复跑离线测试与 python scripts/manage.py check。总控复核证据和暂存边界后验收。TASK-006 注意 CLI 版本差异，TASK-022 需提前预热，保留隔离确认。单次结果不可外推到 M1。
