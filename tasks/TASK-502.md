# TASK-502 图形练习牌面与复盘标记

状态 REVIEW
优先级 P0
模块 ui
依赖 -
工作树 desktop502

## 归属与委托

desktop 子总控在 integration/desktop 负责验收。委托 management/orders/TASK-502.json。可见变更由 visual 对完整开发 SHA 独立复核，未通过保留 REVIEW。

## 技术选型

第23批第八阶段。C# WPF net10.0-windows x64，dotnet/src/Desktop/Desktop.csproj。按 docs/batch23i.md 以原创矢量实现共享控件，使用现有 Tile.Code，不改旧 UI 或 500、501。无外部依赖。

## 目标与范围

严格按 docs/batch23i.md 实现 MahjongCodex.Desktop.Practice.PracticeBoard 与 BoardFrame 的公开接口、色彩和自适应布局。绘制万筒索字及赤五，手牌含摸入、宝牌指示、推荐和实际对照，双标记不冲突。切换空牌、无参考、恢复或过期帧无残留，复盘无参考仍标实际。顶层生产窗口、导航、计时和装配归一级。
仅写 dotnet/src/Desktop/Practice/、tests/TASK-502/、reports/TASK-502/、本卡和 progress/handoffs/TASK-502.md。临时产物限本树 scratch。仅合成数据、自建 WPF 窗或离屏，禁止外部资源、外部窗口、实机日志和存档、游戏、Steam 视觉、采集、Akagi、推理、账号、网络、全局测试、共享工程变更、再派单、推送发布。

## 验收

点加载 D:/MahjongCodex/scratch/activate.ps1，本机 D:/MahjongCodex/scratch/feed 离线 --locked-mode -p:NuGetAudit=false，定向 Release 构建与合成检查。覆盖 620×266、840×360、1100×472，所有牌种及标记组合、空态和连续更新。提供 visual 可运行的预览宿主及操作步骤。报告命令、哈希、结果和未测项，python -B scripts/manage.py check、git diff --check 后交接提交。

## 进度

已完成控件、合成预览、126 项检查与两次 STA 自建窗重开。见 reports/TASK-502/README.md。待 desktop 和 visual 独立复验与一级装配。
