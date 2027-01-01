# TASK-300 离线视觉证据配对与复验准备

状态 DONE
优先级 P0
模块 ui
依赖 -
工作树 vis-compare

## 归属
visual，integration/visual，visual 子总控验收。TASK-500 的实际视觉结论另由子总控独立出具。

## 委托与独立复核
management/orders/TASK-300.json，仅开发工具，无用户可见改动，无跨线审核。不得派单、启窗、截屏、联网、读真实数据、使用推理或账号、改全局、推送或发布。

## 技术选型
第23批，Windows x64，PowerShell 7 和 System.Drawing，tests/TASK-300/。仅合成测试与对照，沿用228证据规则，无生产依赖或迁移变动。

## 目标
为 docs/05-workflow.md V3.1 对照提供单对 PNG 原尺寸并排工具，参数为原型、候选、输出路径。校验尺寸一致，防止覆盖输入。生成文件仅在本树忽略目录 scratch。报告附完整复验清单，覆盖批次流程、未来信息隔离、悬浮窗、尺寸和 DPI，区分新增状态与原型。不得自动判定视觉通过。

## 写入范围
tests/TASK-300/、reports/TASK-300/、本卡、progress/handoffs/TASK-300.md。只读 3980c50 的 prototypes/desktop/index.html 与 docs/batch23.md。

## 验收
提供单条 pwsh 离线自测命令，合成图验证左右像素、尺寸、错配和覆盖拒绝，记录命令与结果、未测项。check 和 git diff --check 通过。

## 进度
合成像素与路径保护自测通过，见 reports/TASK-300/README.md。visual 已复验并接受 51680c7ca7be92b2c4a6f12186dbc66daeffa0bc，合并前复跑通过，原型与离线基线并排图 5040×1575 位于 scratch/base/pair.png，TASK-500 视觉另验。
