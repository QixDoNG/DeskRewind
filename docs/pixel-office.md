# Pixel office workshop · 像素办公室共创

![Creative, research, media, coding and writing desks](office.png)

**Can someone tell which task needs them, even with five desks on screen?** Keep the status cues legible. The second worker here holds a question sign and the fourth has finished.

**五个工位并排时，能否一眼看出谁在等你？** 上图第二个工位在举牌，第四个已完成。新摆件要给这些提示留出空间。

## A first sketch / 第一张草图

Open **Issues → New issue → Pixel office contribution**. A sketch or a short description is enough. Show the object at its native resolution and zoomed in if you can. Include your preferred public credit. Only offer work you made or can contribute under this project's MIT license.

在 **Issues → New issue → 像素办公室共创** 里提交[想法或草图](../.github/ISSUE_TEMPLATE/pixel-office.md)。有条件时请同时展示原始像素和放大效果。欢迎注明公开署名。请使用原创或明确可按本项目 MIT 许可贡献的作品。

> Idea / 示例
> A storyboard artist keeps a small flipbook on the desk. Four pages turn while working. The book rests flat when the artist sleeps. The question sign and completion mark stay visible.
> 分镜师桌上放一本翻页小册。工作时翻四帧，休息时合上，给问号牌和完成标记留出空间。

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

Studio 会缓存像素帧，工作动作每 250 毫秒前进一帧，四帧循环。请检查静止姿态和宽窄布局。办公室目前通过代码绘制，提交草图后仍需转成绘图代码。

```powershell
.\build-studio.ps1 -Test -Preview
```

Open `build/studio.png` to see fictional desks. For motion, see [the offline demo](../tests/README.md). / 静态预览在 `build/studio.png`，动作预览见[测试说明](../tests/README.md)。
