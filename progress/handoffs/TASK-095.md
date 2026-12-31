# TASK-095 交接

- REVIEW，dev/task-095，cs-vision，起点 677a114。交付提交由 git log -1 --oneline -- progress/handoffs/TASK-095.md 定位。
- dotnet/src/Vision 下 LatestFrameSource.cs、Regions.cs 和 dotnet/tests/Vision.Tests 下 SourceTests.cs、RegionsTests.cs，另含本卡、[报告](../../reports/TASK-095/README.md)和交接。无另留文件或公共接口修改请求。
- 按报告在 dotnet 目录用 SDK 10.0.405 锁定离线还原，再 dotnet test tests/Vision.Tests --no-restore -c Release。最终两次均 30/30。a505fbf 的 005/010 只作源码对照，082 用于坐标和时钟，未跑图像或全局测试。
- 单槽接收独占假句柄，保留失效通知。096 消费 null 或无效帧时清屏、暂停并清缓存，丢窗或身份变化重新绑定。生产者先停止订阅，等待 DisposeAsync，释放异常不可继续切换。接入细节和行为差异见报告。
- 本卡离线范围无阻塞。真实 Win32、WGC、像素裁切、黑帧、锚点、帧差、识别及 Steam 事件源均未接入验证。真实入口保持关闭，后续分卡及单独授权后验证。未触及真实日志、网络、账号、额度、推理或发布。
- 恢复目录 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-vision。先 git status -sb，核对分支和交付提交。请迁移子总控按报告复验后合入，保留 011–014 缺口。

## C# 路线验收 DONE
审核 3bec78c0，开发树与集成树分别复验。Vision Release 30/30，仅限任务卡范围。 仅离线，无实机或云端验证。
