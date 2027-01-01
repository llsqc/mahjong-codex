# TASK-501 交接

- REVIEW，dev/task-501，D:/MahjongCodex/.worktrees/desktop501，基线 db0d642。上级 desktop，委托 management/orders/TASK-501.json。
- 已按 docs/batch23b.md 在 dotnet/src/Desktop/Validation/ 实现独立验证中心，tests/TASK-501/ 提供假控制器和合成宿主。仅另写本卡、交接和 reports/TASK-501/README.md，无共享接口请求。
- 首先点加载 . D:/MahjongCodex/scratch/activate.ps1。候选 scratch/validation/bin/Release/net10.0-windows/ValidationHost.exe --running，--check 通过 64 项、四种窗宽，Release 零警告零错误。完整命令、控件、哈希、开发预览和边界见报告。
- 等待 desktop 复验和 visual 针对本次 SHA 独立实窗审核。控制器须先发布 Current 再发送 Changed，关闭时窗口释放控制器。无实机、真实源、推理、账号、外部窗口或系统输入。未做跨线联调、正式包与多 DPI 视觉结论。禁止合入测试产物。提交后本会话停工。
