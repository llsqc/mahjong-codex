# 组件与权利边界

适用于 Windows x64 统一日志版。项目自有部分见 [NOTICE](NOTICE) 和 [Apache-2.0 原文](LICENSE)。来源核验可对照 [Apache 官网](https://www.apache.org/licenses/LICENSE-2.0.txt)。

## 随包内容

- 根目录 MahjongCodex.exe 是经配置的 Microsoft .NET apphost。15 个 MahjongCodex.*.dll 为项目程序集，其中 Akagi、Codex 是适配代码。demo-v1 为 20 份合成演示。牌面由 WPF 绘制，使用系统字体，未附字体文件。
- [Microsoft .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) 的 Windows x64 组件由一键构建从 SDK 10.0.405 提取。runtime 包括 host/fxr、Microsoft.NETCore.App 和 Microsoft.WindowsDesktop.App 10.0.16 等 479 件，含诊断工具 createdump.exe。见 runtime-10.0.16.sha256 和整包 SHA256SUMS.txt。
- 实际随包文件为 runtime/LICENSE.txt（MICROSOFT SOFTWARE LICENSE TERMS · MICROSOFT .NET LIBRARY）及 runtime/ThirdPartyNotices.txt（.NET 依赖声明）。以上游原文为准。源码中对应的哈希在 migration/package/runtime-10.0.16.sha256。公开前须核实 apphost 和运行时各自适用条款与材料完整性，见 [发行检查](RELEASE.md)。

## 包外依赖

- [原版 Akagi](https://github.com/shinkuan/Akagi) 及其日志、游戏、浏览器、[Codex 客户端](https://github.com/openai/codex) 和 [OpenAI 服务](https://openai.com/policies/) 由使用者另行取得和授权，遵循各自条款。仅使用本人获准的练习数据。
- [Akagi v3.10.0 的代码许可说明](https://github.com/shinkuan/Akagi/blob/v3.10.0/README.md#license--attribution)及 [LICENSE.txt](https://github.com/shinkuan/Akagi/blob/v3.10.0/LICENSE.txt) 指向 Apache-2.0。按仓库 TASK-004 核对，[native_bot](https://github.com/shinkuan/Akagi/tree/b6cc2134527106c0f7f78dcbb095a7783004a89d/native_bot) 可嵌入权重，训练来源涉及天凤日志。权重与训练数据的授权范围、权利链及再分发条件尚未确认。本包不含 native_bot、外部推理程序、模型权重或训练数据。合成演示供回放验证，不代表已获真实牌谱、训练集、模型或生成内容的再分发许可。不得从接口兼容推定授权。
- 仓库中另有历史或可选实现，如 src/akagi 的 Rust worker 依赖外部 native_bot 和 [serde_json](https://github.com/serde-rs/json)。未随此包提供，另行使用前须核实来源、许可证、链接方式及所需声明。
- 开发使用 Git、[PowerShell](https://github.com/PowerShell/PowerShell)、.NET SDK、[Python](https://www.python.org/) 与 [NuGet](https://www.nuget.org/) 锁定包。工具归档、测试依赖、缓存和源码不随便携包提供。固定构建输入见仓库 migration/package/Prepare.ps1 和 dependencies.json。
