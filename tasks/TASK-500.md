# TASK-500 离线整场播放与复盘

状态 DONE
优先级 P0
模块 ui
依赖 TASK-228
工作树 desktop500

## 归属与委托

第23批 desktop 子总控在 integration/desktop 复验，按 management/orders/TASK-500.json 委托。可见变更必须由 visual 独立复核开发 SHA，未通过停 REVIEW。遵循 docs/batch23.md。禁止再派单、实机、真实日志、真实推理、账户额度、070 账本、联网下载、全局测试、推送发布。

## 技术选型

C# WPF net10.0-windows x64 桌面界面与定向 C# 测试。复用 dotnet/src/App 下 217、228 的演示和独立悬浮窗，沿用冻结库。无选型例外。

## 目标与范围

只写 dotnet/src/App/IntegratedDemo/、tests/TASK-500/、reports/TASK-500/、本卡及 progress/handoffs/TASK-500.md。临时产物仅本树 scratch。只读 Batch23/MatchBridge.cs，装配归一级。保留 V3.1 入口、导航和原演示。
从首巡开始整场，Tick 逐次 Next 跨局。支持暂停、继续、停止、清理和异常恢复。结束按 Saved 提示，支持进入本场复盘和按 LastCompleted 重开最近一场。运行中各入口及悬浮窗不泄露实际选择、未来记录、局末信息和结算。取消或故障撤销旧建议。

## 验收

点加载 D:/MahjongCodex/scratch/activate.ps1，使用本地 feed、--locked-mode 和 -p:NuGetAudit=false。构建 App，定向模拟接口覆盖上述正常与失败路径、缺装配和原演示。提供可运行的合成 UI 候选或独立模拟启动方式供视觉核验，明确模拟边界。记录复现命令、结果、未验项，执行 python -B scripts/manage.py check 和 git diff --check，提交完整交接。禁止改共享工程或其他任务，需跨界时报告上级。

## 进度

已交付整场控制、复盘操作、定向测试及模拟启动器。20 场 1498 巡通过。报告见 reports/TASK-500/README.md。待 desktop 复验、visual 独立复核及一级装配。

按 visual 8e91eda 退回，在原树整改 1120×760 半庄终局巡数裁剪。
整改完毕，88 次 WPF 布局检查及原回归通过。等待 visual 对新开发 SHA 重新验收。

## 路线验收

desktop 787cbbe 与 visual 6c30e23 已分别对 3b46233ae6cf5cfc778b78f4742a7d04e0131229 提交 PASS。原退回项在 175% 缩放的 1120×760 DIP 半庄终局完整显示巡数，另两档与无记录提示通过。accept 通过，合并候选使用本地 feed 锁定还原、Release 构建零警告零错误，按 reports/TASK-500/README.md 的 --check 复跑通过 88 次布局检查、20 场 1498 巡及 21 次复盘请求。仅本路线合成候选 DONE。未验 125% 缩放、完整焦点与物理拖动、未保存终局实窗。本次未重拍悬浮窗。跨进程存档、正式装配与交付包待一级整合复核。
