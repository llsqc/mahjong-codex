# TASK-505 · REVIEW 交接

- desktop505，dev/task-505，基线 40c5b53，实现 98a5f0079a4717ea6734f2854d7dd9cb0ce51e28。按第34批授权只改 ComparisonCopy 与 HomeModel 的展示文案、Desktop.Tests 内对应断言、本卡探针及文档。无接口、功能、策略、词库、依赖变化。
- 18项终稿、条件、理由、实测与复跑见 reports/TASK-505/README.md。Release 211 单例由基线失败改为1/1通过，旧504定向81/81，505离屏23/23、含窗31/31。只用合成输入。未验联合包、正式宿主及完整视觉，等二级和 visual、qa 独立复核。
- 本树 scratch/home、scratch/packages 为隔离环境，scratch/m1、scratch/copy 为探针及证据。另保留 scratch/*.txt、dotnet/src/{Desktop,Domain,Parity,Strategy,Tiles}/{bin,obj} 及 dotnet/tests/Desktop.Tests/{bin,obj}。本次合计约83.6 MiB，无清理。原 M1-2 与回退包未触及，双版本核对归上级。
- 已停在 REVIEW，未合并或推送。

## 第33项 QA 退回修订 R1

原候选 dce1f4b 的未立直说明指定了未核实的解除时间。改为临时振听解除前所有待牌都不能荣和，已立直与未知保持原文。过牌、同牌碰均按全文断言。见 reports/TASK-505/README.md 末节，scratch/copy-r1/text.txt 离屏 23/23。原图与输出保留，仅作旧版记录。未开窗，待二级窗口复验和独立审核。
