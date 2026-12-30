# TASK-005 双端窗口捕获原型

状态 ASSIGNED
优先级 P0
模块 capture
依赖 TASK-002
工作树 capture

## 目标
选择目标窗口并只采集客户区，建立离线帧源。先读 [模块设计](../modules/capture.md) 和 [公共契约](../docs/04-contracts.md)，使用当前依赖的实际成果。

## 写入范围
src/capture/ 及 tests/TASK-005/、reports/TASK-005/、本卡和 progress/handoffs/TASK-005.md。需要更改共享接口时在交接中提出，交由总控整合。

## 验收
合成帧裁切及丢窗测试；双端实测 DPI、最小化、遮挡、耗时，缺客户端单列阻塞。记录复现命令、环境、实际结果和未覆盖项。人工或真实环境验证不得用模拟结果替代。

## 进度
首批已分配，尚未执行。读取 prompts/first-capture.md。
