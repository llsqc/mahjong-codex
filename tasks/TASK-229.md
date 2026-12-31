# TASK-229 合成对局逐巡游标

状态 DONE
优先级 P0
模块 state
依赖 TASK-228
工作树 cs-cursor

## 归属与委托
csharp 子总控在 integration/csharp 独立复验。按 management/orders/TASK-229.json、docs/batch23.md 执行。无 UI 和跨线审核，一级负责装配。共享接口冲突时停止并报告。

## 技术选型
第 23 批，C# 生产功能，Windows x64 .NET 10，dotnet/src/App，沿用 228 的 Tracker、Simulation 状态语义和 ReplayIndex 判断，不加依赖。

## 目标
实现批次契约 MatchCursor，逐次按需拉取至有效决策并返回序号，统计事件，仅完整结束返回 false。禁止预读未来决策、文件访问、UI、真实链路、账号推理、联网、发布与再派单。

## 写入范围
仅 dotnet/src/App/Runtime/Composition/MatchCursor.cs、tests/TASK-229/、reports/TASK-229/、本卡和 progress/handoffs/TASK-229.md。scratch 仅临时用。其他生产文件与合成库只读。

## 验收
仅本卡离线测试，记录可复跑命令。逐场对照 DemoLibrary 全部 20 场的全序列与事件数，验证按需读取、释放、重复、跳号、截断、错误终局和尾随事件。使用批次指定 activate 与本地 feed，锁定还原。check 与 git diff --check 通过。

## 进度
路线已验收。20 场合成库 13,826 个事件、1,498 个决策逐巡一致，异常及生命周期检查通过。详见 reports/TASK-229/README.md。跨线候选与实机未验。
开发提交 b9ce746f06a468bed8dcbc53b3820119502a5f63 通过 audit、accept 和两轮 Release 复验。合并候选与独立导出结果一致，零警告零错误。见 [复核记录](../management/reviews/csharp/TASK-229/b9ce746f06a468bed8dcbc53b3820119502a5f63.md)。一级负责跨线装配。
