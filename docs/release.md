# DeskRewind Studio 0.6.2 · Public preview

**[Download for Windows](https://github.com/QixDoNG/DeskRewind/releases/download/v0.6.2-preview/DeskRewind-Studio-0.6.2-windows.zip)** · [SHA-256](https://github.com/QixDoNG/DeskRewind/releases/download/v0.6.2-preview/DeskRewind-Studio-0.6.2-windows.zip.sha256) · [Source](https://github.com/QixDoNG/DeskRewind/releases/download/v0.6.2-preview/DeskRewind-v0.6.2-source.zip) · [中文说明](../README.zh-CN.md)

Windows 10 / 11 · .NET Framework 4.8 · English / 简体中文 · **Unsigned preview · 本版尚未签名**

[Code signing policy / 代码签名政策](../CODE_SIGNING.md) · [Privacy policy / 隐私说明](../PRIVACY.md)

## Switch chats seamlessly. Keep every task in sight.

When several Codex tasks are running, checking on one can interrupt another. The windows look alike, an idle conversation sometimes reloads, and the chat you return to has jumped back to an earlier message. Stay in one chat too long and you might miss a question that’s holding up the next task.

**DeskRewind keeps up to six local Codex chats open on Windows.** Switch between loaded chats without reloading their history, or stay where you are and glance at the pixel office to see what’s running, what needs your input and what’s done. You keep your existing Codex agent and settings.

![DeskRewind Studio in English with five numbered tabs, a project tree and a pixel office](studio-en.png)

- **Keep your place.** Up to six local chats stay open in numbered, color-coded tabs. Press **Ctrl + 1–6** to switch between loaded chats. Each keeps its own draft, selection and reading position. Studio can show a recent excerpt while it looks for your place in a long thread. Scroll and you take over.
- **Know which chat needs you.** The little pixel office groups desks by project. A question mark asks for your input. A shield means a review is under way. Click a Studio alert to return to the right desk. Hide the office if you need more room.
- **Finish the thought.** Enter starts a new line. **Ctrl + Enter** sends or steers the current task. **Ctrl + Shift + Enter** queues a follow-up. Drop files into the draft, choose the project and check the color of the effort dial before you send.

### New in 0.6.2 · One list, two destinations

A conversation you remember seeing in the official desktop app may be a ChatGPT chat rather than a local Codex thread. You can now find both in the same list.

Look below your folders in **Projects**, or select **Recent**. A **colored bar** opens a local chat. A **blue cloud ↗** opens that exact ChatGPT conversation in your default browser, leaving all six local desks alone. [See the sidebar](../docs/recents-en.png).

[Cloud titles are optional](../STUDIO.md#two-ways-to-pick-up-a-conversation). Link two of your own recent private chat URLs under **Cloud**. Studio reads only the latest list page cached by the Windows desktop app. The time shown belongs to that cache. Updates can lag and older chats can be missing. If the account or conversation checks fail, Studio hides cloud titles. Continue in a browser signed in to the same account. Cloud transcripts stay out of Studio.

## 切换对话，思路不断。专心一件，兼顾其余。

同时开着几条 Codex 对话，最怕两头惦记。切过去看一眼，几个窗口同名，搁久的对话还要重载。等折回来，又得从好几屏以前的旧话里找回刚才那一行。可若埋头做自己的事，那头兴许早已停下来，只等你一句答复。

**想切的时候，接得上。** DeskRewind 沿用你原有的 Codex 助手和设置，最多能让六条本机对话同时留在桌上。按 **Ctrl + 1** 到 **Ctrl + 6**，就能在已载入的对话间无缝切换。读到的那一行、选中的那几个字、刚写下的半句话，仍在原处。

**不切的时候，也看得见。** 正写到兴头上，余光一扫，小办公室里谁在忙、谁举着问号等你拿主意、谁已经交卷，心里便有了数。等手头这句话写完，再点那张桌子过去。

**0.6.2 把本机 Codex 和云端 ChatGPT 的对话排进了[同一张目录](../docs/recents.png)。** 「项目」下方和「最近」里，一枚彩签，回到本机工位。一朵蓝云，循着编号，在浏览器里翻开原文。即便两篇同名，也各有归处。桌上的六份稿子，一份也不必收。

云端目录可按需开启。点左下角「云端」，用同一账号下两条近期私人对话的地址关联，无须创建分享链接。这里只读官方 Windows 桌面端已缓存的最近一页，左下角标着缓存时间。新对话偶有迟到，旧对话也可能翻出了这一页。账号或编号核对不上，标题会暂时隐去。续聊时，请在浏览器里登录同一账号。

从 0.5.0 升级的朋友，还可以试试把几份文件一道拖进草稿，选好项目，再从容落笔。**回车换行，Ctrl + Enter 发送或随时补充，Ctrl + Shift + Enter 排队。**

## Before you start · 下载与升级

Install Codex and sign in on Windows. Let active tasks finish, check the queue and copy important drafts before quitting the old version. Extract the entire Windows ZIP into a new folder and run **DeskRewind-Studio.exe**. First loads and manual refreshes can take time. Avoid sending to the same conversation from two clients at once.

请先在 Windows 安装 Codex 并登录。升级前等任务收尾，检查队列，另存重要草稿，再退出旧版。下载 **DeskRewind-Studio-0.6.2-windows.zip**，核对下方校验值，完整解压到新文件夹，双击 **DeskRewind-Studio.exe**。左上角「中 / EN」可切换语言。首次打开或手动刷新仍需等候。请避免在两个客户端同时向同一条对话发送消息。

**SHA-256 · Windows ZIP**

```text
cf46d36f9df23f1e080e5b2d331e10df9789093580d33da7e0e8b4c1e699d5a5  DeskRewind-Studio-0.6.2-windows.zip
```

Thanks to the [people and projects that inspired this work](../THANKS.md), including GPT Vault and the [Brotli contributors](../third_party/Brotli/README.md). [Tell me where a switch still breaks your flow](https://github.com/QixDoNG/DeskRewind/issues). I’d love to work with you on the next version.

多谢前人替我们掌灯。你的桌上想必另有一番天地。若有哪一步绊住了思路，欢迎写几句告诉我。也盼与你一同动手，把这张桌子再拾掇得称心些。请隐去私人对话与账号资料。

[English guide](../STUDIO.md#english-guide) · [使用指南](../STUDIO.md) · [Changes since 0.5.0](https://github.com/QixDoNG/DeskRewind/compare/v0.5.0-preview...v0.6.2-preview)

DeskRewind is an independent community project unaffiliated with OpenAI.

## Check the download in PowerShell · 在下载目录核对文件

```powershell
(Get-FileHash -Algorithm SHA256 -LiteralPath .\DeskRewind-Studio-0.6.2-windows.zip).Hash
Get-Content -LiteralPath .\DeskRewind-Studio-0.6.2-windows.zip.sha256
```

Compare the first command’s output with the 64 characters above. Letter case doesn’t matter. If they differ, don’t launch the program.

第一行命令算出的校验值应当与上文的 64 位字符一致，大小写不影响结果。若有出入，请勿运行。

[English guide](../STUDIO.md#english-guide) · [使用指南](../STUDIO.md) · [Previous release / 上一版](https://github.com/QixDoNG/DeskRewind/releases/tag/v0.5.0-preview)
