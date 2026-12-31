# 第九批离线体验版接口

050 提供 src.manual.main(argv: list[str]) -> int 及 python -m src.manual。无参数交互，--demo 非交互打印一个中文样例后返回 0，--help 展示输入方法。只使用本地算法，不自动启动服务或读取真实配置。

051 提供 Windows 控制台入口。--self-test 独立运行已验收算法，报告手动输入和配置模块是否包含。其余参数原样传给 src.manual.main，缺模块时明确提示预打包状态且非零退出。构建时按源码存在情况包含 src.manual 与 src.settings，不以同批其他工作树作为输入。合并后总控用相同脚本重建并验证 --demo 和 --self-test。

052 提供 src.settings.load(path: pathlib.Path) -> Settings 与 save(path: pathlib.Path, settings: Settings) -> None。以显式路径隔离配置，缺文件只返回默认值。配置不激活未实现的模式、风格或服务。028 负责后续正式接线。

053 和 054 只基于已合入模块，分别交付评估基线和连续稳定性证据。所有任务禁止视觉、捕获和窗口验证，不调用真实推理服务。预打包不含模型、凭据或真实牌局。029 和 030 继续负责正式便携包、许可及净机验收。
