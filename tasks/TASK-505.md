# TASK-505 桌面比较及顺位文案终审

状态 DONE
优先级 P0
模块 ui
依赖 TASK-504
工作树 desktop505

## 归属

desktop 二级，visual、qa 独立复核，management/orders/TASK-505.json。严格按 docs/copy-final-scope.md、copy-v2.md、readability-v2-delivery-plan.md、phase5-copy-audit.md，止于 REVIEW。

## 范围与验收

.NET 10 WPF x64 复用现有 Desktop 比较及主面板。完成30–33、38–39，复审22–29、34–37。报告18行逐项记录改前、实际终稿、条件、理由、证据，覆盖立直默听、过碰、振听、同分顺位、两家风险、同巡首选与试打、失效、标题和数字单位。仅必要的语言及展示分支，不改分析策略、功能、词条、接口和依赖。仅合成定向测试及候选窗截图，按同名窗口锁互斥。保留原证据，禁全测、清理、实机、真实日志、实发、联网、推送发布、全屏图、改全局、再派。六冻结保持。提交本卡、交接、报告及复跑命令和未测项。

## 进度

已完成18项核对。证据及未测项见 reports/TASK-505/README.md。等待二级复验及 visual、qa 独立复核。

QA 退回 dce1f4b 后，原卡 REVIEW → ACTIVE → REVIEW。仅修订第33项未立直过和说明及两项精确断言。R1 离屏 23/23 通过，待新版复核。

第三版 desktop、visual、qa 已通过。按完整 R1 提交验收并复跑合并候选，结果见 progress/handoffs/TASK-505.md。本卡 DONE。
