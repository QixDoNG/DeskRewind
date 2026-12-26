# DeskRewind

[简体中文](README.zh-CN.md) · [Windows quick start](START-HERE.txt) · [Release notes](docs/release.md) · [Contribute](CONTRIBUTING.md) · [Thanks](THANKS.md)

## Switch chats without losing your train of thought.

**Switch seamlessly between loaded Codex chats on Windows. Keep the other tasks in sight while you focus on one.**

A quick check on another task can cost more than a few seconds. Several windows have the same title. An idle chat reloads. When you get back, you’re scrolling through earlier messages to find the line you were reading. Check less often, though, and you can miss a question that’s holding up another task.

DeskRewind keeps up to six local Codex chats open with your existing agent and settings.

- **Pick up where you left off.** Press **Ctrl + 1–6** to return to a loaded chat without reloading its history. Each tab keeps its own draft, selection and reading position.
- **See what needs you.** The live pixel office shows which tasks are running, waiting for your input or done. You can keep writing in one chat and see a question come up in another. Click that desk when you’re ready.

**Enter adds a new line. Ctrl + Enter sends.** Write the whole question in the chat box, including a list of changes or a few paragraphs of context. No need to draft in Notepad to avoid sending halfway through. While a task runs, **Ctrl + Shift + Enter** queues a follow-up.

**[Download for Windows](https://github.com/QixDoNG/DeskRewind/releases/download/v0.6.2-preview/DeskRewind-Studio-0.6.2-windows.zip)** · [0.6.2 public preview](https://github.com/QixDoNG/DeskRewind/releases/tag/v0.6.2-preview) · Windows 10 / 11 · English and Simplified Chinese · [MIT](LICENSE)

**0.6.2 is unsigned.** [Code signing policy](CODE_SIGNING.md) · [Privacy policy](PRIVACY.md)

Choose **中 / EN** in the top left to switch languages without closing any chats. Studio remembers your choice.

![A draft in tab 1 survives a visit to a running animation task and a finished scene review. The user returns and completes the sentence.](docs/switch-en.gif)

*Watch the draft in tab 1 as you visit tabs 3 and 4. The animation uses scripted, fictional chats. [View the full English preview](docs/studio-en.png).*

## Where did that chat go?

The official desktop app can show local Codex conversations and ChatGPT chats together. It’s easy to remember a title without remembering where you started it.

**New in 0.6.2** · [See the two kinds of chats in one sidebar](docs/recents-en.png). Look below the folders in **Projects**, or open **Recent**.

- A **colored bar** opens a local Codex conversation in Studio. The sidebar can pick up new activity without reloading the page you’re reading.
- A **blue cloud ↗** opens that specific ChatGPT conversation in your default browser. Even two chats with identical titles go to their own destinations. All six desks can stay occupied.

[Link cloud titles](STUDIO.md#two-ways-to-pick-up-a-conversation) only if you want them. Studio reads the latest list page cached by the Windows desktop app. Check **Cloud** for its age. Older chats may be missing. Continue in a browser signed in to the same account.

## Find a chat, check its progress and see what you’re about to send

- **A ’90s desktop.** Beveled buttons, a folder tree, numbered color tabs and pixel icons give the [full workspace](docs/studio-en.png) a familiar feel.
- **A compact conversation sidebar.** Each project shows up to five chats at first. Expand the rest, start a chat with the **+** beside the project or press **Ctrl + K** to search by title.
- **A pixel office you can hide.** Desks from the same project sit together under a colored strip with the project name and team size. Workers animate while busy, doze when idle, hold up a question mark when something needs attention and wave with a green check when done. Click a desk to jump to its chat. Hide the office to pause animation and make room for your work. Numbered tabs and shortcuts stay available.

![Five pixel desks. The second worker needs attention, the third is busy and the fourth has finished.](docs/office.png)

**The reasoning effort dial** sits next to the message box. Scroll, click a tick or drag the pointer to choose a level. The dial, indicator light and Send button change color together. At Ultra and above, a quota reminder appears without an extra confirmation step.

![Seven sample dial settings and matching Send button colors.](docs/efforts-en.png)

*The example shows seven settings. Available levels depend on your model.*

## Try it without sending a prompt

1. Install and sign in to Codex on Windows. Studio uses your existing local Codex runtime and requires .NET Framework 4.8.
2. [Download the Windows ZIP](https://github.com/QixDoNG/DeskRewind/releases/download/v0.6.2-preview/DeskRewind-Studio-0.6.2-windows.zip), [verify its checksum](docs/release.md) and extract the whole folder. Open **DeskRewind-Studio.exe**. This preview is unsigned.
3. Pick a conversation from **Recent**. Scroll up and type a few words without sending. Open another chat. Press **Ctrl + 1** to return to the first tab.

First loads, manual refreshes and reopening a closed chat can still take time. Drafts and queued messages stay in memory until you quit. Save important text before closing the app.

## Keep several projects moving

| When you… | In Studio |
| --- | --- |
| Switch between a design brief, code and a review | Use **Ctrl + 1–6**, click a tab or choose a desk. Right-click a tab to change its name and color. |
| Need to answer another task | A worker holds up a sign. Select the in-app request to return to its conversation. Other tabs keep their contents. |
| Think of a follow-up during a run | **Ctrl + Enter** sends it now. **Ctrl + Shift + Enter** queues it for later. Check the selected tab first. |
| Come back tomorrow | **Ctrl + G** opens the [project overview](docs/progress-en.png). Star priorities, write your next action and choose a reminder day. |
| Finish something worth saving | Add it to the [achievement wall](docs/wall-en.png), choose a cover and export a day as a standalone HTML journal. |

Right-click a desk to choose a tool for design, coding, research, writing or media work.

## Before you send

Studio is an independent client for the local Codex app server. It uses your existing account, workspace and permissions. Sending a prompt can run commands, change files and consume quota. Keep one client writing to a conversation at a time. Some integrations depend on the official desktop app. Cloud chat bodies stay outside Studio. [Data and permissions](SECURITY.md)

## Build from source

Run PowerShell in a Windows checkout with .NET Framework 4.8. The offline suite uses synthetic data.

```powershell
.\build-studio.ps1 -Test -Preview
.\build\Studio\DeskRewind-Studio.exe
```

[Build and test guide](tests/README.md) · [Architecture](docs/studio.md) · [Full user guide](STUDIO.md) · [Changelog](CHANGELOG.md)

## Thank you, and an invitation

DeskRewind grew out of two frustrations with multitasking in Codex. Checking on another chat could break my train of thought. Staying in one chat made it hard to tell when another task needed me.

Thank you to everyone who shared their work and wrote about the rough edges. From telling similar windows apart to finding my place in a long reply, I learned from [the projects and people who came before us](THANKS.md).

**I’d love to hear more perspectives and work with you on DeskRewind.** When did a switch break your train of thought? Even “I came back from lunch and the chat jumped to yesterday’s messages” gives us a useful test. Open **Issues → New issue** and use fictional names.

You can also [test a build, edit the docs, translate or send a patch](CONTRIBUTING.md). If you like to draw, a [sketch of a pixel desk](docs/pixel-office.md) is a great place to start.

DeskRewind is independent of OpenAI. The [older window strip](docs/window-strip.md) is a separate tool. Its window activation code includes an [attributed adaptation of AppSwitcherBar](third_party/AppSwitcherBar/NOTICE.md).
