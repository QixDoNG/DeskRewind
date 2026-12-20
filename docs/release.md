# DeskRewind Studio 0.5.0 · Public preview

[Windows ZIP](https://github.com/QixDoNG/DeskRewind/releases/download/v0.5.0-preview/DeskRewind-Studio-0.5.0-windows.zip) · [SHA-256](https://github.com/QixDoNG/DeskRewind/releases/download/v0.5.0-preview/DeskRewind-Studio-0.5.0-windows.zip.sha256) · [All assets / 发行附件](https://github.com/QixDoNG/DeskRewind/releases/tag/v0.5.0-preview) · [中文首页](../README.zh-CN.md) · [English](../README.md)

**Unsigned preview · 本版尚未签名** — [Code signing policy / 代码签名政策](../CODE_SIGNING.md) · [Privacy policy / 隐私说明](../PRIVACY.md)

## Switch languages without losing your place

DeskRewind Studio now speaks English and Simplified Chinese. Pick **中 / EN** in the upper left. Switch halfway through a sentence or while Codex is working. Your draft, reading position and queued messages stay with the chat.

The English interface gives you three ways to send a message. **Send** starts a task. When Codex is already working, the same button becomes **Steer** so you can change course. **Queue** saves a follow-up for after the task succeeds. Press **Enter** for a new line, **Ctrl + Enter** to send or steer, and **Ctrl + Shift + Enter** to queue.

The first launch follows your Windows display language. Chinese systems open in Simplified Chinese and all others in English. Studio remembers your choice. It leaves your conversations and Codex settings alone.

**Get started** · On Windows 10 or 11 with .NET Framework 4.8 and a signed-in Codex installation, download **DeskRewind-Studio-0.5.0-windows.zip** from Assets. Check the SHA-256 below, extract the entire ZIP and open **DeskRewind-Studio.exe**. This preview is unsigned. Before upgrading, let work finish, check the queue and save important drafts. Unsent messages are held in memory until you quit.

## 换一种语言，接着写下去

一句话写到半截，忽然想起隔壁那幅画。切过去看一眼，回来时，光标还守在原处。这回，连整张工作台换了语言，那半句话也依旧等着你。

点左上角的 **中 / EN**，简体中文、英文，随时可换。头一回打开，工作台随 Windows 的显示语言而定，往后便记得你的偏好。旧对话、项目名和手记都保留原文。

英文界面里，**Send** 是起笔。任务进行中，它会变成 **Steer**，方便你临时补一句，改个方向。若是下一件事，交给 **Queue** 排队，等眼下这件事顺利收尾，再接着做。

**升级前**，请先等手头的任务做完，看看队列，另存重要草稿，再退出旧版。到下方 Assets 里下载文件名以 **-windows.zip** 结尾的免安装包，核对校验值，完整解压到新文件夹。双击 **DeskRewind-Studio.exe** 即可。本版尚未签名。

### SHA-256 · Windows ZIP

```text
72b2f0a04577a7625007394cc9ea769ef93444193ba484cd56375127d5645cbb  DeskRewind-Studio-0.5.0-windows.zip
```

Thank you to the [people and projects that inspired DeskRewind](https://github.com/QixDoNG/DeskRewind/blob/v0.5.0-preview/THANKS.md). If a label feels awkward or switching chats breaks your flow, [tell me what happened](https://github.com/QixDoNG/DeskRewind/issues). I’d love to work with you on the next version.

谢谢前人留下的好点子，也谢谢每一位愿意试用的朋友。哪里读着拗口，哪一步用着别扭，都欢迎来聊聊。一字之改、一笔之添，亦盼与你一同琢磨。

DeskRewind is an independent community project unaffiliated with OpenAI.

## Check the download in PowerShell · 在下载目录核对文件

```powershell
(Get-FileHash -Algorithm SHA256 -LiteralPath .\DeskRewind-Studio-0.5.0-windows.zip).Hash
Get-Content -LiteralPath .\DeskRewind-Studio-0.5.0-windows.zip.sha256
```

Compare the first command’s output with the 64 characters above. Letter case doesn’t matter. If they differ, don’t launch the program.

第一行命令算出的校验值应当与上文的 64 位字符一致，大小写不影响结果。若有出入，请勿运行。

[English guide](../STUDIO.md#english-guide) · [使用指南](../STUDIO.md) · [Previous release / 上一版](https://github.com/QixDoNG/DeskRewind/releases/tag/v0.4.14-preview)
