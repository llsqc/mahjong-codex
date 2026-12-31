# TASK-073 交接

- REVIEW，dev/task-073，.worktrees/webtail，基线 5eb5d24。
- 已实现 src.web.tail.Tail(path)、poll(*, now)、close()。构造时截取历史边界，按行起点分类。损坏、超长、失读或换源均换代，reset 的 live 为假。失败批次不发布。见 reports/TASK-073/README.md。
- 仅提交 src/web/tail/ 下 __init__.py 和 _schema.py、tests/TASK-073/test_tail.py、报告、本卡和本交接。无依赖变动或预留未提交文件。
- Windows 10.0.26100、Python 3.13.3。回到 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\webtail 后先运行 `git status -sb`，再运行 `python -m unittest discover -s tests/TASK-073 -v`。15 项离线通过。真实验证未授权，未做推理、账户访问和同批集成。
- 接口待总控确认：按调研要求使用 logs/<会话>/inspector.jsonl，078 合成夹具也需该层级。非法路径构造抛 ValueError，暂时不可读在 poll 发 unreadable。异常原因另有 invalid、oversize、replaced、truncated。未知 MJAI 类型按损坏处理。仅主事件 start_game.id 建立本人座位，未建立或冲突的响应不输出。历史响应仍按契约标记 live=False，076/077 须禁止其进入实时匹配和展示。请在 078 核对上述约定及事件字段，尤其赤五使用 5mr/5pr/5sr、他家未知牌使用问号。
- 无开发阻塞。由总控复验合入，跨轮同尾回填和并发路径替换限制详见报告。
