# TASK-010 交接

- REVIEW，dev/task-010，D:\tools\MahjongCopilot\MahjongCodex\.worktrees\regions，基线 234b56d。
- src/vision/regions/__init__.py 提供 SteamRegions、Anchor、Region、Scan 及角标定位器。按物理像素边缘缩放，锚点优先，分区独立稳定，周期全检，失效后重建。只读采集 Frame，未更改共享接口。
- 同批提交 tests/TASK-010/test_regions.py、reports/TASK-010/README.md、任务卡及本交接。无其他待提交内容或依赖请求。
- Windows 11、Python 3.13.3、NumPy 2.3.2。运行 & ..\env\.venv\Scripts\python.exe -m unittest discover -s tests/TASK-010 -v 通过 9 项。005 离线源 3 项、007 领域 18 项均通过。详见[报告](../../reports/TASK-010/README.md)。
- 仅离线合成验证，未截屏、操作游戏或请求云端。真实 Steam 校准需授权样本和定位器，网页暂缓。勿把测试角标与布局作为产品默认值。
- 下次在上述目录先运行 git status -sb。总控评审后向 011–013 说明换源、版本更新和 pending 清空规则，后续接入真实标定。无共享文件修改。
