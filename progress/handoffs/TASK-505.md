# TASK-505 · REVIEW 交接

- desktop505，dev/task-505，基线 40c5b53，实现 98a5f0079a4717ea6734f2854d7dd9cb0ce51e28。按第34批授权只改 ComparisonCopy 与 HomeModel 的展示文案、Desktop.Tests 内对应断言、本卡探针及文档。无接口、功能、策略、词库、依赖变化。
- 18项终稿、条件、理由、实测与复跑见 reports/TASK-505/README.md。Release 211 单例由基线失败改为1/1通过，旧504定向81/81，505离屏23/23、含窗31/31。只用合成输入。未验联合包、正式宿主及完整视觉，等二级和 visual、qa 独立复核。
- 本树 scratch/home、scratch/packages 为隔离环境，scratch/m1、scratch/copy 为探针及证据。另保留 scratch/*.txt、dotnet/src/{Desktop,Domain,Parity,Strategy,Tiles}/{bin,obj} 及 dotnet/tests/Desktop.Tests/{bin,obj}。本次合计约83.6 MiB，无清理。原 M1-2 与回退包未触及，双版本核对归上级。
- 已停在 REVIEW，未合并或推送。

## desktop 二级复验

开发 SHA dce1f4b79317c900d4c1b92678fff7f29d9f7e64，audit 9 路径，已核 reports/TASK-505/README.md 22–39 全18行及展示代码。基线 40c5b53，生产只改 ComparisonCopy 和 HomeModel。Desktop.Tests 中 211 的示例确实指定试打，核对打点隐藏与精确顺位。未改策略和数据。

本线 scratch/review505 用 git archive 导出开发提交的相关项目，按报告离线 Release 复跑。211 指定单例 1/1，504 离屏 81/81，505 离屏 23/23、持锁合成窗 31/31（含离屏）。见 211.txt、m1.txt、off.txt、window.txt、scratch/copy/{ready,call,ron,narrow}.png。人工核对 1120 碰牌和 580 窄窗 125% 内容布局，实际 175% DPI，顺位与点数同排。额外 tests/Probe/Compare.csproj 合成展示检查对照 scratch/final505/base.txt 与 scratch/review505/extra.txt，8 组持点、6 组动作。本人同分待定，缺分未知，上方并列按最近更高分计算，首位无差距。立直和默听同牌互换仅说明另一选择，放弃荣和先讲临时振听。额外样本为展示分支注入，不作合法牌理验证。

待一级协调同包复验，未验最终宿主、完整视觉、物理输入及真实环境。保持 REVIEW，未 accept、未合入。

## 第33项 QA 退回修订 R1

原候选 dce1f4b 的未立直说明指定了未核实的解除时间。改为临时振听解除前所有待牌都不能荣和，已立直与未知保持原文。过牌、同牌碰均按全文断言。见 reports/TASK-505/README.md 末节，scratch/copy-r1/text.txt 离屏 23/23。原图与输出保留，仅作旧版记录。未开窗，待二级窗口复验和独立审核。

## desktop R1 独立复验

当前 REVIEW 改为 5a0fb8f2bfce54a584871899a54b6999828cbdbb。旧 SHA 退回决定 e51c01d 保留。生产仅 ComparisonCopy 未立直说明一行变更。按报告命令在本线 scratch/review505r1 独立导出 R1，Release 零警告错误，off.txt 离屏 23/23，window.txt 互斥含窗 31/31。与旧 window.txt 逐行对比，只有 33 过与 33-pon 同牌碰两行变化，均说明临时振听解除前所有待牌不能荣和，已立直与未知不变。人工查看 scratch/copy/ron.png，760×720、175% 正文完整。待新包重验与跨线复核，未合入。

## 第34批本线最终验收 · DONE

开发 5a0fb8f2bfce54a584871899a54b6999828cbdbb，配对 TASK-416 1f1287230d2638aea6fc4b419a0ec1303a4354b2。核对 desktop、visual、qa 三份第三版 PASS 与包 SHA256 CCE68E8FD96D6E8BC6FBA0C0BD5E802AB5A3FC502BA84FDB5E73CEA734E5162A。管理 audit 和 accept 通过，仅合入 TASK-505。交接新增冲突已核实本线包含开发全文和二级追加段，保留双方记录、委托、旧版退回与复验结果。

暂存候选树 d4608ba7eedd836708e2f0742a0db2de526e9a38 的 dotnet、tests、reports 与开发 SHA 无差异。git archive 至本线 scratch/merge505，按 reports/TASK-505/README.md 用离线源 Release 复跑。211 指定单例 1/1、504 离屏 81/81、505 离屏 23/23、含窗 31/31（含前 23 项），窗口输出与第三版逐行相同。该目录 211.txt、m1.txt、off.txt、window.txt 及 scratch/copy/*.png 保留。仅合成复验，实际练习房选项、物理输入与真实环境未测。未推送、发布或清理，desktop 本批停派。
