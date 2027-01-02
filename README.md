# MahjongCodex

MahjongCodex 是 Windows x64 上的日麻练习助手。你可以查麻将术语、对照自己和 Akagi 在同一巡的舍牌选择，也可以在本人获准的**雀魂网页四人 AI 练习**中查看建议。助手不操作网页，不代打，不用于真人对局。

**当前首选为 Lite 轻量版，未签名，尚未公开发行。** 运行前请另装微软官方 [.NET Desktop Runtime 10.0.x](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)（Windows x64，建议最新补丁）。旧便携包自带运行时，仅保留作回退。

[使用指南](docs/usage.md) · [构建说明](migration/package/Build.md) · [隐私与本机数据](PRIVACY.md) · [变更记录](CHANGELOG.md)

## 第一次使用

1. 在 Windows x64 上准备 Git for Windows，在可信的干净克隆根目录运行 `.\build.cmd`。首次默认联网获取固定版本的构建依赖，也可[离线构建](migration/package/Build.md#离线构建)。
2. 构建成功后，按[校验与启动步骤](docs/usage.md#构建与启动)打开 `dist` 下新目录里的 `MahjongCodex.exe`。保留完整目录。
3. **无需账号即可查词。** 在“对局助手”点“麻将知识库”，搜“向听数”试试。要分析一场练习，请先让另行安装的原版 Akagi 记录本次会话，再[选择日志和分析方式](docs/usage.md#连接一场练习)。

选“仅本地 Akagi”时助手不调用 Codex。选“Codex + Akagi”并确认后会联网预检，分析时会发送手牌等牌局信息并消耗订阅额度。开始前请阅读[隐私说明](PRIVACY.md)。

## 逐巡复盘

![合成练习的逐巡复盘，当前一巡摸切五万，与 Akagi 建议一致](docs/images/review.png)

图中是合成示例，首次启动没有个人练习记录。保存练习后，可以按局次回看，选“仅看分歧”找出不同的选择。分歧本身不能说明谁打错了。

## 反馈与开发

- [常见问题](docs/usage.md#常见问题) · [报告问题](.github/ISSUE_TEMPLATE/bug_report.md) · [提出建议](.github/ISSUE_TEMPLATE/feature_request.md) · [参与贡献](CONTRIBUTING.md)
- [架构](docs/02-architecture.md) · [接口](docs/04-contracts.md) · [工作流](docs/05-workflow.md) · [维护交接](HOME.md) · [发行检查](RELEASE.md)

Copyright (c) 2026–2027 MahjongCodex contributors。自有代码、文档和合成截图采用 [Apache-2.0](LICENSE)。详见 [NOTICE](NOTICE) 和[第三方声明](THIRD_PARTY_NOTICES.md)。
