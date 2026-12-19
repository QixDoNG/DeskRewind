# DeskRewind Studio 0.4.14 · Public preview

[下载与校验 / Downloads](https://github.com/QixDoNG/DeskRewind/releases/tag/v0.4.14-preview) · [中文首页](../README.zh-CN.md) · [English](../README.md)

## 写在初版

在我的电脑上，曾经同时开着五扇窗口，底下一字排开，五扇都叫 ChatGPT。找一扇窗，颇有几分猜灯谜的意思。猜对了，等对话慢悠悠地载入，原先想说的话又忘了。

DeskRewind 就是从这件小事做起的。如今，六条 Codex 对话可以同坐一桌。哪一条在等你答复，哪一条大功告成，瞥一眼像素办公室便心中有数。回到已经载入的对话，读到的那一行、写了一半的那句话，都在老地方。

这张桌子有些九十年代的旧趣味，也有几处我自己的偏爱。

- **留几分清静。** 左栏按项目归拢对话，每组先列五条。办公室随时可以收起，标签和快捷键照用。
- **留几分从容。** 写长问题时，回车换行，写妥了再按 **Ctrl + Enter**。眼下的任务还没结束，下一件事可以按 **Ctrl + Shift + Enter** 排队。
- **给容易忘的事留个记号。** 思考强度旋钮一转，发送键便跟着变色。选到「极致」或更高档位，还会亮起额度提醒。

### 第一次使用

准备好 Windows 10 或 11、.NET Framework 4.8，并在本机安装 Codex、登录账号。到发行页的 **Assets** 下载下表第一项，核对来源和校验值后完整解压，双击 `DeskRewind-Studio.exe` 即可。程序为中文界面，尚未签名。英文首页的配图取自专为演示制作的英文版本。

第一次读入对话或手动刷新仍需一些时间。退出前请另存重要草稿，检查队列里的消息。升级时，等旧版任务结束后再退出，把新版解压到另一个目录。

Studio 沿用本机 Codex 的权限和额度，发送消息可能执行命令、修改文件。请避免用两个客户端同时向同一条对话发送消息。普通 ChatGPT 历史和官方系统通知仍由原客户端管理，部分浏览器及桌面工具也可能无法使用。

### 谢谢，也请多指教

从一排认不清的窗口，到今天这间像素办公室，承蒙许多前辈引路。感谢 Codex 团队和社区，特别感谢 Radek Adamec 分享 AppSwitcherBar 的窗口激活代码。想请你翻一翻[致谢](../THANKS.md)，也去看看他们的作品。

倘若你也曾在切换对话时丢了半句话，欢迎[讲给我听](https://github.com/QixDoNG/DeskRewind/issues/new/choose)。隐去私人的内容就好。也盼与你一同改代码、写说明，或是给小人们添几样新家当。

---

## Windows download / 下载清单

| File / 文件 | Contents / 用途 |
| --- | --- |
| `DeskRewind-Studio-0.4.14-windows.zip` | Portable app · 免安装包，日常使用下载这一项 |
| `DeskRewind-Studio-0.4.14-windows.zip.sha256` | SHA-256 checksum · 核对下载文件 |
| `DeskRewind-v0.4.14-source.zip` | Source snapshot · 发布时的源码 |

在下载目录打开 PowerShell，运行以下两条命令，核对输出的两串 64 位十六进制数。校验值相同只能说明文件一致。来源存疑或校验不符时，请勿运行。

Compare the two SHA-256 values in PowerShell before extracting the ZIP. A match checks file integrity. It cannot identify the publisher. If the source or the hash is uncertain, stop and review the code.

```powershell
(Get-FileHash -Algorithm SHA256 -LiteralPath .\DeskRewind-Studio-0.4.14-windows.zip).Hash
Get-Content -LiteralPath .\DeskRewind-Studio-0.4.14-windows.zip.sha256
```

## Inside the workspace

**Switch chats without losing your train of thought.** Keep up to six local Codex chats open on Windows, check another task and resume your draft.

- **Write first, send when ready.** Enter adds a line, Ctrl + Enter sends and Ctrl + Shift + Enter queues a follow-up while a task runs.
- **’90s desktop.** Beveled buttons, colored tabs and pixel icons.
- **Compact sidebar.** Preview five chats per project, expand the rest or search by title.
- **Optional pixel office.** Desks sit together by project. Spot a busy worker, a question sign or a green check, then click to return.
- **Reasoning effort dial.** The dial, indicator and Send button share a color.

Use Windows 10 or 11 with .NET Framework 4.8 and a local Codex sign-in. **The interface is in Chinese.** Extract everything. Read **START-HERE.txt** and open **DeskRewind-Studio.exe**. You do not need the original window strip. This preview is unsigned. Images on the English homepage come from an English demo build.

First loads and manual refreshes can take time. Drafts and queues are in memory only. Save important drafts before quitting. A prompt can consume quota, run commands and change files. Keep one writer per conversation. Desktop-only tools, ordinary ChatGPT history and system notifications have limitations.

## Thanks and an invitation

Thank you to everyone who shared tools, ideas and reports that helped us understand why it matters to come back and finish a thought. Thanks to the Codex team and community, and especially to Radek Adamec for sharing AppSwitcherBar’s window activation code. **THANKS.md** in the Windows ZIP credits the projects and community reports that inspired us.

I’d love to hear your ideas and build DeskRewind with you. Tell me about a switch that broke your concentration in **Issues → New issue**, or join us in testing, drawing pixel desks, translating and coding. Please keep examples fictional and leave out private details.

Independent community project. DeskRewind is unaffiliated with OpenAI. / DeskRewind 是独立社区项目，与 OpenAI 无隶属关系。
