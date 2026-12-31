# TASK-230 验证中心指定窗口帧源

状态 DONE
优先级 P0
模块 capture
依赖 TASK-005
工作树 cs-feed

## 归属与委托
csharp 子总控在 integration/csharp 复验。依据 management/orders/TASK-230.json 及 docs/batch23b.md，单模块无可见改动。一级负责就绪与装配。身份依据不足须拒绝并报告，禁止放宽范围。

## 技术选型
第 23 批第二阶段，C# 生产功能，dotnet/src/Domain，net10.0，Windows x64 P/Invoke。复用 ValidationContracts，不修改工程，不加依赖。005 与 011 仅作只读参考。

## 目标
实现公共无参 WindowFeed : IFeed，按已核实进程、Steam 路径、标题、启动身份筛选并提供物理客户区、显示器、DPI。只抓指定 HWND，前后复查，最小化、遮挡、变更、无效像素拒绝。顶向下 BGR 无填充，取消与异常安全释放，无屏幕回退、持久化和输入。

## 写入范围
仅 dotnet/src/Domain/ValidationNative/、tests/TASK-230/、reports/TASK-230/、本卡和 progress/handoffs/TASK-230.md。scratch 临时用。禁止真实枚举、真实窗口或进程探测、游戏、网络、账号推理、070、CAPTURE_READY、全局配置、发布和下派。

## 验收
仅定向合成注入或直接给自建测试窗 HWND，严禁真实枚举和探测其他窗口。测试身份、前后变化、遮挡、最小化、坐标、DPI、帧布局、异常和取消。锁定还原用指定离线 feed，记录复跑命令、Unity 兼容性和未验项，check 及差异检查通过。

## 进度
已实现 WindowFeed。Domain 和测试 Release 均零警告零错误，139 项合成断言通过。无授权标题默认关闭。未验原生捕获、Unity 与跨模块装配，详见 reports/TASK-230/README.md。
路线验收通过。按一级补充指令，进程内 MAHJONG_VALIDATION_TITLE 缺省关闭，拒绝通配与模糊匹配。开发提交 4e7db4bf3d9dd2666d0dac3bdb1293c60876bae4 通过 audit、accept，独立导出和合并候选复测均通过 139 项合成断言、50 项独立检查、自建非游戏窗拒绝和合成身份原生取帧 12 帧。见 [独立复核](../management/reviews/csharp/TASK-230/4e7db4bf3d9dd2666d0dac3bdb1293c60876bae4.md)。真实 Unity 兼容性与跨线未验。
