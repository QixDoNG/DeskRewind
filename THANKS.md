# 致谢 · Acknowledgments

一枚书签若夹得恰到好处，翻开书时，满心想的便只有下文。

做 DeskRewind 之前，我很少去想，纸上不过举手之劳，挪到电脑上，竟有这么多讲究。顺着这个小小的心愿一路找去，才发现沿途早有人掌过灯。

## 那些替我们掌灯的人

我一直舍不得换掉自己用惯的 Codex。感谢 [OpenAI Codex](https://github.com/openai/codex) 团队和社区，有了 App Server，我得以保留熟悉的工作方式，放手去改那张朝夕相对的桌面。

起初，任务栏上并排五扇窗，扇扇都叫同一个名字。[TaskBarRenamer](https://github.com/kwaschny/TaskBarRenamer) 让我留心一个好名字能省多少事，[ThreadShelf](https://github.com/ReneeGA2020/ThreadShelf) 和 [WindowMux](https://github.com/scottjreece/WindowMux) 让我看见，颜色也能替人认路。[Codex 侧栏增强](https://github.com/QingLanLay/codex-sidebar-enhancement) 则让我琢磨起左边那一小方天地，怎样才放得下常用的对话，又看得清谁在等我。

尤其要谢 **Radek Adamec**。早期窗口条里，唤回原窗口的几步代码改编自他的 [AppSwitcherBar](https://github.com/adamecr/AppSwitcherBar)。[改编说明](third_party/AppSwitcherBar/NOTICE.md)和[原作许可](third_party/AppSwitcherBar/LICENSE)随项目一同保留。

窗口找对了，还得寻回原先读到的那一行。[T3 Code](https://github.com/pingdotgg/t3code) 在长消息里记下阅读位置的做法，让我很受启发。[TaroBird](https://github.com/cloveric/tarobird) 提醒我，几份草稿要各自安放，后台有了新消息，也得看看眼前这一页会不会跟着跑。[CodexMonitor](https://github.com/Dimillian/CodexMonitor) 则让我多想了一步。做设计的人折回来，惦记的也许是夹在长篇大论中间的那张图。

至于那间小办公室，灵感来自 [whatsmyagentdoing](https://github.com/Charonyuu/whatsmyagentdoing) 和 [Pixel Office](https://github.com/kseriri/Pixel-Office)。让同一项目的伙伴挨着坐，让忙碌、等候与小憩各有神态，几案之间便有了烟火气。DR 的人物和房间由我们自己用代码绘制。

两地散落的对话，也该有一张同席而坐的目录。感谢 [GPT Vault](https://github.com/hafung/gpt-vault) 给我们的启发，让我想到，借桌面端留下的那一页目录，便能为云端的旧话指一条归路。也感谢 [Google Brotli](https://github.com/google/brotli) 的贡献者。读这一页时，DR 用到了他们的解码器，改动和许可见[随附说明](third_party/Brotli/README.md)。

## 也谢谢肯停下来，写几句话的人

有人说[窗口重名，实在难认](https://github.com/openai/codex/issues/30331)，有人记下[重开对话，竟跳回了旧消息](https://github.com/openai/codex/issues/35431)，还有人盼着[点一个链接，就能回到指定的窗口](https://github.com/openai/codex/issues/29605)。这些看似琐碎的叙述，后来成了我们反复试验的题目。

倘有疏漏，烦请在 **Issues → New issue** 留下项目名和公开链接，容我补上一声迟到的谢谢。若你也有一处用得不顺，一点别出心裁的想法，或一张画到半途的草图，欢迎带来。中文、英文都好，私人的内容请隐去。

---

# Thanks to those who came before us

I started DeskRewind because I wanted to check another AI conversation and come back with the rest of my sentence still in my head. So many people had already shared their tools, their design choices and the things that went wrong. Thank you to the people who built and maintained those projects, wrote the docs, tested them and spoke up about what could be better.

## Finding your way back

- **[OpenAI Codex](https://github.com/openai/codex)** · Thank you for the App Server. It lets us focus on the experience of switching chats while keeping the local agent people know.
- **[AppSwitcherBar](https://github.com/adamecr/AppSwitcherBar)** · Special thanks to Radek Adamec. We adapted the window activation sequence for our original Windows strip. [Adaptation notes](third_party/AppSwitcherBar/NOTICE.md) · [License](third_party/AppSwitcherBar/LICENSE)
- **[ThreadShelf](https://github.com/ReneeGA2020/ThreadShelf)** · Personal labels and colors make a conversation easier to recognize.
- **[WindowMux](https://github.com/scottjreece/WindowMux)** · Color and shortcuts keep a group of windows within reach.
- **[TaskBarRenamer](https://github.com/kwaschny/TaskBarRenamer)** · A useful name on the taskbar can distinguish otherwise identical windows.
- **[Codex Sidebar Enhancement](https://github.com/QingLanLay/codex-sidebar-enhancement)** · Keep frequently used chats and their status in sight.

- **[GPT Vault](https://github.com/hafung/gpt-vault)** showed how the Windows desktop cache could help people find their cloud chats alongside local work. Studio uses its own read-only list reader.
- Thanks to the **[Google Brotli contributors](https://github.com/google/brotli)** for the C# decoder. [Source and changes](third_party/Brotli/README.md) · [MIT license](third_party/Brotli/LICENSE)

## Keeping your place

- **[T3 Code](https://github.com/pingdotgg/t3code)** · Remember the message you were reading and your position within it.
- **[TaroBird](https://github.com/cloveric/tarobird)** · Keep drafts separate and test whether background replies move the reader away from their place.
- **[CodexMonitor](https://github.com/Dimillian/CodexMonitor)** · Think about the path from a workspace to a conversation and back to an image.

## Making work visible

- **[whatsmyagentdoing](https://github.com/Charonyuu/whatsmyagentdoing)** · An office can show which agents are still working at a glance.
- **[Pixel Office](https://github.com/kseriri/Pixel-Office)** · A shared pixel room can make the conversations in one project feel like a team.

These projects shaped our design. The AppSwitcherBar notes above describe the code adaptation. DeskRewind draws its own pixel scenes and characters.

## Thanks for describing the rough edges

Thank you to the people who wrote about [indistinguishable window titles](https://github.com/openai/codex/issues/30331), [returning to an older message](https://github.com/openai/codex/issues/35431) and [choosing which window a link opens](https://github.com/openai/codex/issues/29605). Your reports helped us ask a better question when we test a switch. Can you pick up where you left off?

## I’d love to hear from you

I’d love to hear more perspectives and work with you on DeskRewind. When did switching chats interrupt your train of thought? What would you change? Open **Issues → New issue** in the repository in English or Chinese. A short example, a sketch, a translation or a patch is welcome. Please use fictional names and keep private details out. If I’ve missed a credit, please let me know.
