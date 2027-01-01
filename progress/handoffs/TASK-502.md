# TASK-502 交接

- REVIEW，dev/task-502，D:/MahjongCodex/.worktrees/desktop502，基线 2e8d966。上级 desktop，management/orders/TASK-502.json。
- 完成 dotnet/src/Desktop/Practice/ 公开控件、矢量牌面与帧模型，tests/TASK-502/ 合成宿主、reports/TASK-502/README.md、本卡与本交接。无共享依赖请求。
- 在开发树根先点加载 . D:/MahjongCodex/scratch/activate.ps1 后执行 python -B scripts/manage.py check。完整命令、候选哈希、标记索引和状态表见报告。Release 0 警告、0 错误，--check 126 项、--reopen 两次跨 STA 重开通过。
- 候选 scratch/practice/bin/Release/net10.0-windows/PracticeHost.exe，左右切换场景、上下切换尺寸。合成图在 scratch/previews。等待 desktop 和 visual 复核本 SHA。一级负责顶层入口与装配，撤销建议时传 -1。未验正式包、多 DPI 及实机，冻结限制继续。提交后停止本卡执行待复核。
