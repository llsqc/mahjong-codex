# TASK-414 第32批分析正文排版与本巡标题

状态 DONE
优先级 P0
模块 ui
依赖 TASK-413 TASK-503
工作树 feat-414

## 归属与委托

features 子总控负责本线复验。按 docs/layout-scope.md 和 management/orders/TASK-414.json 执行。仅改 dotnet/src/App/Unified/ 与 tests/Joint/ 相关代码及本卡、交接与 reports/TASK-414/。不改旧卡、Desktop 或共享工程。沿用 C# / .NET 10 WPF x64 现有窗口、查词工厂和 CheckJoint。

## 范围及验收

有建议时页首“本巡概览”，推荐卡“本巡建议”。保留等待、试打、过期与回看语义。正文数字和相邻计量单位整体换行，重点核实 1120 宽分歧“多10张”，保留可读原文、查词和键盘，不能改变数值、推理、导航或依赖。
用合成候选窗口和正式比较正文、术语链接测改前改后实际行坐标、标题次数和常见数值单位，排除裁切和额外请求，保留旧定向探针。可定向截图，仅限自建候选窗口。禁真实日志、游戏与对局、真实推理、联网、账户额度、冻结项、清理、全测、再分派、推送、发布及改系统设置。按空间规则留证，不提交截图、二进制或会话标识。提交后 REVIEW，等 desktop、visual、qa 同包复核和一级协调，不合并。

## 进度

已由 ASSIGNED 转 ACTIVE，在 c15ff93 完成标题与正文排版。已补正式比较原文、实窗行坐标、焦点与多值扫宽断言，五项定向探针通过。详见 reports/TASK-414/layout.md 及 progress/handoffs/TASK-414.md。转 REVIEW，等同包复核，未合并。

已在 integration/features 验收完成。开发 SHA ad530136098f3f532ce0787957c0e4b5663fe72f，四方同包复核及 accept 通过。合并工作树重建与五项定向复验通过，见 progress/handoffs/TASK-414.md。
