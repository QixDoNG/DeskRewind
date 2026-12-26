# DeskRewind Studio 0.6.2 · 使用指南

**切换对话，思路不断。** Studio 把已载入的本机 Codex 对话留在单独的工位里。每个工位有自己的阅读位置和输入框。首次打开历史时仍然需要读取。

[English guide](#english-guide)

## 一眼认出对话在哪儿

「项目」下方和「最近」都能看到按时间排好的对话。**彩色竖条**是本机 Codex 工位，**蓝色云朵 ↗** 是 ChatGPT 网页入口。哪怕标题一模一样，点云朵也会按对话编号去找原文。浏览器请登录同一账号。留在桌上的草稿、工位与阅读位置都不动。

- **第一次关联**　先在 Windows 官方桌面端查看最近列表。点左下角「云端」→「用两条对话链接关联账号…」，从同一账号的 ChatGPT 网页地址栏复制两条仍在最近一页的私人对话地址，每行一条。选你自己的对话，请勿选共享项目，也不需要生成分享链接。已关联可略过。
- **刚开的对话怎么还没来？**　留意左下角的缓存时间。Studio 切回来会检查，使用中约每 30 秒、退到后台约每两分钟再看一遍。超过半小时会标「旧缓存」。官方桌面端何时把新列表写到这台电脑上，没有固定间隔。可先去桌面端查看最近列表，再点「云端」→「刷新本机和云端目录」。
- **需要重新核对时**　先确认账号和工作区，再用两条最近的私人链接重新关联。换号、缓存清空、原先核对过的对话只剩一条或全部翻出首页时，云端标题可能暂时隐去。点「隐藏云端并解除关联」可随时关掉这一项，不会删掉原对话。
- **只看最近一页**　Studio 只读电脑里已缓存的目录，不主动请求云端历史。按标题搜索也只涵盖这一页的云端条目。Windows 加密保存账号和对话编号的摘要以及缓存时间，标题只留在内存里。共享电脑上，请分别使用自己的 Windows 账户。

## 从哪儿接着做

- **刚才读到哪儿了？** 切回最近看过的长对话时，Studio 会尽量先铺开手边那一段，再往前找原来那一行。你一动滚轮，它就把位置留给你。更早的内容可点「加载上文」。历史图片点开再读，工具细节收在工作记录里。
- **哪张桌子在等我？** 小盾牌表示系统正在审核，问号才是有事等你答复。红叉表示这一轮没做完，绿勾表示这一轮结束。点提醒回到原工位。项目推进了多少、哪一笔值得收入成就墙，仍由你定。
- **刚才那条发出去了吗？** 如果断线时没收到回执，先在原工位点「重新读取」。核对之前，该工位的队列会停下来。若排队时选的模型或思考强度已经不可用，先保存输入框里的草稿，腾出输入框，再点队列中的「编辑」。
- **想请 Skydive 搭把手？** 左上角，紧挨着 Dot。点它会请求 Windows 打开官方应用。首次设置和授权都在那边完成。当前对话、文件和目录不会随你带过去。
- **项目太多？** 点项目列表刷新键旁的「⊟」一次收起所有项目。标题边上仍能看到星标和待处理数量。

## 随时换一种语言

点左上角的 **中 / EN**，选「简体中文」或 **English**，当即生效。选「跟随 Windows」时，中文系统显示简体中文，其余系统显示英文。工作台记得你的选择。正在跑的任务照常进行，对话、手记、草稿都保留原文。模型用哪种语言回答，仍由你和它约定。

## 下载与启动

1. 准备好 Windows 10 或 11、.NET Framework 4.8 和已登录的 Codex。工作台优先使用官方桌面版自带的 Codex 引擎，也支持独立安装的 Codex CLI。
2. 本版免安装包名为 **DeskRewind-Studio-0.6.2-windows.zip**。名称含 source 的压缩包供开发者使用。当前预览版未签名，请核对下载来源和 SHA-256。无法确认来源时先不要运行。
3. 完整解压到自己的文件夹，双击 **DeskRewind-Studio.exe**。左上角应显示 **v0.6.2**。不需要运行安装脚本或注册计划任务。
4. 在「最近」点开两条对话。在第一条里向上滚动并写半句话，再按 Ctrl + 2 和 Ctrl + 1。可以先这样体验切换，全程无需发消息。

## 更新或移除

Studio 一次只运行一个实例。升级前先等任务结束、检查队列，把未发送的草稿复制到别处，退出旧窗口。将新版本解压到单独的文件夹，运行其中的程序。如果任务栏仍启动旧版，请重新固定新程序。手动启用过每日兼容检查的用户需要核对计划任务指向的程序位置。

移除时先正常退出。如果曾自行注册每日兼容检查，请先停用该任务。删除解压目录不会清除本机偏好、项目笔记、成就或官方对话。项目记录保存在本机用户目录下，换一台电脑时不能只靠复制程序带走。

## 项目总览

点左侧「新建对话」下方的 **项目总览**，或按 **Ctrl + G**。这里会列出已识别的 Codex 项目和你手动加入的目录。之前暂停的项目保持隐藏。按 Esc 返回上一级。

- 点项目旁的 ☆ 提高优先级，再点 ★ 取消。可同时标记多个项目。点「只看优先」可专注于这些项目。
- 点「移出」隐藏项目并暂停提醒。用「管理项目」搜索并恢复。移出只影响 DR，项目文件、官方对话、进展和成就都会保留。
- 点「更新进度」写下进展和下一步，也可以选提醒日期。只有你修改进展才会更新推进日期。新对话和助手回复都不会自动算成项目进度。
- 优先项目排在前面，同一优先级按提醒日排序。到期后侧栏显示「待推进」数量，点「明天再看」可推迟一天。提醒只在 DR 内显示。

## 成就墙与每日手记

1. 点项目旁的「＋ 成就」，或在「成就墙」点「＋ 记成就」。选择项目、日期，写下成就标题。可以手动带入当前进展、补充说明或关联一份本机作品。
2. 点顶栏「★ 成就墙」按日期回顾。PNG、JPEG、BMP、GIF 和 TIFF 会保存缩略图，其他支持的文件显示奖杯。点「打开作品」访问原文件，文件移动后可点「编辑」重新关联。移除成就只移除这条记录和缩略图。
3. 在每天的卡片中点 ☆ 设为主图，当天首项会排在手记开头。点日期旁的「导出当天手记」，选择 HTML 保存位置。导出的网页可离线查看，包含当天所有收录内容与缩略图，不写入原始文件路径。导出文件没有加密，请自行决定是否分享。

项目笔记和成就按可识别的 Codex 账户分别保存在本机，通过 Windows 当前用户加密。DR 不会自动收录成果、创建定时任务或改写官方项目。

## 查看对话状态

在「项目总览」右上角点「对话状态」可看任务、草稿和对话星标。点项目的「相关对话」只看该项目。对话星标与项目优先级分开保存。

- 按项目查看已载入的对话，优先显示需要处理和正在做的任务。点「进行中」「待处理」「草稿」「★ 星标对话」可筛选，按 Ctrl + K 搜项目或对话名。草稿仅显示状态。
- 点中间的进展查看最近回复摘录和本次运行收到的实际计划步骤。历史对话按需读取最近一轮，不会自动接手或发送消息。点标题或「打开」才进入对话。
- 点左侧 ☆ 标记重要对话。已识别账户的星标保存在本机，不改官方项目。新对话首次发送前的星标和草稿一样，退出后不会保留。
- 清单以当前工位、已加载的对话和最近 100 条本机索引为起点。点「读取项目对话」或「加载更早对话」补充记录。组内通常先列五条，点「展开全部」看其余对话。
- 「本轮完成」只表示 Codex 已结束这一轮。实时状态来自本工作台，其他客户端的任务需核实。清单不会替你设定目标或推算项目百分比。

## 退出前找回草稿和任务

关闭窗口时，如果还有任务、待处理请求、排队消息、草稿或正在添加的附件，DR 会列出受影响的工位。编号、颜色与顶部标签对应。每行显示对话标题和项目，鼠标停在行上可查看完整名称。空格、换行、仅填写的新对话标题或只附上的文件也会标明。

- 点击某一行的「查看」会取消退出，切回对应对话。不会发送、停止或批准任务。
- 点「返回工作台」、按 Esc 或关闭提示框，留在原对话。弹窗打开时，正在执行的任务和队列照常推进，列表自动更新。
- 点「仍然退出」才会断开连接。正在执行的任务可能中止，未发送的草稿和队列不会保存。没有待处理内容时直接退出。

## 查看工作过程

任务进行时，左侧带细线的小字是进度，灰色短行是已执行的操作。成功结束后，点最终回答上方的「工作过程」展开，再点一次收起。服务提供耗时时会显示时长。没有过程记录时不显示空按钮。

重新打开对话和加载上文时，已完成的过程默认收起。中途补充的消息、需要处理的提示和明确标记的回答始终可见，前后的过程可以分别展开。失败或中断的任务保留现场。旧记录缺少阶段标记时，DR 会保留最后一段有效回复。

浏览器操作结束的控制指令会从回复里隐藏。自己的输入和代码示例保持原样。折叠只影响本机显示，原始对话、接续方式和模型设置不变。

## 每日兼容检查

点左下角额度框下面的「兼容检查」可看最近报告，右边的刷新按钮可以随时复查。检查完成后颜色会自动更新，工作时不会弹窗。报告也保存在 `%LOCALAPPDATA%\DeskRewind\Compatibility\report.txt`。

- **绿色 · 兼容正常**　本机检查通过，所查公开接口也未发现差异。即使 Codex CLI 先行发布了新版，也可以照常工作。版本号和公告留在报告里。
- **黄色 · 需要复核**　公开版接口有变化。升级 Codex 前，先点开报告看看牵涉哪些功能。
- **红色 · 兼容异常**　本机缺少所需接口，或实际连接、索引、项目列表等测试未通过。请先暂停受影响的操作，按报告复查。
- **灰色**　还没有完整的当次结果。上次报告已过期或检查未完成时，点右侧刷新按钮即可复查。
- 本机检查会在临时目录中建两个共用文件夹的测试项目，核对项目归属，不发送消息。另查正式版和预览版的部分接口及字段。预览版的变化只写入报告，不会单独改变指示灯。公开协议不含全部实验功能。账号权限、模型可用性和浏览器登录状态需要另行验证。检查不会自动安装或回退版本。

启用每日检查后，当前用户登录 Windows 约一分钟后由任务计划程序运行。每天 09:00 另有一次补查，适用于长期开机。当天成功且版本未变化时沿用结果。断网时隔半小时重试，最多两次。任务不唤醒电脑或打开主窗口。可在 Windows 任务计划程序中找到以 DeskRewind-Compatibility- 开头的任务并停用。仅复制程序不会自动注册任务。

## 直接开始对话

点 **新建对话** 或空工位，就能动笔。想好这段话该放在哪儿，再点输入框上方的 **项目**。初始值是「独立对话」。选好项目后，旁边会列出工作目录。项目有几个目录，就从中挑一个。首次发送前随时可以改选，标题、正文和附件都会留在原处。

- 列表里找不到想要的项目，先看看「更多 Codex 项目」，也可以点「刷新项目列表」。遇到同名项目，按路径和编号区分。只选工作目录不会把对话加入项目。

- **标题** 可留空。输入标题后，Studio 用它作为本地短名和新文件夹名。留空时取首条消息开头，只发图片用「图片对话」，只发文件或混合附件用「文件对话」。文件夹名会缩短并替换 Windows 不允许的字符，重名时加 (2)、(3) 等编号。敏感内容建议先填一个中性标题。发送后改本地短名不会移动或重命名文件夹。
- **新建到** 显示上级目录，初始位置是 `%LOCALAPPDATA%\DeskRewind\Chats`。点路径更换这一次的位置，再点「设为默认」供以后使用。能保存账号偏好时，重启后仍会使用该目录。每个草稿记住自己的选择。若选择同步目录，请留意文件名和内容的同步范围。
- **用已有目录** 或 Ctrl + O 让当前草稿直接使用已有目录。项目旁的 ＋ 也优先直接使用项目目录。上述两种方式不会再建一层同名文件夹。
- 确认发送后，标题旁的按钮变为 **打开文件夹**。工作目录只指定起点，权限和审批继续由本机 Codex 管理。

## 使用已登录的 Chrome

点击输入区 **Chrome ▾**，选择「在本工位引用 @Chrome」。Studio 会先核对官方插件，再把引用放进输入框。需要访问已登录页面时，可先让它核对连接和所选账号。能看到插件或工具仅说明清单可见，能否控制浏览器还取决于当前任务、[官方扩展](https://learn.chatgpt.com/docs/chrome-extension)和权限。

如果当前任务收到浏览器服务不可用的错误，Chrome 按钮会显示黄色感叹号提示。这个错误发生在浏览器连接阶段，无法据此判断网站是否登录。提示仅供当前工位参考，下一轮开始时会清除。

若插件连不上，空闲工位可用同一菜单[在官方打开](https://learn.chatgpt.com/docs/reference/commands)。已有对话按 ID 打开，新草稿会另建官方对话。已选的工作目录可随链接传递，请在官方窗口核对项目，尤其是多个项目共用目录时。选「复制」会替换系统剪贴板，请在官方输入框粘贴并核对 @Chrome、目录和文字。附件、队列、模型和本地标题不会一起转移。两边请勿同时发送。官方任务结束后回本页点「重新读取」。

## 两个发送按钮

| 操作 | 正在执行时 | 空闲时 |
| --- | --- | --- |
| **发送** · Ctrl + Enter | 把文字或附件立即补充到本工位正在执行的任务，沿用本轮模型与强度。 | 发送新一轮。 |
| **排队** · Ctrl + Shift + Enter | 将问题放入左侧浅灰按钮对应的等待列表，记住所选的下一轮模型和强度。 | 没有等待项时为灰色。 |

- 想改变当前任务的方向，用右下角「发送」。已完成的操作不会被撤销。若任务刚结束，补充未获确认，先核对记录再决定是否重发。
- 每个工位单独排队。上一轮成功后依次自动发送，切换到别的工位后仍会发送并使用额度。队列条可查看、暂停、继续或移除未发送的问题。停止、失败、断线和需要处理的请求会暂停相应队列。退出前检查所有工位，未发队列和草稿只存于本次运行。
- 「停止」和「处理请求」在对话标题右侧。回车换行。

## 把文件带进对话

在资源管理器中选好文件，拖进右侧对话区即可。也可以按 **Ctrl + C**，回到输入框按 **Ctrl + V**，或点 **＋ 文件** 多选。可以分几次添加，文字和附件都留在当前工位，等你按发送或排队。

- 附件排在输入框上方。悬停看完整路径，点 **×** 只移除这一项。同一路径只保留一份，不同目录的同名文件可同时添加。
- PNG、JPEG、WebP 会作为图片发送。PDF、表格、设计源文件、音视频等以本机路径引用，路径会出现在消息里。Codex 能否读取取决于本机权限及可用工具。请先把邮件、网页等来源的附件保存为本机文件，文件夹和网络路径不支持。
- 排队时保留文件路径。任务结束前请把原件留在原处。发送前若有文件找不到，草稿会保留，排队消息会暂停。恢复原路径后可继续队列。
- 直接粘贴的截图会暂存为 PNG，每张限 12 MiB、1200 万像素、单边 8192 像素。移除、任务结束或正常退出时清理临时截图，异常退出可能有残留。DR 不会移走或删除选中的原件。

## 用 @ 引用

在输入框打 @ 或全角 ＠，也可点击「@」。输入关键词筛选，方向键上下移动，Enter 或 Tab 插入，Esc 关闭。普通邮箱地址不会触发菜单。

文件和目录按当前工位的工作目录查找。选中后插入带引号的路径，发送前可编辑，不自动上传文件。截图请用 Ctrl + V。技能、应用和插件按本机 Codex 返回的可用清单显示，调用仍受登录、项目配置和权限限制。点击刷新可重读清单。选中后支持发送、补充和排队。

## 项目与工位

- 左侧「项目」先列 Codex 项目，再列按目录归在一起的对话，最后是最近对话。点文件夹展开，点对话切换，点右边的 ＋ 在这个项目开新对话。多个工作目录会先让你选一个。每组先显示五条，点「展开全部」查看其余对话，点「收起」恢复五条。项目名旁的数字是已加载总数。点「最近」按时间浏览，搜索涵盖本机对话和已关联的云端首页标题，清空后返回原视图。
- 没有项目归属的对话，如果工作文件夹是 new-chat 等默认名称，或直接位于日期目录（如 2026-12-19）下，侧栏会直接显示对话标题。已识别的项目、手动归属和项目根目录仍优先。点一次标题即可打开。点独立工位上方的色带，可在侧栏定位它。Ctrl + O 依旧打开原工作文件夹。
- 无论从项目旁的 ＋ 新建，还是在输入框上方选项目，首次发送前都会核对项目名称、编号和工作目录。核对通过后将项目编号随新对话交给 Codex。编号含糊、项目已变动或目录不一致时会保留草稿。此时先刷新左侧项目，必要时在官方新建后从这里接续。
- 「按目录显示」和「本机分组」仅影响显示。已有对话按原对话编号接续，不给旧对话补写项目。若项目或目录在排队后改变，队列会暂停，请撤回消息并检查目标。
- 在官方改动项目后，点左侧刷新重新读取项目资料，回到原对话点「重新读取」核对最新消息。两端可同时打开，避免同时向同一条对话发送。
- 选中对话后，点标题旁的 **打开文件夹**，或按 **Ctrl + O** 打开当前工作目录。悬停看路径。支持 Windows 盘符目录。失效路径不会自动创建文件夹。
- 同项目的工位并排，团队色带显示项目名和当前打开的人数。点击色带回到该项目。右键色带选「清空小组工位」只收起这组空闲工位，保留对话历史，跳过有任务、草稿、排队消息或提醒的工位。右键办公室或编号标签，在「工位工具」选择设计、开发、写作、研究、影音或通用。默认按标题、短名和文件夹名匹配。工具只是视觉标记，Codex 能力不变。工作时有动画和沙漏，空闲时打盹，有请求或失败时举问号牌，成功后举手和亮绿勾。收起办公室或最小化窗口会暂停动画。
- 左上角 **Dot ↗** 从浏览器进入[官方 Dot](https://chatgpt.com/dots)。是否需要登录或设置取决于浏览器里的 ChatGPT 账号。不会传入当前聊天或项目路径。

## 思考与额度

- **思考强度**　从左侧选中一条对话，或新建对话。旋钮在输入框左侧，欢迎页不显示。鼠标悬停滚动一格、点刻度、拖动指针或聚焦后按方向键。点圆心或档位名查看完整列表及英文参数，可选「恢复默认强度」。不同模型的档位由官方服务提供。旋钮数字是当前模型中的档位序号。数字越大，亮起的格数越多。没有明确档位时显示短横线。不同模型可选档数不同。
- **发送前提醒**　旋钮刻度、小指示灯和发送键使用同一档位颜色。选到极致或更高档位时，输入框出现彩色描边，右下角常驻三角形额度提醒。极致用暗琥珀色，持续用陶土红。空闲时发送键也显示档名。提醒不拦截点击和快捷键。任务进行中，色彩和「下轮」提示表示下一轮的设置，立即补充仍沿用当前任务的强度。排队键保持浅灰，队列中的色块表示各条消息入队时保存的强度。
- **下轮强度**　正在执行的任务保持原强度。调整从下次发送开始生效，按对话和模型分别记忆到退出为止。高强度可能增加用时和额度消耗。
- **剩余额度**　左下角显示当前账号剩余百分比、重置时间和上次更新时间。时间使用电脑所在时区。点刷新箭头可重读，点标题查看服务提供的其他额度或积分。启动后自动读取，通常每五分钟更新，收到额度变化或一轮结束后也会更新。只展示实际返回的周期，可能只有一条。若提示刷新失败，显示的仍是上次结果。
- **像素办公室**　每个工位有自己的边界，底部色条标记当前对话。点击工位或上方标签切换。窗口变宽时墙面和背景随之延展，人物等比显示。

## 连接与发送

1. 按上方说明启动。自行编译时打开构建目录中的 **DeskRewind-Studio.exe**。不需要打开旧任务条，也不用给每个对话保留一个官方窗口。
2. 等待左下角显示登录类型。点这里可看本机服务报告的配置、技能与 MCP 数量。未发现登录时，先在官方 CLI 登录再重启。程序中不用粘贴任何密钥。
3. 从左侧选对话。「最近」首批列出 40 条本机 Codex 历史，可以搜索或加载更多。选中的对话自动出现在上方，编号、颜色与像素座位一一对应。
4. 再选另一条对话，试着来回切换。拖动滚动条读到中间，原先看到的位置会随对话保留。长对话先取最近五轮，点「加载上文」继续。想看最新消息，点右上方「•••」→「回到最新消息」。
5. 创建新任务时点「新建对话」，按需填写标题或更换目录。写入消息，可用「＋ 文件」添加本机文件。
6. 查看输入区下方的模型名和左侧思考强度。默认沿用本机配置中受支持的档位，其他模型初次选择时使用其推荐强度。若出现橙色的「请选择模型」，请点它选择清单中的可用模型。调整不会改写官方全局配置。
7. 点发送。首次发送时请核对目录、模型与任务名。发送会使用你的 Codex 额度和本机权限，可能执行命令或修改文件。

## 保护工作现场

**Studio 可以与官方 Codex 同时打开。** 两边写入同一对话或文件可能造成冲突、重复操作和额外消耗。检测到历史里有未结束的任务时，Studio 会让你决定是否接受本次风险。服务报告已有活动任务或上次发送结果不明时，先核对并重新读取。Studio 不会操作另一客户端的任务。

| 需要做什么 | 操作 |
| --- | --- |
| 切换工位 | 点编号标签、对应像素座位，或在本窗口按 Ctrl + 1 到 6、Ctrl + Tab。Ctrl + K 搜索。 |
| 改名与换色 | 右键编号标签，或点「•••」。只影响 Studio 中的显示。 |
| 保持整洁 | 从「•••」收起工位，不删除官方历史。六个位置已满时，自动让出最近最少使用的空闲席。运行中、未处理提醒或有草稿的工位保留。 |
| 同时写几份草稿 | 各工位分开保留。Enter 换行，Ctrl + Enter 发送。退出前请自行保存重要草稿。 |
| 等待回复时去看另一条 | 新消息归入原对话。点上方提醒回到对应工位。收到审批时先核对命令、目录或改动，再决定。 |
| 打开文件 | 回复中的本地文件引用和 Markdown 文件链接会显示真实文件名。单击可用 Windows 默认应用打开 PDF、常用文档、图片和影音。右键可打开所在文件夹或复制完整路径。程序、脚本及其他类型只打开所在文件夹。仅支持本机固定磁盘上的普通文件，网络位置和部分同步盘文件不支持。打开之前请核对文件名，悬停可查看完整路径。历史回复同样支持。 |
| 阅读图片 | 点击支持的本地图片旁的预览按钮。适应窗口、100%、200% 可切换。支持固定磁盘上的普通 PNG/JPEG，最大 12 MiB、1200 万像素、单边 8192 像素。链接、网络路径及部分同步盘文件不支持。 |
| 隐藏场景 | 点「收起办公室」。标签仍可切换。 |
| 状态不明 | 先到原客户端检查是否仍在执行，点「重新读取」核对记录，避免重复发送。断线后请先复制草稿，再重启。 |

## 这版的范围

- 本机 Codex 对话通过官方 App Server 读取。ChatGPT 云端只显示最近一页标题，正文在浏览器中查看。官方窗口的实时控制、官方系统通知跳转、桌面专属工具和所有插件的完整兼容尚未接入。Studio 的提醒在自己的工作台内显示，只跟踪由它处理的任务。
- 适合文字、基础 Markdown、代码和本机图片。长消息超过 64,000 字符的部分暂不展示，历史附件可能只显示「附图」。工具操作会合并为摘要。官方原记录不变。
- 阅读位置依赖稳定的消息编号。重启后会按需载入至多六页寻找原位置，超出时手动加载上文。官方窗口里的阅读进度不受影响。
- 可识别登录邮箱时，Windows 当前用户加密保存工位、短名、颜色、工具外观、项目显示偏好和阅读位置，位于 `%LOCALAPPDATA%\DeskRewind\Studio`。Studio 不另存聊天正文或草稿。退出会断开本次服务，执行中的工作可能中止。删除程序不会删除官方记录。
- 本项目为独立开源客户端，目前使用实验性接口。暂不建议卸载官方应用或 CLI。

## English guide

### Two ways to pick up a conversation

In **Projects**, scroll past the folders to **Recents**, or switch to **Recent**. A colored bar takes you to a local Codex desk. A blue cloud and arrow open that exact chat in your default browser. Use the same ChatGPT account there. Even if two chats have the same title, your open tabs, drafts and reading positions stay put.

**To link a desktop account**, open Recents in the Windows desktop app, then choose **Cloud → Link with two private chat URLs…** in Studio. In your browser, open two of your own recent chats from that first page and copy their address bar URLs, one per line. Skip shared project chats. There’s no need to create a share link. Skip this step if you're already linked.

**Missing a new chat?** Check the cache time under the usage meter. Studio checks when you return, about every 30 seconds while active and every two minutes in the background. The time shows when the official desktop app cached the list. After 30 minutes it reads **Older cache**. Visit Recents there, then choose **Cloud → Refresh both lists**. Studio can’t force a fresh download.

**Check account** means Studio needs more evidence before showing titles. Confirm the account and workspace. If fewer than two of the originally confirmed chats remain on the latest page, link again using two newer chats. Choose **Hide cloud chats and unlink** to turn this off. Your original chats stay in place.

Only the most recent cached page is available for cloud title search. Studio keeps cloud titles in memory. Windows protects saved account and chat ID fingerprints and the cache timestamp under your user profile. Use separate Windows accounts on a shared PC.

### Find your way around

- **Back to your place.** Studio can show a recent excerpt while it checks the conversation. Scroll to take over. Select **Earlier** for older turns, or click a picture or work log to load details.
- **A desk needs you.** A shield means a review is under way. A question mark means it's your turn to respond. Select the alert to go straight to that desk. A green check marks one finished turn. You decide what belongs on the achievement wall.
- **Lost the connection mid-send?** Select **Reload** in that chat and check the history before sending again. The queue waits if delivery is uncertain. If a model or effort setting is no longer available, save any draft, clear the composer and select **Edit** on the paused message.
- **Skydive** sits next to **Dot**. It opens the official app through Windows. Finish setup there. Studio leaves your conversation, attachments and folder behind.
- **Tidy the sidebar.** Select **⊟** next to Refresh to collapse all projects. Stars and pending counts stay visible.

### Get started

You’ll need Windows 10 or 11, .NET Framework 4.8 and a signed-in local Codex installation. Studio can use the runtime that ships with Codex Desktop or a standalone Codex CLI. Check the source and checksum before running this unsigned preview. Extract the entire Windows ZIP to its own folder and open **DeskRewind-Studio.exe**.

Choose **中 / EN** next to the version number in the upper left. Select **English**, **简体中文** or **Use Windows language**. Studio remembers your choice on this PC. The Windows setting uses Simplified Chinese on Chinese-language systems and English elsewhere. You can switch mid-task. The language menu changes Studio’s controls and messages. Your chats, project names, drafts and Codex preferences stay as you left them.

### Pick up where you left off

Open a chat from **Recent**. Scroll up, start a sentence, then open another chat. Press **Ctrl + 1** to return to the first tab. You can keep up to six chats open. Your draft and reading position stay with each tab. The first time you open a conversation, Studio still needs to read its history.

- Press **Ctrl + K** to find a chat. Expand a project to see its first five chats. Use **Show all** for the rest.
- Select **New chat** to get straight to writing. Give the chat a title if you want to name its folder. Use **Ctrl + O** to open the current folder.
- Click a desk in the pixel office to go to its chat. A question mark means someone needs your input. **Hide office** pauses the animation and frees up space.
- Choose **Overview** or press **Ctrl + G**. Star a project to move it up, record progress in your own words and set a reminder. **Gallery** collects the entries you choose. Pick a cover and export a day’s work as an HTML journal.

### Send now or come back to it

**Enter** adds a line. **Ctrl + V** pastes files or a screenshot. Choose a model and use the **Effort** dial to see the levels that model supports. The Send button matches the dial. Check the tab, folder, account and permissions before sending. A request can spend quota, run commands or change files.

| What you want to do | Button | Keyboard |
| --- | --- | --- |
| Start a task | Send | Ctrl + Enter |
| Change course while it’s running | Steer | Ctrl + Enter |
| Give Codex a follow-up after the task succeeds | Queue | Ctrl + Shift + Enter |

Changing effort during a task affects the next turn. The current turn keeps its original setting. In-app alerts take you back to the chat that needs attention. Some browser tools depend on the official host. Official desktop notifications still belong to the desktop app. Continue cloud chats in your browser.

### Attach files to a chat

Drop one or more files anywhere in the conversation pane. You can also copy them in File Explorer and press **Ctrl + V** in the message box, or choose **+ Files**. Hover over a file for its full path. Click **×** to remove it from the draft.

PNG, JPEG and WebP files go to Codex as images. Other files appear in the message as local paths, so Codex needs permission and the right tools to read them. Save web or email attachments to a local drive first. Folders and network paths are skipped.

You can send files now, steer a running task or queue them. Leave the originals in place until the task finishes. If a file disappears before delivery, Studio keeps the draft or pauses the queue. Removing an attachment leaves the original file intact.

### Check Codex compatibility

Select **Codex** below the usage meter to read the report. The refresh button runs a new check.

- **Compatible** (green) means the local tests passed and the public API checks found no gaps. You can keep working even if the report lists a newer Codex CLI.
- **Review needed** (amber) means the published API has changed. Check which features are affected before upgrading Codex.
- **Compatibility issue** (red) means a local API requirement or connection test failed. Pause the affected task and review the report.
- A gray light means a current result is pending or incomplete. Use Refresh to retry.

The local check uses two test projects that share a folder in a disposable profile. Changes in CLI previews appear in the report without affecting the light. Checks use no personal chats. They don't test your account, send messages or install updates.

### Before you quit or upgrade

Avoid sending to the same chat from two clients. Let active work finish, check your queue and copy any important drafts before closing Studio. Unsent text and queued messages stay in memory only. In the exit review, choose **Review** to go back to the relevant chat. Close the older version before opening the new one.
