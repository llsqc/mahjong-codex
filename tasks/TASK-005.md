# TASK-005 Steam 窗口捕获与离线帧源

状态 DONE
优先级 P0
模块 capture
依赖 TASK-002
工作树 capture

## 目标
选择目标窗口并只采集客户区，建立离线帧源。先读 [模块设计](../modules/capture.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/capture/ 及 tests/TASK-005/、reports/TASK-005/、本卡和 progress/handoffs/TASK-005.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
按用户最新决定，网页端捕获暂缓，本轮提交 Steam 端及离线帧源评审。验证合成帧裁切及丢窗、Steam 当前 DPI、最小化、遮挡和耗时，记录复现命令、环境、实际结果和未覆盖项。网页端恢复时另行验证同等项目。人工或真实环境验证不得用模拟结果替代。

## 进度
10 项单测通过。Steam 144 DPI 客户区 30/30 有效，中心裁切、最小化和遮挡恢复通过。两屏同 DPI，跨缩放未测。Chrome 游戏区两种局部读取均为黑帧，未进行网页 WGC 采样。总控按 Steam 和离线帧源验收通过，网页端暂缓。见 [报告](../reports/TASK-005/README.md) 和 [交接](../progress/handoffs/TASK-005.md)。
