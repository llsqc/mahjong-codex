# 组件与权利边界

适用于 Windows x64 统一日志版。项目自有部分见 [NOTICE](NOTICE) 和 [Apache-2.0 原文](LICENSE)。来源核验可对照 [Apache 官网](https://www.apache.org/licenses/LICENSE-2.0.txt)。

## Lite 随包内容

- 根目录 MahjongCodex.exe 是在 Microsoft .NET SDK 10.0.405 的 Windows x64 apphost 10.0.16 模板上配置入口、框架搜索与项目资源生成的启动程序。15 个 MahjongCodex.*.dll 为项目程序集，其中 Akagi、Codex 是适配代码。demo-v1 含 20 份合成演示。牌面由 WPF 绘制，使用系统字体。
- 按微软 [.NET 总说明](https://github.com/dotnet/core/blob/main/license-information.md)和 [Windows 分项说明](https://github.com/dotnet/core/blob/main/license-information-windows.md)，宿主模板部分归入 MIT，原文附后。随包 ThirdPartyNotices.txt 从锁定 SDK 原样复制，涵盖上游项目声明。列在其中的组件不一定随此包分发。宿主与第三方材料保留各自署名。
- 用户另装微软官方 [.NET Desktop Runtime 10.0.x](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)（Windows x64）。Lite 不分发 hostfxr、共享框架、D3D 编译器、运行时安装程序或字体。安装、更新和数据处理请核对 Microsoft 提供的条款及[隐私说明](PRIVACY.md)。
- 旧便携版自带 .NET 运行时，另含适用 .NET Library 和 Windows SDK 条款的组件。旧包仅供历史回退，使用其原附许可和清单，不据本说明推定旧包再分发权。

## 包外依赖

- [原版 Akagi](https://github.com/shinkuan/Akagi) 及其日志、游戏、浏览器、[Codex 客户端](https://github.com/openai/codex) 和 [OpenAI 服务](https://openai.com/policies/) 由使用者另行取得和授权，遵循各自条款。仅使用本人获准的练习数据。
- [Akagi v3.10.0 的代码许可说明](https://github.com/shinkuan/Akagi/blob/v3.10.0/README.md#license--attribution)及 [LICENSE.txt](https://github.com/shinkuan/Akagi/blob/v3.10.0/LICENSE.txt) 指向 Apache-2.0。按仓库 TASK-004 核对，[native_bot](https://github.com/shinkuan/Akagi/tree/b6cc2134527106c0f7f78dcbb095a7783004a89d/native_bot) 可嵌入权重，训练来源涉及天凤日志。权重与训练数据的授权范围、权利链及再分发条件尚未确认。本包不含 native_bot、外部推理程序、模型权重或训练数据。合成演示供回放验证，不代表已获真实牌谱、训练集、模型或生成内容的再分发许可。不得从接口兼容推定授权。
- 仓库中另有历史或可选实现，如 src/akagi 的 Rust worker 依赖外部 native_bot 和 [serde_json](https://github.com/serde-rs/json)。未随此包提供，另行使用前须核实来源、许可证、链接方式及所需声明。
- 开发使用 Git、[PowerShell](https://github.com/PowerShell/PowerShell)、.NET SDK、[Python](https://www.python.org/) 与 [NuGet](https://www.nuget.org/) 锁定包。工具归档、测试依赖、缓存和源码不随轻量包提供。固定构建输入见仓库 migration/package/Prepare.ps1 和 dependencies.json。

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
