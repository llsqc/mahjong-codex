# TASK-010 Steam 离线分区与帧差

## 复现

在 regions 工作树运行，Windows 11 10.0.26100 x64，Python 3.13.3，NumPy 2.3.2。只读使用 env 工作树解释器，无新增依赖。

```powershell
$py = '..\env\.venv\Scripts\python.exe'
& $py -m unittest discover -s tests/TASK-010 -v
& $py -m unittest discover -s tests/TASK-005 -p test_source.py -v
& $py -m unittest discover -s tests/TASK-007
python scripts/manage.py check
git diff --check
git diff --cached --check
```

## 实测结果

本任务 9/9，005 离线源 3/3，007 领域 18/18 通过。输入为内存生成的 BGR 色块桌面，带窗口外框、客户区留白和两角标记。通过 ReplaySource 读取，时钟固定，未连接游戏或云端。

| 预期 | 实际 |
|---|---|
| 按桌面锚点缩放，不重复乘 DPI | 96、120、144、192 DPI，160×90、257×123、320×180、240×135 均匹配手牌坐标与 14 个区域色值，覆盖负屏幕坐标和非等比缩放 |
| 失效时立即撤下结果 | 遮挡、最小化、黑帧、缺锚和 EOF 均返回空结果。前四种恢复后换版本并重新等待稳定 |
| 失序和错误几何不沿用缓存 | 回退序号和时间、无效帧后旧帧、非法像素和 DPI 被拒。跳帧、移动、DPI、锚点、尺寸变化及主动失效触发全检 |
| 单像素变化只刷新对应分区 | 复用缓冲区后旧快照不变。连续 8 帧按钮变化期间周期全检未发布按钮，连续稳定 3 帧后才刷新 |
| 增量和全量一致 | 50 帧改变按钮、时钟和区域外像素。每 7 帧全检的增量缓存与每帧全检逐字节一致，另对照原帧切片 |
| 配置安全与领域兼容 | 越界、重复角标、低置信度、缩放至空区域被拒。校验 Observation 未知值和字符串版本通过 |

## 下游使用

每个已选 Steam 帧源创建一个 SteamRegions(base, layout, locate)。base 是标定桌面宽高，layout 是名称到标定像素矩形的映射。locate 每帧返回帧内桌面 Anchor 或 None。默认最低定位置信度 0.9，连续 2 帧像素相同后可用，首帧及此后每 30 帧全检。只接收 src.capture.Frame，无领域 Frame 转换。

scan(frame) 的 reason 非空时清空下游结果。切换源必须新建实例并清空结果，calibration_id 仅在单实例内递增。换版本清空旧值，pending 撤下未稳定项，refresh 指出本次需识别的稳定区域。regions 含全部稳定区域的只读 BGR 快照和帧内、屏幕矩形。full 也需遵守 pending。鸣牌或状态异常时调用 invalidate()。定位置信度不能替代牌面识别置信度。

## 限制

corner_locator 仅用于两色实心角标，合成布局和颜色只在测试中提供。真实 Steam 锚点、布局、跨屏 DPI、压缩噪声、动画阈值、延迟及识别准确率未验证。精确帧差可能让持续闪烁区长期待定。局部遮挡依赖采集层标记，角标完整时不能独立判断所有遮挡。后续需授权脱敏样本校准定位器和布局。网页暂缓。
