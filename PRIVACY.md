# DeskRewind Studio privacy policy

[简体中文](#隐私说明) · [Data and security details](SECURITY.md) · [Code signing policy](CODE_SIGNING.md)

This policy covers the Windows desktop client. DeskRewind has no project-operated chat server or analytics service. Studio does not send telemetry to the maintainer.

## What stays on this PC

Studio reads conversation history, local project information, account status and usage limits through the installed Codex runtime and local files. It keeps drafts and queued messages in memory. View preferences, reading positions, project notes and gallery entries use Windows user protection. The language preference and compatibility reports are plain text. Other programs running as the same Windows user may be able to access local data.

Pasting an image creates a temporary PNG. Normal cleanup removes temporary copies, but a crash can leave them behind. An exported journal is an unencrypted HTML file with embedded previews. A folder you choose may sync through your own cloud provider. See [storage locations and cleanup details](SECURITY.md).

## When data leaves the device

- **Codex.** The installed runtime handles sign-in, account and usage requests, conversations and model calls. The runtime may start configured integrations when Studio connects. Sending a message, including one sent automatically from your queue, can transmit its text, attachments and relevant work context to your configured services. Queued messages can run while you view another tab. The agent can use tools or access files and the network within its permissions. Consult the [OpenAI privacy policy](https://openai.com/policies/privacy-policy/) and the terms of any connected providers.
- **Optional compatibility checks.** If you start a check or enable the scheduled task, Studio requests public release information and schemas from OpenAI and GitHub. The requests can reveal your IP address and the version being checked. Studio does not include chat text, account details, project names or local paths in these requests.
- **Links and integrations.** Opening Dot or using a browser integration can send requests to the selected service under its own privacy policy. GitHub hosts the repository and downloads. See the [GitHub privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).
- **Code signing.** The proposed SignPath process concerns release builds. It does not require users to submit their chats or files to SignPath. See the [signing policy](CODE_SIGNING.md) and [SignPath privacy policy](https://signpath.io/privacy-policy).

Closing Studio discards unsent drafts and queues. Deleting local preferences does not delete history kept by Codex. Keep account details, private paths, keys, screenshots of personal data and real conversations out of public bug reports.

## 隐私说明

DeskRewind 不运营聊天服务器，也不向维护者发送使用统计。工作台通过本机安装的 Codex 和本地文件读取对话、项目与额度。草稿和队列留在内存里，退出时清空。阅读位置、项目笔记、成就墙等由 Windows 当前用户的加密机制保护，语言偏好和兼容性报告以明文保存。

粘贴图片会产生临时副本，程序异常退出时可能有残留。导出的手记是带预览图的明文网页。若保存到同步目录，文件也可能由你选用的云服务上传。清除工作台的本地偏好不会删除 Codex 保存的对话。

连接 Codex 时，已配置的集成服务可能随之启动。登录、查询额度、发送消息以及队列自动发送，都可能通过 Codex 连接相应服务。消息、附件和相关工作内容的处理取决于你选择的服务和工具权限。切到另一条对话后，队列仍可能执行。打开 Dot 或使用浏览器工具时，相应网站也会收到请求。

只有手动检查兼容性或启用计划任务后，工作台才会查询 OpenAI 与 GitHub 的公开更新资料。服务端可能看到 IP 地址和所查版本，检查请求不附带对话、账户资料、项目名或本地路径。拟议的签名流程只针对发行程序，无须用户向 SignPath 提交对话或文件。

各服务的隐私政策见上方链接。[数据与安全说明](SECURITY.md)列有存放和清理细节。公开反馈时，请隐去账户、真实路径、密钥、私人对话和截图中的个人资料。
