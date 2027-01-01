# 日志版技术架构

适用第30批日志入口 961a87a、865d007 与两巡展示 6e12cd2。版本变化先核对[工程](../dotnet/src/App/App.csproj)和[打包脚本](../migration/package/Build.ps1)实际选入的文件。仓库同时保留旧版实现。

## 从一场练习到一条建议

1. **输入**。原版 Akagi 独立运行，负责网页读取与模型参考。[会话设置](../tools/Practice/AkagiSetup.cs)提供定位入口。用户在[对局助手](../dotnet/src/App/Unified/PracticeDesk.cs)确认赛制、模式与 inspector.jsonl。启动应用默认不读日志、不发请求。
2. **局面**。[会话处理](../tools/Practice/Session.cs)与[网页流程](../dotnet/src/WebFlow/PracticeFlow.cs)处理追加事件。核查漏配时先区分日志是否已追加、当前局面能否匹配参考、玩家是否已行动。
3. **建议**。[联合分析](../tools/Practice/JointAnalysis.cs)使用可见局面、合法操作、计算事实和 Akagi 参考。仅本地模式不请求 Codex。联合模式先呈现 Akagi，再异步补充 Codex 判断。排查延迟时分别看参考和最终结果。
4. **呈现**。[实时面板](../dotnet/src/App/Unified/LivePanel.cs)和[逐巡证据](../dotnet/src/App/UI/TurnEvidence.cs)是核查提示的入口。上一巡文字允许保留，当前高亮需匹配本巡。迟到结果与回退必须能区分。
5. **复盘**。从[增量写入](../tools/Practice/CheckpointWriter.cs)、[重建](../tools/Practice/Rebuild.cs)追到[复盘页面](../dotnet/src/App/Unified/ReviewPages.cs)。换目录后先确认练习保存位置，旧记录仍在原目录。

## 推理与回看

原版 Akagi 日志练习在当前有效决策内等待实际操作，不按 5 秒撤销参考、提交、回包或高亮。过旧输入行、失同步保护、两小时会话资源上限和旧档校验仍保留。提交仍核对本巡 Akagi、合法动作和可见事实。两条隔离通道都完成预热后才报告就绪，分管当前与上一巡，不因出牌重复提交。预热失败和推理失败分开核对，错误只呈现允许的标签。

以本人实际舍牌次数轮换。第一次本人舍牌转为上一巡，第二次本人舍牌取消并丢弃更早结果。对手动作不推进计数。同一次舍牌前多次决策以最新有效决策为准。新局、恢复、停止时清空，服务端实际结束时间无法由本地保证。

## 运行与验证

Windows x64，核心 C# / .NET 10，桌面 WPF/MVVM。正式程序无 Python 运行时依赖。日志版以 -Task228 -Unified 构建，保留整个便携目录。原版 Akagi 另行运行，无需安装 ChromeReader 或打包独立模型。停止助手不操作游戏或关闭 Akagi。

[使用说明](../migration/package/Unified.txt) · [构建条件](19-home-github.md#第30批本机复建) · [联合分析测试](../tests/Joint) · [统一入口测试](../tests/Unified) · [当前验收边界](../progress/STATUS.md)
