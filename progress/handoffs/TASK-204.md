# TASK-204 交接

- REVIEW，dev/task-204，cs-preferences，基线 21548f64f7df0f3582ab2ebb0908e4d1ae38424e。交付提交用 git log -1 --oneline 查看。
- Desktop/Preferences 新增嵌入页、草稿验证和注入式快捷键作用域。DesktopSettings、SettingsViewModel 保留 094 调用，显式保存扩展偏好升级 v2。仅另改 Desktop.Tests/V31/Task204、本卡、报告与本交接。无共享改动请求或待提交生产文件。
- Windows x64 .NET 10 锁定离线还原，Release 仅 Task204 合成测试 20/20，0 跳过。完整环境、命令、失败修复和 206 接线见 [报告](../../reports/TASK-204/README.md)。根目录 python scripts/manage.py check 和 git diff --check，暂存后 git diff --cached --check。
- 未验窗口、图像、系统快捷键、真实来源、账号、网络、推理、跨卡组装或全局回归。实测等另行授权。合并仅依赖 200，206 提供同步保存、实时失效判定与注册释放，启动仍需确认目标。回退旧程序需保留 v1 副本。
- 下次在 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-preferences 先 git status -sb。开发停写，交 integration/csharp 复跑报告限定命令并验收。

## C# 路线验收 DONE
审核 5856de6，开发树与集成树分别复验。Desktop Release 20/20，仅限任务卡范围。 仅离线，无实机或云端验证。
