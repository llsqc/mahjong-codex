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

## 第五批 Steam 校准与留出

BLOCKED。验证命令返回 BLOCKED: no published current.json。无 calibration_id、分辨率、DPI、帧数及有效区域可报告。仅 011 可发布。未采集、未上传、未运行云端推理。无真实独立留出，无法报告准确率、漏检率或真实延迟。

发布后重跑第四条命令。入口固定读取 docs/10 共享根、比对批次副本并检查 PNG、尺寸与 HUD 区域。输出仅含元数据和非空计数。默认无真实模板，几何检查后仍以阻塞退出。需 011 提供已核实区域及相应标签信息，按同一共享版本在内存构造 Templates 后调用 src.vision.hud.verify.verify(ROOT, templates)。不另建真实标定。单帧独立检查不验证时间稳定性，非空计数不能代替准确率。后续用按对局隔离且带标注的留出帧核对逐字段误识及拒识，用带真实时间戳的序列验证抖动、消失及重开。

## 第十四批恢复

从 4d7ebd8 继续。仅运行上方第一条 TASK-013 离线测试，18 项通过。原有 12 项保留，新增 6 项覆盖四个点数朝向、无 HUD、指定版本与批次副本不符、黑区与低对比度及变化计数、非法字段与越界、重复键与损坏 PNG。之前的 010 和 007 结果仅属第五批。

只读入口支持 `..\env\.venv\Scripts\python.exe -m src.vision.hud.verify --batch <calibration_id>`，请将尖括号及内容替换为总控确认的版本。当前版本不符则停止。每次只读取一次 current.json，固定批次后检查副本、文件名、PNG 头、解码结果及区域边界。仅输出元数据与聚合诊断，不保存图片。

- missing 为未发布区域。无 HUD 时各字段非空计数仍为零。
- diagnostics 逐区给出宽高、全黑帧数 black、非全黑且灰度极差小于 45 的帧数 low_contrast、其余帧数 signal、相邻帧像素有变化的次数 changes。signal 不代表有可识别文字。全黑区强制未知，不能据此认定按钮消失。
- Templates 可选 score_turns 为各 score_i 配置逆时针旋转的直角个数 0 至 3，须有已核实方向。无配置不旋转，不根据座位猜测。

### 第十四批真实数据

截至本次交接，多次运行第四条命令均返回 BLOCKED: no published current.json。011 提交 f9575d7 已记录单次采集阻塞。无可锁定批次，分辨率、DPI、帧数未知，center、score_0 至 score_3、buttons 和 timer 均无可核验输入。未进行真实模板标定或识别，未测真实按钮消失、分数方向、读秒时序及延迟。

独立留出未测，无按对局隔离的标注数据。须待 011 发布后再核对同版区域，后续按第五批所述单独验证。

## 第十四批离线续作 · 基线 b4e5387

原验证仅统计非空识别，未逐项核对局况。原读秒有抖动检查，缺少面向调用方的时效与置信门槛。本轮仅用自建合成包与确定性时钟，未读取或写入真实数据包。

### 静态局况

使用 `verify(root, templates, expected_batch, labels=labels)`。labels 在内存中按清单相对帧名映射到已知字段字典，必须指定匹配批次。允许分别核对 match_format、round_wind、round_number、score_0 至 score_3。禁止将按钮和计时标签混入。未标注的字段为 untested。static_fields 的 total 包含漏检，matched、wrong、unknown、low_confidence 互斥。只有该字段全部已标注项正确且置信度至少 0.90 才标 pass。部分字段通过不代表其他字段通过，单包标签核对也不代表独立留出准确率。

模拟仅含中心和四家点数的包，已知局况和正确点数通过，故意标错的点数失败，未给标签的点数未测。缺失中心及低置信点数均计入分母。即使静态图含可读秒数，dynamic_clock 恒为 untested，deadline_ms 恒为 null。命令行不加载标签，仅提供诊断。

### 动态时钟

默认 Hud 不提供截止。仅在有真实单调采集时间的连续源上显式启用 `Hud(templates, live_clock=True)`，每帧 observe 后用同一时基调用 `deadline_ms(now_ms)`。返回可选的游戏计时终点估计，不能将 timer.value 自行加到当前时间。应用层仍须执行原有操作余量、固定上限和决策失效规则，返回 None 时不得沿用旧截止。

要求当前按钮非空，按钮、数字和锚点置信度均至少 0.90。未知、待稳定、乱序、零秒、早于采集、达到预计终点或距最近有效数字变化已满 1000 ms 均无有效截止。重复读数不刷新时效，同一轮估计只可提前。新决策须 reset。0.90 和 1000 ms 是本轮保守离线参数，缺少真实动态标定。

运行 `..\env\.venv\Scripts\python.exe -m unittest discover -s tests/TASK-013 -v`，24 项通过，含新增 6 项。覆盖 0.899 与 0.90、999 与 1000 ms、同秒重读、截止等号、按钮撤回及静态标签核对。真实静态校准、动态时钟及独立留出分别未测，维持 BLOCKED。
