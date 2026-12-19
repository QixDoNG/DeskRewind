# 致谢 · Thanks to those who came before us

做 DeskRewind 的起点，是我想在几条 AI 对话之间来回走，回来时还记得自己那句话写到了哪里。一路上，许多前辈把作品、设计取舍和遇到的问题分享出来，让我少走了很多弯路。谢谢你们，也谢谢每一位维护项目、写文档、做测试和认真提意见的人。

I started DeskRewind because I wanted to check another AI conversation and come back with the rest of my sentence still in my head. So many people had already shared their tools, their design choices and the things that went wrong. Thank you to the people who built and maintained those projects, wrote the docs, tested them and spoke up about what could be better.

## 先找到对话，再回到原处 · Finding your way back

- **[OpenAI Codex](https://github.com/openai/codex)** · 感谢 Codex 团队和社区。App Server 让我们能保留熟悉的本机 Agent，专心打磨对话切换。Thank you for the App Server. It lets us focus on the experience of switching chats while keeping the local agent people know.
- **[AppSwitcherBar](https://github.com/adamecr/AppSwitcherBar)** · 特别感谢 Radek Adamec。DeskRewind 早期窗口条的窗口激活步骤改编自他的代码。Special thanks to Radek Adamec. We adapted the window activation sequence for our original Windows strip. [改编说明与出处 / Adaptation notes](third_party/AppSwitcherBar/NOTICE.md) · [MIT 许可 / License](third_party/AppSwitcherBar/LICENSE)
- **[ThreadShelf](https://github.com/ReneeGA2020/ThreadShelf)** · 给对话加上自己熟悉的名字和颜色。Personal labels and colors make a conversation easier to recognize.
- **[WindowMux](https://github.com/scottjreece/WindowMux)** · 用颜色和快捷键把一组窗口放在手边。Color and shortcuts keep a group of windows within reach.
- **[TaskBarRenamer](https://github.com/kwaschny/TaskBarRenamer)** · 从任务栏上的一个好名字开始，分清看起来一样的窗口。A useful name on the taskbar can distinguish otherwise identical windows.
- **[Codex 侧栏增强 / Codex Sidebar Enhancement](https://github.com/QingLanLay/codex-sidebar-enhancement)** · 让常用对话和任务状态一眼可见。Keep frequently used chats and their status in sight.

## 回来还能接着写 · Keeping your place

- **[T3 Code](https://github.com/pingdotgg/t3code)** · 记住读到哪条消息，甚至读到了消息里的哪一行。Remember the message you were reading and your position within it.
- **[TaroBird](https://github.com/cloveric/tarobird)** · 分开保留每份草稿，也提醒我们测试后台收到新回复时，阅读位置会不会跳动。Keep drafts separate and test whether background replies move the reader away from their place.
- **[CodexMonitor](https://github.com/Dimillian/CodexMonitor)** · 从工作区切到对话，再回到正在看的图片。Think about the path from a workspace to a conversation and back to an image.

## 让进度看得见 · Making work visible

- **[whatsmyagentdoing](https://github.com/Charonyuu/whatsmyagentdoing)** · 从办公室里一眼看出哪些任务还在进行。An office can show which agents are still working at a glance.
- **[Pixel Office](https://github.com/kseriri/Pixel-Office)** · 让同一个项目里的会话像一个团队，共用一间像素办公室。A shared pixel room can make the conversations in one project feel like a team.

以上是我们一路参考的作品和设计。窗口条的代码改编范围见上方说明。DeskRewind 的像素场景和角色由项目自己的绘图代码生成。

These projects shaped our design. The AppSwitcherBar notes above describe the code adaptation. DeskRewind draws its own pixel scenes and characters.

## 谢谢把问题讲清楚的人 · Thanks for describing the rough edges

也感谢在 Codex 社区记录[窗口标题难以区分](https://github.com/openai/codex/issues/30331)、[重新打开后跳回旧消息](https://github.com/openai/codex/issues/35431)和[希望链接能打开指定窗口](https://github.com/openai/codex/issues/29605)的朋友。你们让我们知道，测试一次切换时，还得看看人回来后能不能接着做刚才的事。

Thank you to the people who wrote about [indistinguishable window titles](https://github.com/openai/codex/issues/30331), [returning to an older message](https://github.com/openai/codex/issues/35431) and [choosing which window a link opens](https://github.com/openai/codex/issues/29605). Your reports helped us ask a better question when we test a switch. Can you pick up where you left off?

## 想听听你的意见 · I’d love to hear from you

我希望有更多人来提意见，也来一起做 DeskRewind。哪一次切换打断了你的思路？你会怎么改？欢迎在项目的 **Issues → New issue** 里用中文或英文告诉我。一个例子、一张草图、一段翻译或一份代码改动，都很欢迎。请用虚构名称代替私人内容。如果这里漏掉了谁，也请提醒我补上。

I’d love to hear more perspectives and work with you on DeskRewind. When did switching chats interrupt your train of thought? What would you change? Open **Issues → New issue** in the repository in English or Chinese. A short example, a sketch, a translation or a patch is welcome. Please use fictional names and keep private details out. If I’ve missed a credit, please let me know.
