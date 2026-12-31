# TASK-057 离线验证

在 practice 工作树 dev/task-057，基线 85a4683，Windows 11 26100、CPython 3.13.3。只读使用 env 虚拟环境，未安装依赖。只用标准库、基线项目模块和合成牌局。没有服务调用。

## 复现

在 practice 根目录用 PowerShell 执行。测试在本卡测试目录内新建临时目录，结束自动回收。

```powershell
$py = '..\env\.venv\Scripts\python.exe'
& $py -B -m unittest discover -s tests/TASK-057 -v
& $py -B -m unittest discover -s tests/TASK-050 -v
& $py -B -m src.manual --help
& $py -B -m src.manual --hand 12340m123p123s77z --draw 1z --rivers '-/1z 6m@2/-/-' --melds '2:pon:1:6m:66m' --riichi '1,0,?' --dora 3m
& $py -B scripts/manage.py check
git diff --check
git diff --cached --check
```

## 预期和实测

- 057 通过 8/8。上述样例手中及指示牌各一张 3m，对家碰 6m，牌河被鸣项不再扣减。实际建议摸切 1z，0 向听，3m×2、6m×1。对下家为现物，对家中，上家未知。其他合法舍牌逐行显示向听、进张种数和张数、三家危险度。
- 点数、场次、本场、供托、庄家按座位输入并校验。赤五保留动作身份，按普通五计算库存。覆盖吃碰及三类杠、错误来源与赤牌不匹配、已知牌超过四张、明副露立直冲突。错误返回 2，不生成存档。
- 中文含空格路径在交互和参数两种入口均往返一致。没有显式路径时不访问存档。新建拒绝覆盖，读取拒绝非法 UTF-8、损坏 JSON、重复键、错误类型、额外路径参数、无效牌码和超过 16 KiB 的文件。
- 050 初测 8/9，test_same_round_and_retry 预期 3 次输入错误，实际 2 次。原因是新菜单占用数字 3。改为 A 补充与保存、L 重载后通过 9/9，含无参多轮、帮助、样例、UTF-8 管道、和牌形停止建议。

## 限制

自己须门清、无杠、未立直。按向听和未见上限排序，不用点数推算终局策略。历史不完整，危险度为快照启发式估计，无该家证据显示未知。被鸣牌若保留在牌河必须显式标记。存档为本地 manual-v1 参数白名单，读取时重新构造 State。未测实际网络映射盘、重解析点或磁盘写入中断。未运行游戏、视觉、捕获、窗口、悬浮窗、云端或打包验证。合并后由总控重建 EXE。

## 总控集成验证

合并状态重建 Windows x64 目录包，051 的 8 项测试通过。[62 个文件的 SHA-256](integrated.sha256)。本机解压到含中文空格的路径后运行自检。通过 A 输入半庄及 EXTRA 示例，保存至新文件，再以 L 和 --load 重载，三次输出一致。1z 摸切听牌，未见上限 3 张，下家现物、对家中、上家未知。MahjongCodexPreview-B10.zip 的 SHA-256 为 c4cac691ff858711a178a7fe2793b99ed18f01dded2c733eb4369c1777ae9c7b。未做净机或实机验证。
