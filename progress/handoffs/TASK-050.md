# TASK-050 交接

- REVIEW，dev/task-050，工作树 D:\tools\MahjongCopilot\MahjongCodex\.worktrees\manual，基线 12aeef4。
- src.manual.main(argv) 返回退出码，模块入口支持无参数循环、--help、--demo 及 --hand、--draw、--format。默认东风战。仅在门清无杠未立直场景比较普通舍牌，保留赤五身份，展示本地向听与未见进张上限。
- 变更为 src/manual/__init__.py、src/manual/__main__.py、tests/TASK-050/test_manual.py、reports/TASK-050/README.md、本卡和本交接。无额外待提交文件或公共接口请求。
- Windows 11、Python 3.13.3。python -m unittest discover -s tests/TASK-050 -v 共 9 项通过。合成输入、UTF-8 子进程和手动参数复现见[报告](../../reports/TASK-050/README.md)。
- 无阻塞。未测实局、视觉、捕获、云端、净机和打包。和牌形不建议拆牌，赛制不参与纯牌效排序。
- 下次在上述工作树先运行 git status -sb。总控审核后合入，结合 TASK-051 重建体验包并验证 --demo 与 --self-test。本分支未合并、未推送。
