# DeskRewind 0.1 · Window strip / 旧版窗口条

[Current Studio / 当前工作台](../README.md)

## Earlier release · 0.1 window strip

The instructions below apply only to the separate original window strip. Studio does not require it.

**Name the window. Keep the conversation.** A portable Windows strip for people who work across several identical-looking AI windows.

[简体中文](../README.zh-CN.md) · [Quick start](../QUICKSTART.md) · [Contributing](../CONTRIBUTING.md) · [License](../LICENSE)

![DeskRewind showing five labeled windows in a sunset pixel office with example data](../docs/deskrewind.png)

The preview above was rendered by the program with fictional data. Each seat corresponds to one open window. Click a seat or its label to return to that window. Turn off the illustration whenever you want more room.

## Try it

Use Windows 10 or 11 with .NET Framework 4.8 or later. No administrator access or sign-in is required. Build from the source below or unpack the portable package. Launch **DeskRewind.exe**. These preview binaries are unsigned. Select **••• → English** for English controls.

1. In the first window press **Ctrl + Alt + Shift + 1**. Name it, choose a color and select Chat.
2. Repeat with **2** in a separate Codex window. This works even if both windows have the same title.
3. Click either seat, or use **Ctrl + Alt + 1** and **Ctrl + Alt + 2**. Select **Pairs → Save a pair** and choose the saved entry to place the two windows side by side.

Use the top row of number keys. Right-click a seat to rebind it, move it, or add a reading note. Press **Ctrl + Alt + 0** to toggle the strip. The tray menu can recover an off-screen bar. Check the **•••** menu for hotkey collisions or to switch shortcuts off.

## Return to the right window when a question arrives

In a bound Codex window copy the thread link with **Ctrl + Alt + L**. Right-click its seat, select **Conversation alerts…**, paste the link and save. Try **Test alert**. Clicking a **DeskRewind** banner requests the original window. An expired binding cannot trigger navigation in another chat.

Alerts are experimental and off by default. Enabling them checks new local desktop diagnostic log lines for question and turn-complete events. Format changes and missing events can prevent alerts. Original application notifications retain their original behavior. See the [quick start](../QUICKSTART.md) for setup and removal.

## Boundaries

- DeskRewind is an independent window manager. It works with the official application and other regular desktop windows. It has no access to the agent, chat database, account or permissions. The window types are labels, and the lit seats show bindings, not inferred model activity.
- Bindings are live window identities. Switching to another conversation inside one window will not change its alias. After a restart, bind each slot again. When Windows denies a foreground request, DeskRewind reports it and stops.
- The local workspace file contains your labels, colors, layout, pairs, preferences and manual notes. It contains no automatic copies of other window titles. Full details are in [SECURITY.md](../SECURITY.md).
- Pairing resizes two regular windows. Minimum sizes, always-on-top layers and elevated windows can affect placement. Reading notes do not override native reloads or restore the official scroll position.

## Build and test

Use Windows PowerShell or PowerShell 7 from a local checkout.

```powershell
.\build.ps1 -Test -Preview
.\build\DeskRewind\DeskRewind.exe
```

The script uses the .NET Framework compiler already on Windows. It needs no package restore. The standalone binary embeds both license texts and the third-party provenance note. The script also creates an unpacked portable folder at `build/DeskRewind` and a sample image at `build/preview.png`.

The [test guide](../tests/README.md) distinguishes native geometry, foreground permission and visual rendering. [Architecture](../docs/architecture.md) covers window identity, the pixel renderer and potential reading-position extensions.

## Credit

DeskRewind is independent of OpenAI. [AppSwitcherBar](https://github.com/adamecr/AppSwitcherBar) by Radek Adamec provided the activation sequence adapted for this project. See [the adaptation notes](../third_party/AppSwitcherBar/NOTICE.md) and [upstream MIT license](../third_party/AppSwitcherBar/LICENSE). All office art is drawn from original code. DeskRewind is [MIT licensed](../LICENSE).

---

## 早期版本 0.1 · 窗口任务条

下文只适用于独立的旧版窗口任务条。Studio 可以单独使用。

**五个窗口都叫 ChatGPT，也能一眼找回画城堡的那一个。**

[English](../README.md) · [快速上手](../QUICKSTART.md) · [贡献说明](../CONTRIBUTING.md) · [MIT 许可](../LICENSE)

![程序以虚构工位数据绘制的像素办公室](../docs/deskrewind.png)

DeskRewind 是 Windows 上的独立任务条。它给已经打开的窗口分配短名、编号和颜色。点工位或按快捷键，回到原来的窗口。设计时可以关掉办公室，只留一条紧凑的切换栏。

## 两个窗口就可以试

1. 双击 **DeskRewind.exe**。默认显示 5 个空位，最多可以用 9 个。
2. 在 Chat 窗口按 **Ctrl + Alt + Shift + 1**，短名写「城堡配色」。在另一个 Codex 窗口按 **Ctrl + Alt + Shift + 2**，短名写「城堡场景」。
3. 按 **Ctrl + Alt + 1** 或 **2** 切换。点「窗组 → 新建窗组」，保存这两个工位。再点保存的窗组，两个窗口会在任务条所在的屏幕左右并排。

右键可以改名、换色、移动、写手动阅读书签。鼠标停在工位上就能看到书签。拖动左上角可以移动任务条。按 **Ctrl + Alt + 0** 隐藏或找回，托盘图标也能操作。热键冲突时，可从 ••• 菜单查看并关闭快捷键。

## 需要你回复时，回到原窗

在已绑定的 Codex 对话按 **Ctrl + Alt + L**，右键对应工位 → **对话提醒…** → 粘贴保存。用 **测试提醒** 试一下。点带 **DeskRewind** 字样的提醒会请求切到原窗口。失效时不打开链接，也不会在其他窗口里打开该对话。

此功能默认关闭。开启后只在本机检查桌面诊断日志新增行中的提问和完成事件。依赖当前日志格式，可能漏报。官方弹窗仍有自己的点击行为。切换同一窗口内的对话后，需要更新关联。详见[快速上手](../QUICKSTART.md)。

## 使用边界

- 首版按窗口管理工位，不访问聊天数据库。两个独立官方窗口可同时显示。同一窗口内换对话时，标签需自行更新。重启应用后重新绑定，名字和窗组会保留。
- 亮屏表示已绑定窗口。手动书签可以写「刚看到第 3 张图」，不会自动干预官方对话滚动。Windows 有权拒绝切换焦点，此时程序会提示。
- 不需要登录、管理员权限、联网或修改 Agent 设置。设置和手写书签只存本机明文，详见[数据说明](../SECURITY.md)。

## 从源码编译

使用 Windows 10 或 11 和 .NET Framework 4.8 以上版本。运行 PowerShell 命令即可调用系统编译器，无需额外安装 SDK 或第三方包。

```powershell
.\build.ps1 -Test -Preview
.\build\DeskRewind\DeskRewind.exe
```

[测试说明](../tests/README.md) · [设计与扩展](../docs/architecture.md) · [版本记录](../CHANGELOG.md)

这是独立社区项目，与 OpenAI 无隶属关系。窗口激活步骤移植自 Radek Adamec 的 AppSwitcherBar，保留[上游出处](../third_party/AppSwitcherBar/NOTICE.md)和[许可](../third_party/AppSwitcherBar/LICENSE)。像素场景和图标由项目代码原创绘制。
