# TASK-006 Windows 隔离安装与测试

在 Windows 11 10.0.26100 AMD64、标准 CPython 3.13.3、venv 自带 pip 25.0.1 上验证。按 TASK-003/004 的共同环境限定 Python 3.13 系列，仅锁定 Windows x64 轮包。pyproject.toml 只安装依赖元数据，探针和契约夹具仍从工作树运行。基础组和当前 unittest 无第三方依赖。Rust 继续使用 src/akagi/Cargo.lock。

## 复现

从工作树根 PowerShell 执行，使用全新目录。已有锁定轮包缓存时跳过 download。离线机器需先复制 scratch/wheels。每步检查退出码为 0。

~~~powershell
python -m venv .venv
$py = ".\.venv\Scripts\python.exe"
& $py -m pip --isolated download --only-binary=:all: --require-hashes -r scripts/windows-py313.lock --dest scratch/wheels
& $py -m pip --isolated install --no-index --find-links scratch/wheels --only-binary=:all: --require-hashes -r scripts/windows-py313.lock
New-Item -ItemType Directory -Force scratch/project
Copy-Item pyproject.toml scratch/project
& $py -m pip install --no-index --no-build-isolation "scratch/project[desktop,vision,capture,bundle]"
& $py -m pip check
& $py scripts/run_tests.py
& $py tests/TASK-006/smoke.py
& $py -m PyInstaller --onedir --log-level WARN --specpath scratch --workpath scratch/build --distpath scratch/dist tests/TASK-006/smoke.py
& .\scratch\dist\smoke\smoke.exe
python -m venv --without-pip .venv-core
& .\.venv-core\Scripts\python.exe scripts/run_tests.py
python scripts/manage.py check
git diff --check
~~~

将元数据复制到 scratch/project 可避免在根目录生成 egg-info。日常只运行 scripts/run_tests.py 即可，按 tests 下一级目录分进程执行 unittest discover，测试文件沿用 test*.py，子包遵循 unittest 发现规则。任一套件失败时继续其他套件并返回非零。准备好 TASK-004 上游与 cargo 后会自动运行本项目 cargo test --offline --locked，缓存不齐时会失败。

## 实测结果

- 首次联网解析遇沙箱 WinError 10013，经授权用 pip download 获取 PyPI 轮包。初选完整 PySide6 后缩至 Essentials，保留 Widgets，排除未使用的 WebEngine、PDF 与 Addons。按轮包元数据和文件 SHA-256 生成全组锁。用本地缓存复核 download，13 项全部匹配，新 venv 离线安装成功，元数据构建成功，pip check 输出 No broken requirements found。
- desktop 用 PySide6-Essentials 6.12.1，vision 用 NumPy 2.3.2 和 opencv-python 5.1.0.95，capture 用 windows-capture 2.0.1，bundle 用 PyInstaller 6.22.3。轮包许可标注分别为 LGPLv3 或 GPLv2/v3、BSD 系列、Apache 2.0、MIT、GPLv2+ 含打包例外。发布前仍需核查随附库、许可及通知。
- 预期源码和目录包均可启动无窗口 Qt、转换合成 BGR 像素 (1,2,3) 并读回 RGBA (3,2,1,255)，可导入 WindowsCapture。两次均输出 OK 并退出 0。
- 首轮锁一致性检查将包名下划线与连字符误判为差异，规范化后全依赖和纯标准库环境均通过 10 项。管理 4 项，TASK-003 本地模拟 4 项，TASK-006 两项覆盖锁与声明、同名模块隔离、故意失败后继续及跳过提示。两个环境均明确 SKIP TASK-004 Rust，本树缺 scratch/upstream/native_bot，PATH 未找到 cargo。未下载权重，未登录或调用云端。
- TASK-005 仍阻塞。三项候选仅验证本组合的安装与上述能力。未抓屏、测 DPI/透明穿透、OCR、真实牌局或净机发布。后续按对应任务实测后调整分组和锁。
