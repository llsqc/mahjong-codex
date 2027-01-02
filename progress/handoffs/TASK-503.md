# TASK-503 交接

- REVIEW，dev/task-503，desktop503，基线 67863e5。上级 desktop，委托 management/orders/TASK-503.json。
- ComparisonModel、ComparisonCopy 与 ComparisonView.xaml 按当前合法动作组织牌效、分歧、风险与试打。只展示同巡同动作的非歧义证据，保留原始指标和选择命令。无契约或依赖请求。另改本卡、交接、tests/TASK-503 和 reports/TASK-503。
- 在 desktop503 根先执行 ../../scratch/tools/python/python.exe -B scripts/manage.py check。按 reports/TASK-503/README.md 离线构建，Release 0 警告错误，22 项合成离屏检查通过。基线与候选文本、命令、未验项见报告。
- 本树 scratch 和构建缓存约 11 MB，含基线导出和前后离屏图，保留复核，未清理。未开窗、实发或接触真实数据，原冻结不变。
- 等待 desktop 复验和 visual、qa 跨线审查，不合入。一级协调联合回填、词条和复盘往返。提交后停工，不进入下一阶段。
