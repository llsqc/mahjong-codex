# 组件与权利边界

适用于 Windows x64 统一日志版。项目自有部分见 [NOTICE](NOTICE) 和 [Apache-2.0 原文](LICENSE)。来源核验可对照 [Apache 官网](https://www.apache.org/licenses/LICENSE-2.0.txt)。

## 随包内容

- 根目录 MahjongCodex.exe 是经配置的 Microsoft .NET apphost。15 个 MahjongCodex.*.dll 为项目程序集，其中 Akagi、Codex 是适配代码。demo-v1 为 20 份合成演示。牌面由 WPF 绘制，使用系统字体，未附字体文件。
- [Microsoft .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) 的 Windows x64 组件由一键构建从 SDK 10.0.405 提取。runtime 包括 host/fxr、Microsoft.NETCore.App 和 Microsoft.WindowsDesktop.App 10.0.16 等 479 件，含诊断工具 createdump.exe。见 runtime-10.0.16.sha256 和整包 SHA256SUMS.txt。
- 实际随包文件为 runtime/LICENSE.txt（MICROSOFT SOFTWARE LICENSE TERMS · MICROSOFT .NET LIBRARY）及 runtime/ThirdPartyNotices.txt（.NET 依赖声明）。以上游原文为准。源码中对应的哈希在 migration/package/runtime-10.0.16.sha256。公开前须核实 apphost 和运行时各自适用条款与材料完整性，见 [发行检查](RELEASE.md)。

## Windows 组件许可

微软的 [.NET 总说明](https://github.com/dotnet/core/blob/main/license-information.md)提醒，编译器生成的应用仍需考虑嵌入的运行时部分。[Windows 分项说明](https://github.com/dotnet/core/blob/main/license-information-windows.md)用于定位下列条款，实际权利以相应许可为准。

| 范围 | 许可与检查 |
|---|---|
| coreclr.dll、Microsoft.DiaSymReader.Native.amd64.dll、PresentationNative_cor3.dll、vcruntime140_cor3.dll、wpfgfx_cor3.dll | 五项适用 .NET Library。保留 runtime/LICENSE.txt。coreclr 可能在 Windows 错误报告中附加崩溃遥测，见[隐私说明](PRIVACY.md)。 |
| D3DCompiler_47_cor3.dll | 参照 [Windows SDK 条款](https://learn.microsoft.com/en-us/legal/windows-sdk/license)。[REDIST 清单](https://learn.microsoft.com/en-us/legal/windows-sdk/redist)所列 d3dcompiler_47.dll 与本包文件名不同，须另核实对应关系与分发依据，不能凭相似名称认定许可。 |
| 其余 .NET 文件和根程序使用的 apphost 部分 | 按 Windows 分项说明归入 MIT，原文附后。根程序基于 SDK 的宿主模板配置，另含项目资源。此归类不覆盖整个项目或其他依赖。 |

随包条款第 2 节为数据说明，第 3 节包含实质功能、有效版权声明等要求。[微软在线 .NET Library 条款](https://dotnet.microsoft.com/dotnet_library_license.htm)的第 2 节讨论第三方组件，第 3 节另有不得独立分发等要求，赔偿范围表述也有差异。在线文本不替换所附原件。公开前须确认适用版本和义务，包括下游同意、赔偿及抗辩、保留标识、分发限制及 Windows SDK 的平台要求。尚未确认的事项见[发行检查](RELEASE.md)。

## 包外依赖

- [原版 Akagi](https://github.com/shinkuan/Akagi) 及其日志、游戏、浏览器、[Codex 客户端](https://github.com/openai/codex) 和 [OpenAI 服务](https://openai.com/policies/) 由使用者另行取得和授权，遵循各自条款。仅使用本人获准的练习数据。
- [Akagi v3.10.0 的代码许可说明](https://github.com/shinkuan/Akagi/blob/v3.10.0/README.md#license--attribution)及 [LICENSE.txt](https://github.com/shinkuan/Akagi/blob/v3.10.0/LICENSE.txt) 指向 Apache-2.0。按仓库 TASK-004 核对，[native_bot](https://github.com/shinkuan/Akagi/tree/b6cc2134527106c0f7f78dcbb095a7783004a89d/native_bot) 可嵌入权重，训练来源涉及天凤日志。权重与训练数据的授权范围、权利链及再分发条件尚未确认。本包不含 native_bot、外部推理程序、模型权重或训练数据。合成演示供回放验证，不代表已获真实牌谱、训练集、模型或生成内容的再分发许可。不得从接口兼容推定授权。
- 仓库中另有历史或可选实现，如 src/akagi 的 Rust worker 依赖外部 native_bot 和 [serde_json](https://github.com/serde-rs/json)。未随此包提供，另行使用前须核实来源、许可证、链接方式及所需声明。
- 开发使用 Git、[PowerShell](https://github.com/PowerShell/PowerShell)、.NET SDK、[Python](https://www.python.org/) 与 [NuGet](https://www.nuget.org/) 锁定包。工具归档、测试依赖、缓存和源码不随便携包提供。固定构建输入见仓库 migration/package/Prepare.ps1 和 dependencies.json。

## .NET MIT 许可原文

[来源](https://github.com/dotnet/core/blob/main/LICENSE.TXT)

~~~text
The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
~~~
