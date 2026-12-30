# TASK-013 局况与操作时钟

基线 6efe53f，Windows 11 26100，Python 3.13.3，NumPy 2.3.2，OpenCV 5.1.0。只读使用 env 工作树解释器。以下命令在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\hud 执行。

```powershell
..\env\.venv\Scripts\python.exe -m unittest discover -s tests/TASK-013 -v
..\env\.venv\Scripts\python.exe -m unittest discover -s tests/TASK-010
..\env\.venv\Scripts\python.exe -m unittest discover -s tests/TASK-007
..\env\.venv\Scripts\python.exe -m src.vision.hud.verify
..\env\.venv\Scripts\python.exe scripts/manage.py check
git diff --check
```

## 合成验证

013 的 12 项、010 的 9 项和 007 的 18 项通过。自建 OpenCV 字形、数组和临时 PNG 包，无游戏素材。以下预期均与实际一致。

- E2 与半庄、S4 与东风分别读取。E1 加未知文字保留局次，赛制为 null。四家按自身、下家、对家、上家输出，含负分，数字放大两倍可读。
- pon 与 pass 按画面顺序返回。重复、重叠、部分未知拒识。变化首帧立即撤回，稳定后与已知空闲画面一致才返回空数组。重现后可读新一轮更高秒数。
- 0 至 99 的单值识别通过。8 突变 2、回升 9、连续过快下降和停滞均拒识。正常 8 到 7 及缺帧后时间相符的读数可用。非纯数字、负秒数和无模板为 null。
- 覆盖增量及周期刷新、换批、乱序、无效帧、路径越界、跨批、缺区域和图像尺寸错误。测试用包仅在临时目录生成和销毁。

## 对接

每个源创建 Hud(Templates(...))，传入 TASK-010 默认多帧稳定的 Scan 和该帧 captured_ms 调用 observe。共享回放另传固定 batch_id。换源、决策终结或同按钮连续开局时调用 reset，换模板重建实例。无效扫描返回空字典，调用方须撤回全部旧值。其余返回按 region 索引的领域 Observation，未知值为 null、置信度 0。match_format 由状态层将 null 映射为 unknown。round_wind 和 round_number 同源，score_0 至 score_3 为点数，buttons 仅为可见标签，kan 不区分杠的类型，timer 是整数秒。不能据此推断合法动作或延长截止时间。

Templates 接受深底亮字 BGR 小图字典。digits 键为单个数字或负号，rounds 为 (风, 局号)，formats 为 east_only 或 hanchan，buttons 为可见标签，idle 为可选空闲区域全图。数字按空列分隔，模板按区域朝向提供，非数字模板需同尺度。相似度取最弱匹配和锚点置信度较小值，未经概率校准。数字阈值 0.88，中心 0.92，按钮 0.90。时间以首个有效秒数对应的预计终点检查，容许提前 1000 ms 或滞后 1200 ms。以上为合成参数。黏连数字、旋转、多色复杂底图、附加时间、按钮动画、缺失标签和错误首读需真实验证。

## Steam 校准与留出

BLOCKED。验证命令返回 BLOCKED: no published current.json。无 calibration_id、分辨率、DPI、帧数及有效区域可报告。仅 011 可发布。未采集、未上传、未运行云端推理。无真实独立留出，无法报告准确率、漏检率或真实延迟。

发布后重跑第四条命令。入口固定读取 docs/10 共享根、比对批次副本并检查 PNG、尺寸与 HUD 区域。输出仅含元数据和非空计数。默认无真实模板，几何检查后仍以阻塞退出。需 011 提供已核实区域及相应标签信息，按同一共享版本在内存构造 Templates 后调用 src.vision.hud.verify.verify(ROOT, templates)。不另建真实标定。单帧独立检查不验证时间稳定性，非空计数不能代替准确率。后续用按对局隔离且带标注的留出帧核对逐字段误识及拒识，用带真实时间戳的序列验证抖动、消失及重开。
