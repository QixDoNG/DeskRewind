# DeskRewind 0.1.0 · 快速上手

**Windows 10 / 11，.NET Framework 4.8 或更新版本。** 运行 DeskRewind.exe。无需安装、登录或更改 Codex。程序没有数字签名。只使用自己信任的构建，或从源码自行编译。

## 第一次配对

1. 在官方应用里分别打开两个独立窗口，一个 Chat，一个 Codex。可以让它们保持相同的窗口标题。
2. 切到 Chat 窗口，按 **Ctrl + Alt + Shift + 1**。输入一个短名，例如「城堡配色」，选择 Chat 和喜欢的颜色，保存。
3. 切到 Codex 窗口，按 **Ctrl + Alt + Shift + 2**。取名「城堡场景」，选择 Codex，保存。
4. 在任务条点 **窗组 → 新建窗组**，左边选 1，右边选 2。保存后再点窗组菜单里的这一组，两窗会在任务条所在的屏幕并排。右边是首选输入窗口。此操作会调整位置和大小，不会关闭其他程序。

## 点击提醒，回到原来的对话窗口

假设你在窗口 A 看设计图，窗口 B 里的 Codex 要你回答问题。先把窗口 B 绑定到工位 2，再进行一次关联。

1. 在 B 的目标对话中按 **Ctrl + Alt + L** 复制对话链接。也可使用官方应用里的「复制对话链接」命令。
2. 右键工位 2，选择 **对话提醒…**，粘贴 `codex://threads/…` 链接并保存。一个对话只能关联一个工位。
3. 右键工位 2，选择 **测试提醒**。切回 A，点击右上角带 **DeskRewind** 字样的提醒。程序只尝试唤回 B。也可以直接点带提醒标记的工位。测试提醒只检查窗口关联，无法检验官方日志是否可用。
4. 此后出现「等你回复」或「本轮已完成」时，点 **DeskRewind** 提醒。它不打开链接，不向 A 发送导航指令。B 如果已关闭，请手动打开和重新绑定。官方通知仍按原来的方式工作，点击它仍可能改变当前窗口。

这个实验功能默认关闭。保存关联后，程序会在本机读取 Codex 桌面诊断日志的新增行，识别通知事件。未生成对应记录、日志格式变化或日志不可读时，可能没有提醒。常规窗口切换仍然可用。同一窗口里换了对话，请更新关联。清空链接再保存可取消单个关联，••• 菜单可以关闭全部提醒。窗口失效或程序退出后关联失效。

## 日常使用

| 操作 | 方法 |
| --- | --- |
| 回到原窗口 | 点工位、点像素人物，或用 Ctrl + Alt + 1 至 9。使用键盘上排数字键。 |
| 窗口同名 | 在目标窗口按 Ctrl + Alt + Shift + 工位数字，核对「刚刚选中」。也可以点空工位，从列表按窗口编号手动选。 |
| 改名、换色、改绑、写书签 | 右键工位 → 编辑。短名只出现在 DeskRewind，原应用的标题不变。 |
| 查看书签 | 鼠标停在工位上。书签是手动笔记，例如「第 3 稿，检查城门光线」。 |
| 显示办公室 | 点任务条上的「像素办公室」。空座代表没绑定，亮屏代表窗口已绑定。 |
| 排序、删除 | 右键工位。移动或删除会更新工位编号，删除前会确认。 |
| 增加工位、开关热键、换语言、退出 | 点右上角 •••。默认 5 个，最多 9 个。 |
| 移动、隐藏、找回 | 拖动左上角。点右上角横线隐藏。Ctrl + Alt + 0 或点击托盘图标找回。右键托盘可移回主屏。 |

**边界**　绑定对象是一个真实窗口。若在同一个官方窗口内切换了聊天，需按需要调整短名。每次重启 DeskRewind 后重新绑定窗口，标签、窗组、颜色与手写书签仍保留。不会阻止官方应用自行重新加载，也不会自动恢复官方滚动条。Windows 可能拒绝焦点切换，程序会给出提示。目标应用的最小窗口尺寸也可能影响并排效果。

**数据**　仅在本机 %LOCALAPPDATA%\DeskRewind\workspace.xml 保存设置和手写内容，使用明文，请勿把密钥填入短名或书签。对话编号只在内存中使用。程序不访问聊天数据库，不监控剪贴板，不改官方 Agent、配置或登录。退出程序即可释放快捷键。若需卸载，删除本程序文件即可，设置文件可另行保留或删除。

---

## English

Run DeskRewind.exe on Windows 10 or 11 with .NET Framework 4.8 or later. This build is unsigned. Use **••• → English** to switch the interface language.

1. Open Chat and Codex in separate windows. In each target press **Ctrl + Alt + Shift + 1** or **2**, then confirm a short label, type and color.
2. Click a slot or press **Ctrl + Alt + number** to switch. Right-click to rebind, add a local reading note, or reorder. Hover to see the note.
3. In **Pairs**, save two slots, then choose the saved pair to tile the windows on the strip's monitor. This resizes both windows. The right side gets a focus request.
4. Click **Pixel office** to expand the scene. Drag the header to move. Press **Ctrl + Alt + 0** to hide or restore the strip. The tray menu can recover its position or quit.

**Optional conversation alerts.** In a bound Codex window copy its thread link with **Ctrl + Alt + L**. Right-click the corresponding slot, select **Conversation alerts…**, paste the `codex://threads/…` link and save. Use **Test alert** to check the binding. Click a **DeskRewind** alert or the marked slot to raise that specific window. The original application's notifications keep their existing behavior. Changing chats within a window requires updating its link.

This experimental feature reads new local desktop diagnostic log lines for question and turn-complete events. Missing events or changed formats may prevent alerts. Links are used for identification only and never launched. Clear a link and save to disconnect, or disable all alerts via **•••**. Closing the target or quitting clears its binding.

Bindings refer to windows, not individual tabs. Rebind after restart. Names, notes, preferences and pairs are stored locally as plain text in %LOCALAPPDATA%\DeskRewind\workspace.xml. No automatic scroll restoration, chat history access, network traffic or changes to agent settings. Windows may deny a foreground request. No forced focus retry.
