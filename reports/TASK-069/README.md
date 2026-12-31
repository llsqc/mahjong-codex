# TASK-069 本机离线预检

在 releasecheck 根目录执行第一条 Python 命令即可预检。只读使用既有 env，Windows 11 10.0.26100 AMD64，CPython 3.13.3，PyInstaller 6.22.3，hooks-contrib 2026.11，pefile 2024.8.26。无新增依赖。

~~~powershell
$py = '..\env\.venv\Scripts\python.exe'
& $py -B -m scripts.releasecheck
$LASTEXITCODE
& $py -B -m unittest discover -s tests/TASK-069 -v
& $py -B scripts/manage.py check
git diff --check
git diff --cached --check
~~~

标准输出为 JSON，退出 0 且 ok 为 true 表示本机预检通过。失败退出 1，按 stage 排查，子进程原始输出不写入报告。每次在 scratch/<run>/ 创建全新快照，复制指定模块的 Git 已跟踪 Python 文件及固定脚本、夹具与测试。inputs_sha256 按排序后的相对文件名 UTF-8、零字节和文件 SHA-256 原始摘要串联再哈希。commit 为运行时 HEAD。保留独立目录包 dist/MahjongCodexPreview 及快照供复核，不写工作树顶层 dist。失败目录可能有半成品，不可用于发布。

## 实测

[最终结果](result.json) 基于 200d4ce，耗时 25.054 秒，退出 0。仅合成数据，049 的子进程是测试替身。未传入真实 worker。

- 沿用 064 合并审核清单，默认 042、046、049、053、055、056、058、059，加 060 strategy、061 pool、062 observer、063 turns。12 组 116 项通过，完整结果匹配 064 integrated.json。053 双赛制各 11 次，合计候选完整 22、合法 20、偏好 16、证据准确 20、刻意漏答 2、异常 0。059 合成复盘 42 次，迟到 4、兜底 2。057 手动练习另通过 8 项。
- 051 构建后运行真实 EXE 自检，9 项测试通过。搬到含中文空格目录，从空目录自检、示例建议打 1z、半庄参数、帮助、无效手牌退出 2、逐巡中文文件导入且 Akagi 未启用。另一次 --demo 进程启动至退出 132.634 ms，仅单样本，含启动开销。
- 62 文件均记 SHA-256。按 063 清单限定相对路径，60 个 DLL/PYD 同时固定哈希。EXE 和标准库 ZIP 随构建生成，仅记本次哈希。051 检查 x64、常规导入、内嵌归档和已知本机路径。未覆盖延迟加载、任意秘密字符串及伪装在受信代码中的数据。
- historical_mock 为历史证据，按 UTF-8 换行归一为 LF 后校验固定摘要。043 的 20 组等价，完整、冷缓存、命中路径 P95 分别为 53.5428、844.9652、1.2117 ms，推理时钟为模拟值。054 复算原日志 458 轮、1800.495168 秒，两赛制过期展示均为零。此次未重跑长测或 043 性能采样。基线、依赖或用例数变更须复核后更新。
- 首轮实际退出 1，064 中 060 缺少 benchmarks.offline.latency，补齐快照后两次独立构建通过。本卡 6 项通过，覆盖证据缺失与篡改、子进程失败阻断构建、跳过测试、旧目录保留、新增凭据文件、日志、模型及 worker、缺失或篡改 DLL。初版单测替换全局 check_output 影响 Windows 版本读取，已缩小替换范围。

未验收净机、无独显、许可与分发、账号隔离、断网环境、登录、真实推理、额度、Steam 实战、M5、视觉、捕获、图像、窗口或悬浮窗。无发布或推送。净机及正式发布仍归 029/030。
