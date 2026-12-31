# TASK-051 离线预打包记录

基线 12aeef4，Windows 11 build 26100 AMD64，CPython 3.13.3 x64，PyInstaller 6.22.3，hooks-contrib 2026.11，pefile 2024.8.26。使用现有 env 虚拟环境，未安装或修改依赖。

## 复现

在 portable 工作树根目录运行 PowerShell。重建会替换专用输出目录 dist/MahjongCodexPreview，勿在其中保存个人文件。搬移时保留整个目录及 _internal。

```powershell
$py = (Resolve-Path '..\env\.venv\Scripts\python.exe').Path
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:PYTHONUTF8 = '1'
& $py packaging/preview/build.py
& $py -m unittest discover -s tests/TASK-051 -v
& .\dist\MahjongCodexPreview\MahjongCodexPreview.exe --self-test
$LASTEXITCODE
```

构建脚本按自身位置确定源码根目录，隔离 PYTHONPATH，临时 spec、缓存和中间产物使用 scratch。早期尝试用 python -m packaging.preview.entry 遇到同名第三方 packaging 包，改用上述独立脚本及按路径加载的测试。已实际构建两次，第二次非交互覆盖成功，未要求逐字节可复现。

## 预期与实测

- 8 项测试全部通过。构建后从 scratch 自动运行真实 EXE，返回 0。另将完整目录复制为“离线 预打包”，从其父目录和“空白 目录”启动，并从后者启动原包。三次均禁用标准输入，仅保留系统路径与临时目录环境，退出 0，中文 UTF-8 输出正常，空目录无写入。
- 合成东风局含赤五，摸切 9m。真实领域校验、牌效、防守事实及理由复核得到 0 向听，5s、8s 各未见 4 张，9m 为座位 1 现物。单个候选仅验证算法，参考及错误回答由内存构造，复核剔除模拟的 99 张。未调用推理服务。
- 自检报告 src.manual、src.settings 均未包含。实测无参数和 --demo 均提示预打包并返回 2。单测注入异常返回 1，未输出异常原文。临时空模块文件验证发现逻辑，替身验证参数及退出码透传。050、052 合入后的实际交互、配置和 --demo 待总控重建验证。

## 包检查

[实测文件及 SHA-256](files.sha256) 共 62 个文件，20,438,732 字节。1 个控制台 EXE（Subsystem 3）、48 个 DLL、12 个 PYD 全部 PE Machine 0x8664，另有标准库 base_library.zip。内含 Python 313、VC/UCRT、libffi、OpenSSL 等。逐项检查常规导入表，包外依赖为 Windows 系统 DLL 或 API 集，清单见 test_native。未验证延迟加载及其他系统版本。

对目录、EXE 归档、PYZ 模块和标准库 ZIP 逐层检查，未发现配置、凭据文件、日志、测试夹具、真实牌局、字体、模型或推理运行时。源码模块范围为 domain、mahjong、decision 及调度包初始化所需的 akagi、codex_client、replay，客户端代码随包但自检未启动服务。检查二进制与解压内容未检出本机工作树、虚拟环境、解释器根目录或用户目录的 UTF-8、UTF-16LE 路径。检查范围限文件清单、模块和已知路径，未做任意秘密字符串全面审计。

仅本机非视觉离线验证。未验证净机、登录、实际推理、正式体验版、许可分发或游戏环境。后续正式发布及净机验收归 029/030。

## 总控集成复测

以上为独立开发分支记录。合入 050 与 052 后重建，已包含 src.manual 和 src.settings。配置未自动启用。修正 EXE 帮助命令并验证自检、东风战样例、半庄战参数、中文空格路径与错误输入。目录包共 62 文件，见 [集成清单](integrated.sha256)。压缩包解压后用半庄战交互输入 12340m123p123s77z、摸 1z，建议打 1z，输入 q 正常退出。仅本机控制台离线验证。ZIP SHA-256 为 d0bcca8b99e14dc9075a6070fdb186e4d968f77cf3d677214d71b2bec0d3559a。
