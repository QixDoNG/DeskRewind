# Pixel office workshop · 像素办公室共创

![Creative, research, media, coding and writing desks](office.png)

**Can someone tell which task needs them, even with five desks on screen?** Keep the status cues legible. The second worker here holds a question sign and the fourth has finished.

**先看看这一排小人。谁在等你拿主意，谁已经交了卷？** 从左数，第二位高举问号牌，第四位头顶亮着绿勾。桌上再热闹，也请给这两处留点空。

## A first sketch / 第一张草图

Open **Issues → New issue → Pixel office contribution**. A sketch or a short description is enough. Show the object at its native resolution and zoomed in if you can. Include your preferred public credit. Only offer work you made or can contribute under this project's MIT license.

有了主意，去 **Issues → New issue → 像素办公室共创** [贴一张草图](../.github/ISSUE_TEMPLATE/pixel-office.md)，或用几句话讲给我们听。方便的话，原尺寸、放大图各来一张，再留个你愿意公开的署名。请只提交自己的原创，或你有权按本项目 MIT 许可分享的作品。

> Idea / 示例
> A storyboard artist keeps a small flipbook on the desk. Four pages turn while working. The book rests flat when the artist sleeps. The question sign and completion mark stay visible.
>
> 比方说，给分镜师搁一本手翻书。四帧画一只燕子，从纸上振翅欲飞。主人一打盹，书页合拢，燕子也歇了。记得给头顶的问号牌和绿勾让个位。

## Find the renderer / 找到绘制代码

In [src/StudioArt.cs](../src/StudioArt.cs), search for the following functions. / 在代码中搜索这些函数。

| Function | Role / 用途 |
| --- | --- |
| `Room.Office` | Builds a room 66 logical pixels high. Width varies. / 房间高 66 个逻辑像素，宽度随窗口变化。 |
| `Equipment` | Tools for `art`, `research`, `media`, `writing` and `code`. / 根据任务绘制不同工具。 |
| `Worker`, `Sleep`, `Placard`, `Signal` | Worker poses and status cues. / 人物姿态、睡眠、举牌和完成提示。 |
| `R(x, y, w, h, rgb)` | Draws a rectangle, clipped to the room. / 绘制矩形，自动裁切到房间范围。 |

Try a tiny pencil cup in a spare space inside `Equipment`. The local `x` is the equipment anchor. Adjust the offsets after previewing the role. / 可以先试画一个小笔筒。这里的 `x` 是工具的定位点，请看预览后调整偏移量。

```csharp
R(x + 7, 36, 1, 7, 0xffbe42);
R(x + 9, 35, 1, 8, 0xe8866f);
R(x + 5, 40, 7, 7, Ink);
R(x + 6, 41, 5, 5, 0x4db0a6);
R(x + 6, 41, 5, 1, Cream);
```

Studio caches pixel frames. The busy loop uses four frames and advances every 250 ms. Keep the shapes readable at rest, avoid covering signs and check narrow and wide layouts. There is no runtime image import for office props. Sketches are references for integrating art in code.

工作时，四帧画面轮流播放，每帧停留四分之一秒。程序会把画好的帧缓存起来。请把窗口拉宽、收窄，再让小人停下来，看看摆件还认不认得出。办公室里的物件都由代码绘制，草图交来后还要据此编写绘图代码。

```powershell
.\build-studio.ps1 -Test -Preview
```

Open `build/studio.png` to see fictional desks. For motion, see [the offline demo](../tests/README.md). / 静态预览在 `build/studio.png`，动作预览见[测试说明](../tests/README.md)。
