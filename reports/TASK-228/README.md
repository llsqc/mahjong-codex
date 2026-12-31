# TASK-228 Windows x64 便携候选复验

基线 95490fb4d8d8dc75d014a641025a09d8ca9a751e。Windows x64、SDK 10.0.405、PowerShell 7.7。内部离线 REVIEW，未发布。

## 使用

本树 scratch/MahjongCodex-V31-Portable-win-x64-228.zip 共 76,860,789 字节。SHA-256 为 0F625760AE22721BB976B92787FAA7586A641805E1AC6481FDEBA0C57191FE59，相邻 .zip.sha256 可核对。完整解压到新建可写目录，保留目录结构。进入同名目录，双击 MahjongCodex.App.exe 进入 V3.1 对局助手，使用 20 场合成记录。也可在该目录执行下列命令。

~~~powershell
.\MahjongCodex.App.exe --synthetic-log
~~~

列出候选，选择内置合成日志，选东风或半庄后开始，停止后可重选。仅有内置写入器及进程内模拟。StartupRouter 只接受无参数或单个上述参数，保存的设置不决定真实入口。无外部日志路径、游戏、账号或真实推理。退出后可分别备份 config/demo.json 和 config/synthetic.json。保留旧 R2 目录可直接退出换回。另行解压原 RC3 后，在新便携目录执行 .\Rollback.ps1 -Previous "D:\原版目录\MahjongCodex-V31-win-x64-217rc3"。替换为实际旧目录，不覆盖旧包。

## 复现与检查

在 cs-portable 根目录使用新 PowerShell 进程。首次复制合成库，已有同版库跳过复制。重建用未占用的新名称，复验现有 ZIP 只需设置名称并运行最后一行。先核对上述 ZIP 摘要。

~~~powershell
$name = 'MahjongCodex-V31-Portable-win-x64-228'
New-Item -ItemType Directory scratch -Force | Out-Null
if (!(Test-Path scratch/demo-v1)) { Copy-Item ../csharp/scratch/demo-v1 scratch -Recurse }
& ./migration/package/Build.ps1 -Task228 -Name $name -Feed (Resolve-Path ../csharp/scratch/packages).Path
& ./tests/TASK-228/Task228.ps1 -Zip "scratch/$name.zip" -Run
~~~

- 构建前已创建 scratch。仅对 dotnet/tests/App.Tests/App.Tests.csproj 使用 --locked-mode --source 本地绝对目录 -p:NuGetAudit=false。ArtifactsPath 隔离还原图，App Release build --no-restore，0 警告 0 错误。原 R2 构建分支未执行。初试共享输出夹带库 deps.json 被白名单拒绝，改取独立 bin/App/release。初次复制脚本变量展开有误，改为运行时取路径。仅最终输出打包。
- 复用 098 Verify.ps1。ZIP 顶层、重复路径、524 文件及完整摘要通过，含 523 条内部哈希与清单自身。另用单项 extra.txt 测试 ZIP 确认越界拒绝。运行时 479 项逐个核对，含 LICENSE.txt、ThirdPartyNotices.txt。项目 15 DLL、AMD64 apphost、deps 与 runtimeconfig 由白名单限定。无项目调试符号或开发树路径，宿主只查 AppLocal 和 AppRelative/runtime。未装入 Python、测试工具、外部程序、凭据、模型或配置。20 份记录与 Manifest 和 RC3 一致。140 局 1498 窗口逐项行为沿用 227，未重复该套件。
- 采用卡内允许的 PowerShell 实包测试。scratch/final228.txt 对应 scratch/便携 复验 c4fa6001。工作目录在包外，候选 PATH 限系统目录，DOTNET_ROOT 与 DOTNET_ROOT_X64 指向不存在目录。演示 183176、157140，回退 RC3 180172，联调 89184 均退出 0。四个进程 hostfxr、hostpolicy、coreclr、wpfgfx_cor3 均来自候选私有 10.0.16。演示初值 balanced，复制 safe、0.75 后重启与回退摘要不变，父进程设置和原配置核对通过。联调单独应用偏好生成 synthetic.json，demo.json 未变，临时模拟目录退出清除。
- 早期 scratch/verify.txt 的 104476、34916、113400 和 scratch/task228.txt 的 28520、194268、102732、92756 均退出 0。原 RC3 39 项通过。R2 ZIP 0820AD239BAADC060D637E16D16DE3DB5AE013819128D9DDAE5B613F2312692B，RC3 ZIP 5E9E1E2664625B3F9D95F31C3A2FB32314FFD48FC13C42FE0D437245D40C72AA，前后不变。098 校验会比对当前 README，历史 R2 整包复验应使用其对应版本说明文件。

