# MahjongCodex

main 已整合 V3.1 Windows x64 便携版 228，支持 20 场演示和 --synthetic-log 合成日志联调。新电脑从 [HOME.md](HOME.md) 接棒，按[环境恢复与构建说明](docs/19-home-github.md)生成 20 场演示数据后再测试、打包。实机和真实推理暂停。

| 入口 | 用途 |
|---|---|
| [开发计划书](开发计划书.md) | 产品范围、P0 至 P3 |
| [无上下文恢复](AGENTS.md) | 总控和开发者工作规则 |
| [当前状态](progress/STATUS.md) · [任务表](tasks/INDEX.md) | 跟踪进度 |
| [技术架构](docs/02-architecture.md) · [接口](docs/04-contracts.md) | 模块分工 |
| [工作流](docs/05-workflow.md) · [验收](docs/06-tests.md) | 创建工作树、审核和合并 |
| [提示词库](prompts/README.md) | 继续、审查、修复、交接、集成 |

## 管理命令
需要 Git 和 Python 3.10+，管理脚本只用标准库。命令在对应仓库根目录运行。

- python scripts/manage.py check 检查任务依赖、状态、工作树分配、模块文档与接口样例。
- python scripts/manage.py board 在总控查看主线分配和工作树磁盘状态。
- python scripts/manage.py refresh 在 integration/control 从卡片重建 tasks/INDEX.md，main 只核对已验收快照。
- python scripts/manage.py verify 核对总表，在 main 运行。
- python -m unittest discover -s tests/management -v 执行管理测试。
- python scripts/manage.py open TASK-NNN 按新派单建树。换机请使用 scripts/restore_home.py。
