# TASK-503 交接

- REVIEW，dev/task-503，desktop503，基线 67863e5。上级 desktop，委托 management/orders/TASK-503.json。
- ComparisonModel、ComparisonCopy 与 ComparisonView.xaml 按当前合法动作组织牌效、分歧、风险与试打。只展示同巡同动作的非歧义证据，保留原始指标和选择命令。无契约或依赖请求。另改本卡、交接、tests/TASK-503 和 reports/TASK-503。
- 在 desktop503 根先执行 ../../scratch/tools/python/python.exe -B scripts/manage.py check。按 reports/TASK-503/README.md 离线构建，Release 0 警告错误，22 项合成离屏检查通过。基线与候选文本、命令、未验项见报告。
- 本树 scratch 和构建缓存约 11 MB，含基线导出和前后离屏图，保留复核，未清理。未开窗、实发或接触真实数据，原冻结不变。
- 等待 desktop 复验和 visual、qa 跨线审查，不合入。一级协调联合回填、词条和复盘往返。提交后停工，不进入下一阶段。

## 完整交付续派

- REVIEW。沿用 dev/task-503，续派基线 d7e189c，任务说明单独提交 791bba1，按 integration/desktop 的 a56eb49 委托执行。原开发树管理文件未改。
- 增补 MainPanel 的重复试打与过程区域显隐，保留无对比控件时的操作。Comparison 按动作呈现依据、取舍与风险，按宿主资源挂载正文。保留全部合法选项、试打、返回、V3.1 导航及牌桌局况。无新依赖或共享契约变动。
- 本树按 reports/TASK-503/README.md 复跑，Release 零警告错误，离屏 37 项、自建窗 43 项通过。证据在 scratch/full-result.txt、scratch/full-window.txt、scratch/compare/full，含 175% 的窗口客户区。scratch 及 Desktop 编译目录约 12 MiB，保留供复核。
- 无真实数据、服务或推理。真实宿主资源、联合候选、125% 和交付版验收未在本卡完成。等待二级复验和一级组织 visual、qa 独立审核。未合并，未推送。

## 本线正式验收

TASK-503 开发 SHA 595f16c94c3e838c6e81ffe3b17263dabb398ba1。第二版 desktop a17b058、visual c8c6cc8、qa 48cc648 均签署 PASS，核对配对 TASK-413 13ce902cf448e5c98326aae04c77eb40110ace59、联合树 ebf9e59498d618147e97873950e5b4c77dcfe026、Batch31-Readability-2.zip SHA-256 F1146616E10F444F5A16D666503F05A399A40E16F3F229CDEE98A3040E2F8CA0。管理 accept 通过。仅合入 TASK-503，生产和测试与开发 SHA 一致。按 reports/TASK-503/README.md 用离线 feed 锁定还原、Release 构建零警告零错误。合并候选 Compare.dll 离屏 22+15，--window 自建合成窗 22+21 均通过，两组共用原 22 项。日志保留于本树 scratch/merge503，窗口图在 scratch/compare/full。
本线 DONE。正式联合验收证据见 management/reviews/desktop/TASK-503/595f16c94c3e838c6e81ffe3b17263dabb398ba1.md 及对应跨线报告。1120 宽度下量词换行不影响完整阅读。未验真实对局、真实推理、物理输入及跨屏切换。工作树和原始证据保留，未清理、推送或发布。
