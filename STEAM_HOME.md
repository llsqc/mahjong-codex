# 家庭电脑 · Steam 雀魂视觉验证

仅适用于 validation/steam-home。目标是让 011 手牌、012 公共牌桌和 013 局况共用 005 捕获的一批静态图。分支已整合三个 BLOCKED 分支的代码，尚未完成真实验收。只用一个本地会话。无需 Akagi、.NET、Rust、额外 API 或公司工作树。

## 首次准备

使用 Windows 10/11 x64 本地桌面、Steam 版雀魂、Git for Windows、Codex 桌面端和 CPython 3.13 x64（本次验证为 3.13.3）。Python 完整安装时保留 Tcl/Tk、pip、venv、py 启动器。选普通本地目录，避免 OneDrive 等同步目录。以下命令在 PowerShell 逐行执行，失败即停。

```powershell
git clone --single-branch --branch validation/steam-home https://github.com/llsqc/mahjong-codex.git MahjongSteamHome
cd MahjongSteamHome
git status -sb
py -3.13 -m venv .venv
.\.venv\Scripts\python.exe -m pip install --only-binary=:all: --require-hashes -r scripts/steam-home.lock
.\.venv\Scripts\python.exe -B steam_home.py check
```

check 只跑离线合成测试和本地窗口控件预检，无需开游戏。参考结果为 005 共 10 项、011 共 19 项、012 共 26 项、013 共 24 项。若找不到 py，改用 Python 3.13 的完整可执行文件路径。若出现 init.tcl 错误，在本机交互桌面 PowerShell 重试，必要时修复 Python 的 Tcl/Tk 组件。无需激活虚拟环境。不要绕过哈希检查。

在 Codex 打开包含本文件的 MahjongSteamHome 文件夹，新建一个会话，粘贴 [家庭验证提示词](prompts/steam-home.md)。以后从仓库根执行命令。不要在有未提交工作的目录直接覆盖或重新克隆。

## 第一次采集

1. 只开一个 Steam 雀魂客户端，选自己的暂停牌谱或可保持静止的练习桌。完整露出客户区，关掉通知、弹窗和遮挡。不要开网页客户端。先告知会话牌桌已就绪。
2. 本人手动在本机终端运行下面命令。输入 STEAM 并回车，在 5 秒内切回雀魂，保持窗口大小、位置和牌桌内容不变。一次仅采三帧，相邻约 150 毫秒。

   `.\.venv\Scripts\python.exe -B steam_home.py capture`

3. 在本机审核窗口逐区拖框并点“保存选框”。hand 不含单独摸牌，draw 单独选。按自己、右、对家、左标注牌河、副露、点数，按实际画面补中央局况、宝牌、按钮和时钟。不确定或动的区域跳过。不能把姓名、头像、UID、通知等框进去。点“预览”，逐区确认只留下必要像素，再点“确认发布”。这里的发布只写本地磁盘。不能确认就取消，不重试到下一次本人批准。
4. 运行下列命令，三个模块只读同一批次。失败时核对本次是否确实保存了新批次，取消不会清除上次的 current.json。

   `.\.venv\Scripts\python.exe -B steam_home.py inspect`

## 结果与边界

- 数据根是本仓库 scratch/calibration/steam-v1。current.json 指向最新批次。信息只在本机处理，未选区域置黑。不要上传、粘贴或让会话查看真实截图。不要强制添加忽略文件。若异常退出留下 CAPTURE_READY，先确认没有采集进程，人工检查后只清理该失效标记，不复用。
- 无唯一 Steam 进程或非标准 Steam 安装路径可能触发 steam_selection。窗口不可见、遮挡、尺寸变化或像素不稳定时停止。不要绕过校验或改用全屏截取。
- inspect 给出批次和区域诊断。没有真实模板、人工标签或独立留出时，recognized 为 null 或 untested 属于未验证。三帧同一画面不能充当三个独立样本。按 reports/TASK-011、012、013 各自 README 补本地标签和不同局面的留出批次。静态图不验收动态倒计时。每次新增采集都需本人重新确认。
- 仅在 reports/steam-home/RESULTS.md 记录批次代号、尺寸、DPI、帧数、各区有效性、标签量、留出量、误识与拒识计数和阻塞原因。禁止记录个人路径、用户标识、原始日志或真实图片。确认范围后仅提交脱敏报告与必要的视觉代码、合成测试。回公司交接前另行授权推送 validation/steam-home，提供提交号。禁止合并至 main 或迁移分支。
