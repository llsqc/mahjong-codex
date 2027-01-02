# TASK-708 中文文档定向检查

基线 6f78de97d61cb45c71cf078ccac624a18bf5786b。文档及定向检查提交 5c6dcd6a2596439d198ea8a99f3c81dedf7c1b6b。后续只更新本卡、报告与交接。

## 实测

在 dev/task-708 根目录使用 Python 3.13 标准库与 Git 本地对象，未访问外部服务。

~~~powershell
../../scratch/tools/python/python.exe -B tests/TASK-708/check_docs.py 5c6dcd6a2596439d198ea8a99f3c81dedf7c1b6b
../../scratch/tools/python/python.exe -B scripts/manage.py check
git diff --check 6f78de9 HEAD
~~~

- 预阅版本 66ec5ba 含 38 处引用和 7 个锚点。补充雀魂网页范围、第三方依赖链接、无需扩展及返回码查看方法后，按新提交复测。8/8 委托路径大小写精确匹配，39/39 相对引用有效，其中 8/8 中文锚点各对应唯一标题。Git 对象内检查 2 个 Issue 模板的固定格式前置字段及 1 个 PR 模板的清单，3/3 通过。7/7 文本通过有限模式扫描，人工复读无私人路径、账号或密钥。41/41 操作和发行用语与对应源码或材料匹配，定向检查无失败。
- 唯一图片授权见 docs/batch38.md。CONTROL.md 记录开发 e15bd2d 对应的合成练习复盘截屏。只读取指定的 title-e15bd2d15e/client.png，人工查看仅有程序界面和合成记录，无账号、路径、私人窗口或真实对局。原件与提交图片 SHA-256 均为 80FD6A7378117F0DBBA29D52118C7185EF5996D485EEE53D90980FD907A4DD56。1960 × 1330，149642 字节。8/8 块 CRC 正确，只有 IHDR、sRGB、gAMA、pHYs、3 个 IDAT、IEND，无文本、EXIF 或尾随数据。只对此图强制暂存，未改忽略规则。
- 人工核对 App.xaml.cs 的无参数 ClientPages 分支、PracticeDesk 和 PracticeWindow。列表需开始分析，选文件直接确认。PracticeFrames 核对等待开局，PracticeNavigation 区分上一巡和筛选后的上一条，ReviewPages 区分未完成与离线重建。PracticeLibrary 与 TermCatalog 核实独立查词和向听数示例。Protocol 与 JointAnalysis 核实联合预检和订阅要求。
- 对照 build.cmd、migration/package/Build.md、Unified.txt、RELEASE.md、PRIVACY.md、NOTICE 和 THIRD_PARTY_NOTICES.md，确认本地未发行状态、入口、可信摘要、外部组件、联网和记录边界。首轮 Git 写入受沙箱限制，按授权仅为本任务本地提交提升权限。

未实测 GitHub 网站渲染、平台模板加载、外链访问、构建、程序启动或真实使用。未开窗、读取真实日志、推理、查询账号、全测、推送、发 PR 或发布。未产生新的构建包或截图。
