# TASK-217 · V3.1 桌面候选 RC3

dev/task-217 从 750c7a8 集成 210–216。候选源码取 git log -1 --format=%H dev/task-217。项目总控已验收本机 150% 实窗，097 继续暂停。遵循 7bf0d53 的视觉流程和 3980c50 的 HTML 定稿。

## 运行及复验

本地目录 D:/tools/MahjongCopilot/MahjongCodex/.worktrees/cs-render/scratch/。Windows x64，.NET Desktop Runtime 10 x64，构建 SDK 10.0.405。保持目录完整，启动 MahjongCodex-V31-win-x64-217rc3/MahjongCodex.App.exe。默认对局助手，复盘可看结算与终分。主窗默认 V 打开或切换浮窗，H 显隐，Esc 隐藏。离线偏好仅本次有效。

- 同名 .zip SHA256 5E9E1E2664625B3F9D95F31C3A2FB32314FFD48FC13C42FE0D437245D40C72AA。39 个文件与同名 .sha256 逐项相符，ZIP CRC 通过。EXE SHA256 BCB7119519056DB6199606E39FDF32323DE428FEE530FB0B32665C1840A87440，版本以整包为准。
- 离线包源为相邻 csharp/scratch/packages。dotnet 下针对 tests/Desktop.Tests 和 tests/App.Tests 分别用 dotnet restore 项目 --locked-mode --source 本地包源 -p:NuGetAudit=false。复跑命令如下。

~~~powershell
dotnet test tests/Desktop.Tests --no-restore -c Release --filter 'FullyQualifiedName~Task210|FullyQualifiedName~Task211|FullyQualifiedName~Task212|FullyQualifiedName~Task213|FullyQualifiedName~Task214|FullyQualifiedName~Task215'
dotnet test tests/App.Tests --no-restore -c Release --filter 'FullyQualifiedName~Task216|FullyQualifiedName~Task217'
Set-Location ..
& ./migration/demo/Build.ps1 -Name MahjongCodex-V31-win-x64-217-recheck
~~~

结果分别为 42/42、4/4、209 包内回归 1/1。无全局测试。打包命令要求新目录名。固定 26789b7 对应的 20 场离线 JSON，140 局、1498 个决策窗口。仅合成旁注与离线计算，ForView 单独检查动作、时间与来源，Session 为空、Live/Ready 为假。普通巡与分歧依据同巡动作。独立练习使用另外构造的状态与 ValidateAction，复盘仍读原记录。无账号、真实推理、真实日志、游戏或联网。

## 真实窗口与原型对照

原型图在同级工作树 control/scratch/visual-v31/html-*.png。下列图在本树 scratch/screens/，RC3 使用 rc3- 前缀。150% 即 144 DPI。rc3-exe.png 来自启动最终包后按 EXE 全路径、唯一进程、客户区 PrintWindow。其余图由本地 scratch/QA WPF 宿主加载最终包 15 个哈希一致的 DLL，运行真实 App 和独立窗口，经控件调用、选择与进度事件驱动，仅抓本进程自己的窗口。不是自动化鼠标实点。早期窗口工具曾把遮挡内容带入临时图，已删除该临时图，后续只使用 PrintWindow。无验收图或包入库。

| 场景 | 截图后缀 | 复核记录 |
| --- | --- | --- |
| 启动 | exe、home | 2160×1350 像素，对应 1440×900 DIP。白栏 64，版心 1140，牌桌 234。修复导航裁剪、局次挤压、双重抬升和重复箭头。显示层万筒索字排序，摸牌分隔，原始牌序与手切摸切映射保留。 |
| 切场、局、巡 | seek、trial、history、settings | 先后步进、播放后暂停、滑块定位、第 2 局、场 11、返回 01、切复盘与偏好。试打保留首选。复盘含结算、终分、当时手牌与动作。偏好无演示播放条。 |
| 分歧、紧凑 | detail、compact、normal、turn11 | 01 首巡分歧自动展开，手动紧凑，普通第 8 巡自动紧凑，第 11 巡标题与按钮留隙。三家依据缩短，主面板展开详文。 |
| 立直与非本人 | riichi、other | 11 首局第 7 巡下家立直并分歧；对手回合收缩无建议，隐藏检查通过。未用此图单独证明无分歧的立直触发。 |
| 独立牌例 | callmain、call、calltrial、pon、kan、kanfloat | 吃、碰、明杠及过。五万牌例与原型四索不同，单列练习，不写回牌谱。 |
| 小屏和窄屏 | small、smallbottom、narrow、narrowbottom | 1120×760 和 820×850 DIP 实测，像素 1680×1140 与 1230×1275。窄屏导航换行、双栏变纵排，滚动可达底部。初始外窗按当前显示器工作区封顶并居中。 |

差异与未验项：助手与复盘增加约 38 DIP 播放条，牌谱分歧与多进张使卡片增高。浮窗多三行短依据。合成数据缺失项保持未知。鸣牌为独立练习，样式与示例仍有差异。未修改系统缩放，100% 和 125% Windows 实窗、物理 1366×768、混合 DPI 跨屏及完整鼠标和快捷键组合矩阵未验。未将缩放图片视作实测。

## 迁移线验收 DONE

- 审核提交 e95f107e81930d8a71a14bacc82ec79ffa774872。迁移树无快进合并后，dotnet 和 migration/demo 与审核提交一致。Release 离线复验 Desktop 210–215 共 42/42，App 209、216、217 共 5/5。
- 项目总控从独立目录 D:/tools/MahjongCopilot/MahjongCodex/scratch/V31-217rc3/MahjongCodex-V31-win-x64-217rc3 启动，39 个文件与 RC3 清单相符。确认主页、复盘、设置、独立浮窗及小屏对照，接受回放条与内容差异。V 切为紧凑、复盘选择第二巡同步浮窗、Esc 隐藏、返回对局保持第二巡均通过。
- 视觉结论限定本机 150%。100% 和 125% 未实测。仅关闭 cs-render/scratch 下本轮三个试验实例，保留独立交付程序。097 和发布继续暂停，无新增派单。
