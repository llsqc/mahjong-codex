# 参与贡献

## 提供反馈

若仓库已开放 Issues，可用[错误报告](.github/ISSUE_TEMPLATE/bug_report.md)或[功能建议](.github/ISSUE_TEMPLATE/feature_request.md)整理信息。写清所用提交、期望结果和最短复现步骤，尽量使用合成例子。

不要公开凭据、令牌、账号、个人路径、真实牌谱、原始日志或用过的程序目录。截图请只用合成内容，并检查画面和元数据。涉及漏洞或隐私泄露时，请勿在公开讨论中披露利用细节或敏感信息。

## 修改前后

1. 先看[项目范围](README.md)、[仓库规则](AGENTS.md)和[工作流](docs/05-workflow.md)。一次围绕一个问题，说明动机和影响范围，先协调接口或跨模块变更。
2. 新生产代码默认使用 C# / .NET 10，桌面采用 WPF。构建请参考[构建说明](migration/package/Build.md)。用合成数据和模拟服务做相关的定向检查，记录命令、结果与未测项。
3. 核对差异和 `git diff --check`。文档改动检查文件名大小写、链接、图片和实际控件。勿提交构建产物、缓存、外部客户端、权重或未获许可的材料。
4. 按[变更说明模板](.github/PULL_REQUEST_TEMPLATE.md)整理验证证据和回退方法。若改变数据流或依赖，请同步核对[隐私说明](PRIVACY.md)和[第三方声明](THIRD_PARTY_NOTICES.md)。
