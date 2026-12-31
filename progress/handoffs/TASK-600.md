# TASK-600 交接

- REVIEW，dev/task-600，frozen600，基线 1e44110a6102e6404f401bb3f05e1b7e344a25d3。开发 SHA 用 git rev-parse dev/task-600。
- 新增 dotnet/src/WebStream/FrozenRows.cs、dotnet/tests/WebStream.Tests/FrozenRowsTests.cs、报告、本卡和交接。仅通过批次指定的 FrozenRows.Read 暴露事件，复用 Windows 文件句柄检查，不改公共依赖或其他入口。
- [定向报告](../../reports/TASK-600/README.md)列出完整离线还原与复测命令。20 场 13,826 个事件，13 通过、0 跳过。缺外部夹具会显式跳过对应测试，不作验收。
- integration-game 子总控按 management/orders/TASK-600.json 复核。先在 frozen600 运行 git status -sb，再复核摘要、事件、链接与取消。仅本地提交，开发停工待复验，临时夹具和构建产物未提交。
- 未做跨线 UI 或真实验证。继续冻结实机、真实日志、推理、账号额度和 070 账本。未推送发布。
