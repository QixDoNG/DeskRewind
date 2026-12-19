# Contributing to DeskRewind · 参与 DeskRewind

English and Chinese are both welcome. You can help by describing one interruption, trying a build or sketching a desk. / 欢迎用中文或英文参与。描述一次思路被打断的经历、试用一个版本，或者画一件桌面工具，都能帮上忙。

New here? A translation, a clearer instruction or a different opinion about the workflow is welcome. If we missed a source in [our thanks](THANKS.md), please tell us the project name and share a public link in a new issue or pull request.

第一次参与，欢迎从翻译一句话、改一条说明，或说说你会怎么做开始。如果[致谢名单](THANKS.md)漏了谁，欢迎在 Issue 或 PR 里补充项目名和公开链接。

## Pick an issue template / 选择反馈入口

Use **Issues → New issue** in the repository. Each link below previews the questions. / 在仓库的 **Issues → New issue** 中选择模板。下方链接可提前查看问题。

| Template / 模板 | Most useful detail / 最有用的线索 |
| --- | --- |
| [Slow switches or lost position / 切换卡顿](.github/ISSUE_TEMPLATE/switching.md) | First load, return to an open tab or after idle? / 首次加载、切回已开工位，还是闲置后切回？ |
| [Compatibility / 兼容性](.github/ISSUE_TEMPLATE/compatibility.md) | Windows version, runtime source, where it stopped. / Windows 版本、引擎来源、出错步骤。 |
| [Other bug / 其他缺陷](.github/ISSUE_TEMPLATE/bug.md) | A short reproduction with sample data. / 用虚构数据写出最短复现步骤。 |
| [Feature idea / 功能建议](.github/ISSUE_TEMPLATE/feature.md) | What were you trying to finish? / 你原本想完成什么？ |
| [Pixel office / 像素办公室](.github/ISSUE_TEMPLATE/pixel-office.md) | A sketch, role, animation or prop. / 草图、角色、动作或摆件。 |

**A useful example** · “I left a draft in tab A, switched to B, then came back after lunch. A showed a message several screens earlier. An immediate switch worked.” An estimate is enough. Please use fictional titles and avoid private screenshots, real account details, folder names, session logs and keys. For a possible security problem, follow [SECURITY.md](SECURITY.md).

**示例** · 「我在 A 留了草稿，切到 B。午饭后回来，A 跳到了前面好几屏。马上切换则正常。」大致描述即可。请隐去真实窗口标题、目录和账号，不要附私聊截图、日志或密钥。安全问题请先阅读[安全说明](SECURITY.md)。

## Artwork / 美术共创

![Five desks showing different roles and states](docs/office.png)

The [pixel office guide](docs/pixel-office.md) includes a sketch brief, drawing coordinates and a preview command. / [像素办公室指南](docs/pixel-office.md)提供草图示例、绘制坐标和预览方法。只提想法也欢迎，无需配置开发环境。

## Code / 代码

1. Make a focused change on a branch. Explain what the user sees. / 在分支里聚焦一个问题，说明用户能看到的改变。
2. Run the Studio suite below. Use fictional data. A switch-related change should check both the active tab and the draft and reading anchor you return to. / 运行下面的测试。修改切换逻辑时，核对目标工位和返回时的草稿与阅读位置。
3. Include the checks you ran and gaps in the pull request. Preserve notices and avoid private data. / 在 PR 中说明测试过什么、哪些尚未验证。保留来源说明，勿提交私人数据。

```powershell
.\build-studio.ps1 -Test -Preview
```

Studio targets C# 5 and .NET Framework 4.8. Use [the test guide](tests/README.md) for package checks and the separate legacy window strip. Offline tests must never send a real prompt or take desktop focus. / Studio 使用 C# 5 和 .NET Framework 4.8。打包检查和旧窗口条测试见[测试说明](tests/README.md)。离线测试不要发送真实消息或抢占前台。
