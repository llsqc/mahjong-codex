# TASK-006 交接

- REVIEW，dev/task-006，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env，基线 e8ae021。
- 新增 pyproject.toml 依赖分组、scripts/windows-py313.lock、scripts/run_tests.py、tests/TASK-006 下测试和冒烟程序，更新本卡、报告与交接。无共享接口请求，未改管理脚本。忽略的虚拟环境和 scratch 缓存不提交。
- 下次在上述目录先运行 git status -sb。按 [报告](../../reports/TASK-006/README.md) 复现。Windows 11 x64 CPython 3.13.3 实测离线安装、pip check、合成图像及 PyInstaller 目录包通过。纯标准库和全依赖各跑 scripts/run_tests.py，均 10 项通过，含模拟 Codex。
- 缺上游 native_bot 和 cargo，TASK-004 Rust 未跑。按 004 报告准备后复跑。未执行真实云端、捕获或净机验收。本卡无必需验证阻塞。
- 总控复核分组和锁后合并。005 仍阻塞，后续合入新测试时重跑入口，依赖变化同步更新锁。桌面当前限 Qt Essentials，元数据包不分发应用源码。
