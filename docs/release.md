# DeskRewind Studio 0.4.14 · Public preview

**Switch chats without losing your train of thought.** Keep several local Codex chats open, check another task and resume your draft. Try it by switching between two loaded tabs before you send anything.

**切换对话，思路不断。** 在一个工作台里打开几条本机 Codex 对话。去看另一项任务，回来接着读、接着写。第一次打开长对话仍需读取。

## Inside the workspace / 工作台亮点

- **Write first, send when ready / 回车换行，写完再发** · Enter adds a line, Ctrl + Enter sends and Ctrl + Shift + Enter queues a follow-up while a task runs. 直接在输入框里分段写完整个问题，无需先去记事本打草稿。按 Enter 换行，Ctrl + Enter 发送，任务进行中可按 Ctrl + Shift + Enter 排队。
- **’90s desktop / 九十年代桌面** · Beveled buttons, colored tabs and pixel icons. 立体按钮、彩色标签和像素图标。
- **Compact sidebar / 紧凑左栏** · Preview five chats per project, expand the rest or search by title. 每个项目先看五条，按需展开，按标题搜索。
- **Optional pixel office / 可收起的像素办公室** · Desks sit together by project. Spot a busy worker, a question sign or a green check, then click to return. 同项目的工位并排，动画、问号牌和绿勾提醒你谁在工作、谁需要回应、谁已完成。点工位返回对话，收起后仍能用编号标签切换。
- **Reasoning effort dial / 思考强度旋钮** · The dial, indicator and Send button share a color. 调档后旋钮、指示灯和发送键同步变色，极致及以上有额度提醒。

## Windows download / Windows 下载

| Asset / 文件 | Who needs it / 用途 |
| --- | --- |
| `DeskRewind-Studio-0.4.14-windows.zip` | Ready to run. Most users need only this ZIP. 普通用户下载这个免安装包。 |
| `DeskRewind-Studio-0.4.14-windows.zip.sha256` | Check the ZIP before extracting. 解压前核对文件。 |
| `DeskRewind-v0.4.14-source.zip` | Source snapshot for developers. 开发者源码。 |

Use Windows 10 or 11 with .NET Framework 4.8 and a local Codex sign-in. **The interface is in Chinese.** Extract everything. Read **START-HERE.txt** and open **DeskRewind-Studio.exe**. You do not need the original window strip.

需要 Windows 10 或 11、.NET Framework 4.8 和已登录的本机 Codex。完整解压，先看 **START-HERE.txt**，再双击 **DeskRewind-Studio.exe**。更新前请保存旧版的重要草稿，并确认任务和队列处理完毕。

## Verify / 校验

Open PowerShell in the download directory. Compare the first result with the 64-character hash in the second. 下载后在文件所在目录打开 PowerShell，核对两行的 64 位校验值。

```powershell
(Get-FileHash -Algorithm SHA256 -LiteralPath .\DeskRewind-Studio-0.4.14-windows.zip).Hash
Get-Content -LiteralPath .\DeskRewind-Studio-0.4.14-windows.zip.sha256
```

The executable is unsigned. A matching checksum detects file changes, but cannot establish who published it. If the origin or hash is uncertain, stop and review the source.

程序未签名。校验值能帮你检查文件是否一致，不能证明发布者身份。来源不明或校验不符时请先不要运行。

## Scope / 使用范围

- Up to six open tabs with their own drafts, optional pixel desks, pending-request routing and manual project notes. 最多六个工位，支持独立草稿、像素办公室、提醒回到原对话和手动记录项目进度。
- First loads and manual refreshes can take time. Drafts and queues are in memory only. 首次打开与手动刷新可能需要等待。草稿和队列只在本次运行中保留。
- A prompt can consume quota, run commands and change files. Keep one writer per conversation. 发送会使用本机 Codex 的额度与权限，请避免两个客户端同时向同一条对话发送。
- Desktop-only tools, ordinary ChatGPT history and system notifications have limitations. 部分官方桌面工具可能不可用。普通 ChatGPT 历史和官方系统通知不由 Studio 接管。

## 致谢与邀请 · Thanks and an invitation

感谢所有把作品、经验和问题分享出来的前辈。你们让我们更懂得，切回对话的那一刻，能接着写完刚才那句话有多重要。感谢 Codex 团队和社区，特别感谢 Radek Adamec 分享 AppSwitcherBar 的窗口激活代码。免安装包里的 **THANKS.md** 记录了给我们灵感的项目和社区反馈。

我希望有更多人来提意见，也来一起做 DeskRewind。欢迎在 **Issues → New issue** 告诉我哪次切换打断了思路，或一起测试、画工位、翻译和改进代码。请用虚构例子，省去私人信息。

Thank you to everyone who shared tools, ideas and reports that helped us understand why it matters to come back and finish a thought. Thanks to the Codex team and community, and especially to Radek Adamec for sharing AppSwitcherBar’s window activation code. **THANKS.md** in the Windows ZIP credits the projects and community reports that inspired us.

I’d love to hear your ideas and build DeskRewind with you. Tell me about a switch that broke your concentration in **Issues → New issue**, or join us in testing, drawing pixel desks, translating and coding. Please keep examples fictional and leave out private details.

Independent community project. DeskRewind is unaffiliated with OpenAI. / 独立社区项目，与 OpenAI 无隶属关系。
