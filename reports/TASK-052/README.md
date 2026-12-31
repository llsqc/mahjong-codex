# TASK-052 本地配置离线验证

Windows 11 build 26100，Python 3.13.3，仅标准库。基线 12aeef4。工作树根目录执行以下命令。

    python -m unittest discover -s tests/TASK-052 -v
    python scripts/manage.py check
    git diff --check
    git diff --cached --check

## 输入和结果

测试使用 TemporaryDirectory、合成 JSON 和虚构中文 worker 路径。10 项通过。

|检查|预期与实测一致|
|---|---|
|缺失和默认|缺文件返回默认且不建目录，显式保存才建目录。仅含版本可应用默认，未知风格字符串回到 balanced|
|损坏与边界|坏 UTF-8、截断、重复键、非对象、缺版本、超深及超过 256 KiB 的文件报错，原内容保留。目录读取返回 read_failed|
|字段白名单|未知键及凭据字段拒绝。版本、类型、路径、模式和超时非法均拒绝，布尔值不能充当整数。保存前再次拒绝超预算对象|
|往返|中文目录和文件名、两种预留模式、两种预留风格与 1、4200、5000 毫秒组合均可往返。运行副本只用 deep 和 balanced，路径不进 repr|
|原子更新|真实文件系统同目录写入，替换前观察完整新旧文件，再调用真实 os.replace。模拟 fsync 和 replace 抛错，旧文件逐字节不变，无临时文件残留|

## 接口与边界

src.settings.load(path) 和 save(path, settings) 要求显式 pathlib.Path。UTF-8 JSON 必填整数 schema_version=1。其余默认 akagi_path=null、decision_mode=deep、timeout_ms=5000、play_style=balanced。路径为本地 worker 文件路径字符串，只检查语法，不访问目标。SettingsError 继承 ValueError，只输出固定原因码。模块不记录日志，不提供凭据字段。调用方勿记录原文件或路径。

保存原始 Settings。TASK-028 取 loaded.effective() 供运行，若与原值不同可提示预留选项未开放。smart、fast、safe、high_value 仅存储。timeout_ms 是 1–5000 的整数总预算，接线时须取开始时间加预算与操作截止时间的较早者，各阶段共享。无服务调用。

不涉及真实配置、真实 worker、推理、游戏或视觉验证。未测断电持久性、并发写冲突及目录权限导致的清理失败。原子替换不提供多写者冲突检测。实际接线和目标文件可信性检查留给集成层。
