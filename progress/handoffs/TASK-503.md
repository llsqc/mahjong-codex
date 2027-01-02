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
