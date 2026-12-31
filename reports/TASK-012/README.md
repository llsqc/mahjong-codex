# TASK-012 公共牌桌验证

Windows，dev/task-012 基线 6efe53f，Python 3.13.3，NumPy 2.3.2，OpenCV 5.1.0。仅只读使用共享解释器，无新增依赖。

在 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\table 运行

```powershell
& ..\env\.venv\Scripts\python.exe -B -m unittest discover -s tests/TASK-012 -v
& ..\env\.venv\Scripts\python.exe -B -m unittest discover -s tests/TASK-010
& ..\env\.venv\Scripts\python.exe -B -m src.vision.table.probe
& ..\env\.venv\Scripts\python.exe -B scripts/manage.py check
git diff --check
git diff --cached --check
```

## 合成输入

TASK-012 11 项通过，TASK-010 9 项通过。测试代码生成纯色背景与位图符号，模板与测试图共享字形。固定种子对 37 牌码各四向横置加入 ±6 通道噪声，148 例牌码及横置位置符合预期。仅说明该合成条件下可区分，不能外推 Steam 表现。

- 四向牌河前两行各六张，末行七张仍按顺序输出，横置左右旋转均可读。夹空、截断、重复立直标记、局部遮挡、模板歧义拒识。
- 左中右来源按相对座位 −1、2、+1 解析。吃、碰、大明杠、暗杠、叠牌加杠与宝牌指示牌通过。连续相同吃保留两组，同牌河只关联消失的末张。赤五被碰后加杠保留原提供者，带 called_by 的历史通过领域 State 严格校验。
- 帧缓冲变化、无效、DPI 变化、遮挡清空旧结果。临时合成包验证 PNG 解码和稳定帧接入，拒绝绝对路径、穿越和跨批次。

## 接入与限制

每个版本单独构造 TableReader({区域名: Faces(正向牌码到 BGR 图的映射, 背景)})。背景是座位归正后的 BGR 三元组或等尺寸空桌数组。back 表示牌背。模板应覆盖全部候选且同尺寸。按 010 顺序调用 read(scan)，无效扫描返回空映射，调用方须丢弃旧值。有效扫描提供九个 Observation，缺失、pending、失败均为 null，置信度取锚点和最低匹配分的较低值，未经概率标定。

river_i.value 为 discards 和从零起的 riichi_index，后者为空只表示未见横牌。meld_i.value 为 v1 副露列表，dora.value 为已翻指示牌列表。014 可对同局相邻完整稳定快照调用 called_discard(before, after, caller)，按 source 和 visible_index 标记历史原条目，禁止重复追加。跳帧未见来牌、跨局、横牌被鸣后立直状态须由事件层保留或判未知。

依赖背景差、分离的牌面、近固定尺度、底边对齐和副露间距。贴合、透视、光效和真实牌背均未验证。遮挡完全还原背景时可能误判为空或漏掉末张。隐藏五牌无法排除赤五时整组拒识。真实标定未确认前不得用于实战。

## Steam 与留出

只读探针返回 BLOCKED（no published Steam pack）。无 calibration_id、分辨率、DPI、帧数或有效区域可报告。真实校准、独立对局留出、准确率、拒识率、赤牌混淆和真实延迟均未测。

待 011 发布同一版本后重跑探针。入口只读取 current.json 指向的批次并核对 manifest、PNG、尺寸、区域与稳定帧数。命令行未传模板时 recognized 为 null。由 011 提供经确认的对应区域模板与背景后可调用 inspect_pack(ROOT, models) 检查非空数，版本切换须重建模型。按独立对局人工标注核对牌序、来源、横置、加杠及遮挡，非空数不能等同正确数。

## 第十四批恢复验证

本轮从 4aa4e96 继续，环境同上。仅运行 TASK-012 编号测试和只读探针。上方 TASK-010 和管理检查为第五批记录。

### 离线合成

```powershell
& ..\env\.venv\Scripts\python.exe -B -m unittest discover -s tests/TASK-012 -v
```

22/22 通过，含原 11 项和新增 11 项。合成整帧同时提供九个公共区域，两帧相同，九区各有一帧通过 010 稳定判断且识别非空。仅手牌包的九区均列缺失。额外验证指针中途切换、预期版本不符、重复字段和文件、非法区域、尺寸不符、区域外未置黑、清单不符、全黑或局部遮罩、纯色、变化及恢复。合成数据只在测试临时目录生成。

### 只读复现

```powershell
& ..\env\.venv\Scripts\python.exe -B -m src.vision.table.probe
& ..\env\.venv\Scripts\python.exe -B -m src.vision.table.probe --calibration-id <三路确认的批次编号>
```

命令第二行须先替换占位符。启动时读取一次 current.json，核对批次 manifest 及锁定版本。每次重新构造跟踪器、识别器，Observation 使用批次编号。仅公共区域参与帧差，缺失项不补合成坐标。

stable 为 010 精确稳定帧数。masked 为全黑帧数，uniform 包含全黑和其他纯色。partial 按至少 8×8 连续纯黑块筛查局部遮罩，小区域按最短边缩小。max_black_fraction 为最大纯黑面积比例。usable 仅统计稳定且非纯色、无上述遮罩的帧。该筛查可能误拒真实暗色图形或遗漏细窄遮挡。unmodeled 指缺少模型的已发布区域。命令行只做诊断，无模板时 recognized 为空值。

### 真实校准与独立留出

多次只读复查至 011 提交 f9575d7 后，探针仍返回 BLOCKED（no published Steam pack）。据 011 交接，本轮采集客户区 1864×1048，144 DPI，3 帧，审核输入 EOF，未发布。这些仅为上游采集信息。012 无 calibration_id，读取真实帧 0 张，river_0..3、meld_0..3 和 dora 九区均不可核验。没有独立留出对局，未统计真实识别、拒识、延迟或准确率。恢复依赖 011 经总控安排重新审核并发布同版共享包。

## 第十四批离线补充（基线 ba9151d）

仅运行上列 TASK-012 编号测试，26/26 通过。未读真实数据或重新采集。真实校准及独立留出仍 BLOCKED。

此前缺失区域已有 null 保护，但部分模型缺失时计数为零，近似背景也可能误判为空。现在 inspect_pack 的 diagnostics 覆盖全部九区。每区 latest 表示最后一帧状态，counts 记录各状态出现帧数，每帧只归一类。

| 状态 | 处理 |
|---|---|
| missing | 清单缺区，未知 |
| masked / partial / uniform | 全黑、局部黑块或纯色，探针拒绝 |
| pending | 010 未稳定，未知 |
| unmodeled / rejected | 无模型或识别拒绝，未知 |
| empty | 已确认匹配空背景的牌河或副露 |
| recognized | 识别到非空内容 |

顶层 recognized 只列已发布且有模型的区域，统计非 null 帧数（包括 empty），无适用区域时为 null。不可由计数推断末帧状态。识别器要求区域至少容纳一张牌、通过黑块检查，且零前景时与给定背景逐像素一致才可判空。探针对纯色仍保守拒绝。背景变化可能增加拒识，仍需实测。

新增四项合成边界覆盖混合可用区域、已知空到近似背景再到遮罩、撤掉副露模型后拒绝关联、过小或遮挡区域拒绝。混合包同时出现有效牌河、无模型牌河、拒识副露和未发布副露，各自独立诊断。