## 交付界面

3980c50 原型文件无差异，左列参考 ../control/scratch/visual-v31/html-*-150.png。新解压 scratch/验收 下同名目录，以 scratch/ui.ps1 -Build '验收/MahjongCodex-V31-Portable-win-x64-228' 及追加 -Synthetic 分别运行。仅目标路径和 PID 的 PrintWindow 客户区。scratch/default.txt 演示 161724、synthetic.txt 联调 57512 均退出 0。原图 scratch/screens，以下并排图仅供浏览，均为实际 144 DPI。

| scratch 图 | 观察 |
|---|---|
| pages.png | 2160×1350 三页导航、绿桌、金色首选、分隔摸牌、建议与三家风险、进张和牌河可辨。比原型多演示控制栏，内容下移可滚动。逐巡复盘按实际记录展开，偏好页保留更多设置入口。 |
| sizes.png | 1680×1140 保持双栏，1230×1275 导航折行、建议单栏。右侧滚动条可见。切第 2 场第 2 局，步进到 2/12，调整进度后播放暂停至 7/12，手牌、首选与风险同步变化。 |
| overlay.png | 原型内嵌浮窗对独立窗口。分歧展开 600×898，依据和进张较长。他巡缩至 281×64，鸣牌 600×222。联调 V 收紧至 473×346，“手切”末字换行仍可读。 |
| flow.png、screens/synthetic-float.png | 联调初始未选源，东风启动、停止清空、半庄重选、复盘与偏好均有模拟标记。详细窗 600×883 同巡二万和五万分歧。切页键盘焦点虚线可见。 |

未观察到新增遮挡或乱码。选择栏 UIA 枚举受限，用目标命中及焦点核查后操作。Esc、H 已发键，未单独取隐藏证据。普通巡自动紧凑、立直单独展开未在此包独立复测。未测 125%、跨应用失焦穿透、净机、真实日志、游戏、账号、额度或实际推理。视觉待迁移子总控复核，旧暂停项不变。

## 迁移线独立复验
交付副本 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/csharp/scratch/MahjongCodex-V31-Portable-win-x64-228.zip，与开发树 ZIP 同摘要。独立检查全部 CRC、523 项哈希和 15 个项目 DLL，未发现本机工作树路径或项目 PDB 引用。验收树运行 ./tests/TASK-228/Task228.ps1 -Zip ./scratch/MahjongCodex-V31-Portable-win-x64-228.zip -Run，在 scratch/便携 复验 2d117486 验证 524 文件、479 运行时项、原 RC3 39 文件及 20 份一致记录。演示、配置副本、回退、合成联调均正常退出。联调 PID 151500，私有模块、配置隔离、临时目录回收通过，原设置及 R2、RC3 哈希不变。
独立重建 V31-228-independent 时 SDK 嵌入当前治理提交 796abb3，15 个项目 DLL 与 EXE 摘要不同。核实 git diff 95490fb -- dotnet/src 无差异后，单次构建设置 SourceRevisionId=95490fb4d8d8dc75d014a641025a09d8ca9a751e，按前述 -Task228 命令生成 V31-228-same-revision，523 项摘要完全一致。重建包仅作核对，交付仍为原名 0F625760 包。
已人工核对 cs-portable/scratch 下 pages、sizes、flow、overlay 四图，三页、窄屏换行及双栏、紧凑和详细、切换停止清空通过。仅本机 150%，接受播放条及模拟控制栏、紧凑末字换行。未实测净机、125% 和真实来源。选择栏自动化枚举限制见 227。
