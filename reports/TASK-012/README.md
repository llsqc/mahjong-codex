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
