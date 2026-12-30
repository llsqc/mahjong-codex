# TASK-025 标准悬浮窗验证

Windows 11 x64 10.0.26100，CPython 3.13.3，PySide6 6.12.1，Qt windows 后端。仅使用 TASK-006 环境已有依赖。两个屏幕原始 DPR 均为 1.5。输入来自 contracts/example.json，展示耗时、向听及进张为演示值。没有捕获、联网、调用模型或向桌面发送全局输入。

## 复现

在 PowerShell 执行以下自动化测试。测试进程先创建不切换到前台的私有 Win32 桌面，创建失败立即退出。只激活自身自建的测试窗口，进程结束时释放桌面。无 PySide6 或非 Windows 时入口跳过，不计通过。

```powershell
Set-Location D:\tools\MahjongCopilot\MahjongCodex\.worktrees\overlay
$py = 'D:\tools\MahjongCopilot\MahjongCodex\.worktrees\env\.venv\Scripts\python.exe'
& $py -B -m unittest discover -s tests/TASK-025 -v
python scripts/manage.py check
git diff --check
```

手动演示命令为 `& $py -B -m src.overlay`。待其他桌面测试结束后，在合成牌桌点击「新决策」，拖动卡片后移动牌桌，勾选「穿透」再点击卡片覆盖的测试区，预期按钮文字更新。暂停、隐藏、换局、切走或 30 秒到期均应清空，恢复后须重新发起。此次自动化直接运行同一 Table 和 Overlay，不在交互桌面执行手工流程。

## 结果

入口一次启动两个子进程，各 4 项通过。QT_SCALE_FACTOR 为 1 与 1.5，实际 DPR 为 1.5 和 2.25。GetWindowRect 测得 585×314 与 878×470 物理像素，符合逻辑宽 390 乘缩放取整。另用 96 和 144 DPI 输入验证负屏幕原点及拖动偏移，均定位到相同逻辑点。

| 检查 | 预期与实测 |
|---|---|
| test_native | WS_EX_TOPMOST 生效，WM_MOUSEACTIVATE 返回 MA_NOACTIVATE，显示及切穿透前后 GetFocus 与 GetActiveWindow 不变。WindowFromPoint 依次命中卡片、牌桌、卡片。切换到第二个自建窗口后，已显示与排队中的内容均清空。半庄东四、进张和本地来源正确 |
| test_drag_and_move | Qt 合成拖动偏移 40×20，牌桌再移动 30×30，偏移保持 |
| test_early_through_and_timeout | 首次显示前开启穿透、暂停再开均能命中牌桌，Akagi 来源可见，250 ms 截止后计时清空 |
| test_lifecycle | 后台线程排队，旧版本、错误决策/动作/事实、重复终结和超时丢弃。中文理由为纯文本，Codex 来源不被覆盖。暂停、隐藏后不回显 |

初测仅切换 Qt WindowTransparentForInput 时两组 test_native 均在关闭穿透后失败，命中仍落到牌桌。Windows 路径改为显式切换并回读 WS_EX_TRANSPARENT，原断言复测通过。

## 集成边界

主线程在目标有效且聚焦时调用 place（物理锚点、DPI、所在屏物理原点）和 begin（Request、单调秒绝对截止时间）。保存返回版本，None 表示不可提交。后台只通过 final.emit(Result(...)) 提交经上游验证的最终中文理由、动作和应用层元数据，首个有效终态封口。窗口用 Request.validate_answer 再核对编号，等待时不展示参考。目标失效、失焦、操作结束或换局时宿主立即调用 invalidate。演示仅监听自身窗口。

未验证物理触摸、真实交互桌面前台焦点、不同系统 DPI 显示器间实拖、真实客户端及完整合法动作和事实语义。双缩放包含进程级缩放，未修改系统 DPI。后续实际目标事件接入及真实联调由集成阶段验证。
