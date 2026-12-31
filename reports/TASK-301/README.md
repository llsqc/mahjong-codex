# TASK-301 · 验证中心布局与 DPI 离线检查

## 工具和结果

Windows x64，Python 3.13.9 标准库。在本卡工作树根运行，使用本卡手写的数值样例。

~~~powershell
. D:/MahjongCodex/scratch/activate.ps1
python -B tests/TASK-301/check_layout.py tests/TASK-301/example.json
python -B -m unittest discover -s tests/TASK-301 -v
~~~

示例输出 PASS synthetic geometry only 1120 760 DPI 96，退出 0。6 个测试方法全部通过，失败 0。1440×900、1120×760、960×720 DIP 和 96、120、168 DPI 共 9 个组合均接受。另验证共享边界、舍入、两像素不足、错序、16 个字段异常、16 个逐项缺失及 4 种 CLI 输入。CLI 对缺紧急停止、损坏 JSON 和重复键返回 1。测试临时文件只放本树 scratch。

## 输入约定

见 [完整示例](../../tests/TASK-301/example.json)。仅传一个显式的本地 UTF-8 合成 JSON 文件。工具不采集布局，不包含窗口、进程、图像、账号或对局内容。字段名和层级固定，重复键及额外字段拒绝。此格式为验证工具专用。

- dpi 为正整数。client_px 为客户区物理宽高整数，viewport_dip 为相同区域的逻辑宽高。比较两轴的 DIP × DPI / 96 与实际像素值，允许各差 1 像素。请使用独立的预期视口，避免按错误 DPI 从实测值反推预期。
- bands 必须有 top、middle、bottom，依次自上而下，每区至少一个控件。分区和所有 rect 均为相对客户区左上角的物理整数 [x,y,宽,高]，右下端不包含在内。允许留白和共边。宽高须为正，不允许跨区或任何正面积交叠。
- items 表示同层独立的功能槽位。必需 mode、target、environment、status、stats、latency、preview、region、events、faults 及六项操作 detect、start、pause、resume、stop、emergency。各项给出 band、rect 和 need_dip。分区归属由输入声明，适配换行布局。工具不约束特定控件必须在哪一行。共用位置的互斥控件须按独立合成用例评估，不能将重叠矩形当作已通过。
- need_dip 是内容自然宽高，含必要内边距。折行内容须按目标宽度独立测量高度。每轴最多容忍 1 物理像素不足。不能用被裁剪后的大小充当期望值。示例值仅为构造测试数据，不是产品最小尺寸。
- 首个失败在标准错误标出路径或原因，返回 1，参数用法错误返回 2。几何结果以输入为前提，不能证明字体可读、焦点可见、系统缩放正确、图像安全或实机性能。

## 后续独立复验方案（本卡未执行）

按 [第二阶段契约](../../docs/batch23b.md) 与 [公共类型](../../dotnet/src/Domain/ValidationContracts.cs) 复核。由 visual 子总控收到一级通知后，针对 desktop 完整开发 SHA 单独记录。

1. 核对源码 SHA、干净树、交接、启动命令、宿主与程序集 SHA-256。仅自建合成宿主注入模拟 IControl，直接传其自有 HWND，校验归属。无明确句柄即停止。禁止查找真实目标、枚举进程或用户窗口、操作游戏、联网、推理或创建就绪标记。
2. 依据已批准的上中下布局检查连接、环境与模式，安全预览及事件异常，常用操作及紧急停止。以 3980c50 的 V3.1 桌面原型核对色彩和层级，单列新验证中心独有内容。测三个逻辑尺寸，记录系统实际 DPI 和实测客户区物理尺寸。可用的 100%、125%、175% 环境分别复核，缺项留空，不改全局缩放。关注中文长提示、两位数计数、焦点、换行、遮挡、窗口缩小再恢复。
3. 合成 Status.Offline 两值核对标识，授权态仅模拟，绝不切换到真实源。分别注入空、单、多 Choices 和失效 Selected，校验目标切换及 Target 的分辨率、显示器、DPI 展示。用模拟调用记录核对 Detect、Start、Pause、Resume、Stop、Emergency 的参数、次数和不可用状态，紧急停止在运行和异常下均须可触达。
4. 覆盖 Idle、Ready、Waiting、Running、Paused、Stopped、Fault。后台 Changed 连续投递，核对 Message、Frames、Keys、Faults、Fps、LatencyMs、Events 与异常查看，暂停停止后无旧预览误导。关闭时释放控制器，迟到通知不得恢复界面。
5. 仅用白名单重绘的合成 PreviewPng，按 Readings 逐区切换，比对区域名称和坐标，未知值不编造。空图、损坏图、缺读数及异常恢复均须可控。绝不使用原始帧或真实牌局。
6. 仅截取本次自建验证中心客户区，原图和并排图留在本地忽略的 scratch。按状态记录参考、合成来源、DPI、尺寸、结果、差异及未测项。可比的等尺寸图使用 TASK-300 配对。新 SHA 重拍受影响状态并回归。裁剪、混淆模式或残留一律退回。验证中心宿主、系统 DPI、真实识别与交付包均未由本工具验证。
