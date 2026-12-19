# 来，添一把椅子

带几句意见，带半张草图，或是带着一肚子的「这里明明可以做得更好」，都请坐下来聊聊。

*English guide below.*

## 说说当时的情形

一句「切换有点慢」，我知道该往哪儿看。要是还能多讲两句，就更好了。

> 「我在一号工位写了一半，切到二号，立刻切回来，好好的。中午出去吃了顿饭，回来再切，竟往前跳了好几屏。草稿倒是还在。」

有了后半段，我就知道，得让它也歇上一顿饭的工夫，再试一次。

到 [Issues](https://github.com/QixDoNG/DeskRewind/issues/new/choose) 选个合适的题目，中文、英文都欢迎。记不清究竟等了几秒，估个大概就行。

| 想聊的事 | 可以从这里说起 |
| --- | --- |
| [切换卡顿、跳页](.github/ISSUE_TEMPLATE/switching.md) | 第一次打开就慢，还是搁久了再切回来才慢？ |
| [安装和兼容](.github/ISSUE_TEMPLATE/compatibility.md) | 用哪个版本的 Windows？Codex 是怎么装的？卡在哪一步？ |
| [别的毛病](.github/ISSUE_TEMPLATE/bug.md) | 换一段虚构对话，照着哪几步还能碰上？ |
| [添个新用法](.github/ISSUE_TEMPLATE/feature.md) | 你原本想做什么？如今得绕多少路？ |
| [给工位添件摆设](.github/ISSUE_TEMPLATE/pixel-office.md) | 哪位小人的桌上，还少了一样什么？ |

请把人名、对话标题和目录换成化名，私聊截图、账号、日志与密钥留在自己手里。涉及安全隐患，请先读[安全说明](SECURITY.md)。

## 喜欢画画，或是爱咬文嚼字

画一只笔筒，勾一盏台灯，三言两语描摹一间理想中的小屋，都好。[像素办公室指南](docs/pixel-office.md)里备了例图，交草图无须写代码。

哪句中文读着拗口，哪处翻译走了味，也请直言。[致谢](THANKS.md)若有遗漏，烦请附上项目名和公开链接。

## 愿意写几行代码

1. 另开一个分支，一次改一件事。说说改完以后，坐在屏幕前的人会发现什么变化。
2. 请用虚构对话运行下面的离线测试。若改动了切换逻辑，记得走个来回。去时看工位对不对，回来时看草稿还在不在，书签夹没夹错页。
3. 提交 PR 时写明试过什么、哪些地方还没把握。请保留原作署名和许可，别把私人资料夹进来。

```powershell
.\build-studio.ps1 -Test -Preview
```

Studio 使用 C# 5 和 .NET Framework 4.8。打包和旧窗口条的验证方法见[测试说明](tests/README.md)。离线测试不可发送真实消息，也请别让测试窗口跳到前台。

---

# Contributing to DeskRewind

English and Chinese are both welcome. You can help by describing one interruption, trying a build or sketching a desk.

New here? A translation, a clearer instruction or a different opinion about the workflow is welcome. If we missed a source in [our thanks](THANKS.md), please tell us the project name and share a public link in a new issue or pull request.

## Pick an issue template

Use **Issues → New issue** in the repository. Each link below previews the questions.

| Template | Most useful detail |
| --- | --- |
| [Slow switches or lost position](.github/ISSUE_TEMPLATE/switching.md) | First load, return to an open tab or after idle? |
| [Compatibility](.github/ISSUE_TEMPLATE/compatibility.md) | Windows version, runtime source, where it stopped. |
| [Other bug](.github/ISSUE_TEMPLATE/bug.md) | A short reproduction with sample data. |
| [Feature idea](.github/ISSUE_TEMPLATE/feature.md) | What were you trying to finish? |
| [Pixel office](.github/ISSUE_TEMPLATE/pixel-office.md) | A sketch, role, animation or prop. |

**A useful example** · “I left a draft in tab A, switched to B, then came back after lunch. A showed a message several screens earlier. An immediate switch worked.” An estimate is enough. Please use fictional titles and avoid private screenshots, real account details, folder names, session logs and keys. For a possible security problem, follow [SECURITY.md](SECURITY.md).

## Artwork

![Five desks showing different roles and states](docs/office.png)

The [pixel office guide](docs/pixel-office.md) includes a sketch brief, drawing coordinates and a preview command.

## Code

1. Make a focused change on a branch. Explain what the user sees.
2. Run the Studio suite below. Use fictional data. A switch-related change should check both the active tab and the draft and reading anchor you return to.
3. Include the checks you ran and gaps in the pull request. Preserve notices and avoid private data.

```powershell
.\build-studio.ps1 -Test -Preview
```

Studio targets C# 5 and .NET Framework 4.8. Use [the test guide](tests/README.md) for package checks and the separate legacy window strip. Offline tests must never send a real prompt or take desktop focus.
