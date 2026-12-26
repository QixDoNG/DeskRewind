using System.Windows;

namespace DeskRewind
{
    internal sealed partial class Studio
    {
        // Only controls bound to these WPF resource keys update. Never walk user text.
        private void ApplyShellLanguage()
        {
            var strings=Root.Resources;
            System.Windows.Documents.TextElement.SetFontFamily(Root,new System.Windows.Media.FontFamily(
                L.T("Microsoft YaHei UI, Segoe UI","Segoe UI, Microsoft YaHei UI")));
            Root.Language=System.Windows.Markup.XmlLanguage.GetLanguage(L.Culture.Name);
            strings["UI.SkydiveTip"]=L.T("打开官方 Skydive。只唤起窗口，不传递对话和文件。","Open Skydive in ChatGPT. No chat text or files are shared.");
            strings["UI.CollapseTip"]=L.T("收起全部项目，保留当前工位","Collapse all projects. Your tabs stay open.");
            strings["UI.DotToolTip"]=L.T("打开 Dot 快问","Ask Dot in your browser");
            strings["UI.NewContent"]=L.T("＋  新建对话","+  New chat");
            strings["UI.NewToolTip"]=L.T("直接开始，发送前可选项目或独立对话","Start writing, then choose a project before sending");
            strings["UI.ProgressButtonToolTip"]=L.T("查看项目、提醒和成就墙    Ctrl + G","View projects, reminders and the gallery    Ctrl + G");
            strings["UI.ProgressButtonAccessibleName"]=L.T("项目总览","Overview");
            strings["UI.OverviewLabelText"]=L.T("项目总览","Overview");
            strings["UI.HintText"]=L.T("搜索对话    Ctrl + K","Find a chat    Ctrl + K");
            strings["UI.RefreshToolTip"]=L.T("重新加载项目和对话","Reload projects and chats");
            strings["UI.ProjectsContent"]=L.T("项目","Projects");
            strings["UI.RecentsContent"]=L.T("最近","Recent");
            strings["UI.QuotaRefreshToolTip"]=L.T("刷新剩余额度","Refresh quota");
            strings["UI.QuotaDetailsContent"]=L.T("剩余额度   ›","Quota left   ›");
            strings["UI.QuotaDetailsToolTip"]=L.T("查看各额度窗口、重置时间与积分","View limits, reset times and credits");
            strings["UI.QuotaStampText"]=L.T("等待读取","Waiting for usage data");
            strings["UI.CompatibilityRefreshToolTip"]=L.T("立即复查官方更新和本机兼容性","Check Codex updates and compatibility now");
            strings["UI.CheckCaptionText"]=L.T("兼容检查","Codex");
            strings["UI.CompatibilityLabelText"]=L.T("尚未检查","Not checked yet");
            strings["UI.AccountText"]=L.T("正在连接本机 Codex","Connecting to Codex");
            strings["UI.HealthText"]=L.T("读取本机配置…","Loading local settings…");
            strings["UI.OpenFolderAccessibleName"]=L.T("打开工作文件夹","Open working folder");
            strings["UI.FolderActionText"]=L.T("打开文件夹","Folder");
            strings["UI.OfficeContent"]=L.T("像素办公室","Office");
            strings["UI.OlderContent"]=L.T("加载上文","Earlier");
            strings["UI.StopContent"]=L.T("停止","Stop");
            strings["UI.SyncContent"]=L.T("重新读取","Reload");
            strings["UI.SyncToolTip"]=L.T("重新从本机读取对话","Reload chat from this PC");
            strings["UI.CustomizeToolTip"]=L.T("工位名称、颜色或收起","Rename, recolor or close this tab");
            strings["UI.HeadlineText"]=L.T("我的工作台","Workspace");
            strings["UI.ContextText"]=L.T("本机 Codex","Local Codex");
            strings["UI.DraftProjectLabel"]=L.T("项目","Project");
            strings["UI.TitleLabelText"]=L.T("标题","Title");
            strings["UI.TitleHintText"]=L.T("选填，默认用首句","Optional");
            strings["UI.DraftTitleAccessibleName"]=L.T("本地标题（选填）","Local title (optional)");
            strings["UI.DraftTitleToolTip"]=L.T("设置对话的本地标题，新建的文件夹也会采用这个名称。","Name this chat on your PC. A new folder will use the same name.");
            strings["UI.PathLabelText"]=L.T("新建到","Create in");
            strings["UI.SaveParentContent"]=L.T("设为默认","Set default");
            strings["UI.EffortTitleText"]=L.T("思考强度","Effort");
            strings["UI.EffortChoiceContent"]=L.T("自动  ▾","Auto  ▾");
            strings["UI.SubmitContent"]=L.T("发送   ↑","Send   ↑");
            strings["UI.EnqueueContent"]=L.T("排队","Queue");
            strings["UI.EnqueueToolTip"]=L.T("当前任务成功后发送    Ctrl + Shift + Enter","Send after the task finishes successfully    Ctrl + Shift + Enter");
            strings["UI.MentionToolTip"]=L.T("引用文件、技能、应用或插件","Mention a file, skill, app or plugin");
            strings["UI.ChromeToolTip"]=L.T("引用已安装的 Chrome 插件，或在官方客户端继续","Use the installed Chrome plugin or continue in the Codex app");
            strings["UI.AttachContent"]=L.T("＋ 文件","+ Files");
            strings["UI.AttachToolTip"]=L.T("可多选文件，也可拖入或按 Ctrl + V 粘贴文件和截图","Choose multiple files, drop them here or paste files and screenshots with Ctrl + V");
            strings["UI.ModelsContent"]=L.T("跟随本机  ⌄","Local default  ⌄");
            strings["UI.ComposerNoteText"]=L.T("Ctrl + Enter 发送","Ctrl + Enter to send");
            strings["UI.PlaceholderText"]=L.T("给 Codex 发消息…    @ 引用    拖入文件或 Ctrl + V 粘贴","Message Codex…    @ Mention    Drop files or press Ctrl + V");
            strings["UI.FooterText"]=L.T("正在连接…","Connecting…");
            strings["UI.ProgressBackContent"]=L.T("返回工作台  Esc","Back   Esc");
            strings["UI.OverviewSectionText"]=L.T("工程总览","Overview");
            strings["UI.ProgressModeContent"]=L.T("对话状态","Chats");
            strings["UI.WallButtonContent"]=L.T("★ 成就墙","★ Gallery");
            strings["UI.ProgressTitleText"]=L.T("/   项目进度","/   Projects");
            strings["UI.ChooseProjectContent"]=L.T("管理项目","Manage");
            strings["UI.PriorityOnlyContent"]=L.T("只看优先","Starred");
            strings["UI.SearchLabelText"]=L.T("查找项目","Search");
            strings["UI.FocusSearchAccessibleName"]=L.T("按项目名称或目录查找","Find a project or folder");
            strings["UI.ProgressRefreshContent"]=L.T("刷新","Refresh");
            strings["UI.ProgressRefreshToolTip"]=L.T("刷新本机对话索引","Reload the local chat index");
            strings["UI.ProgressClearToolTip"]=L.T("清空筛选","Clear");
            strings["UI.ProgressHintText"]=L.T("搜项目或对话","Find a project or chat");
            strings["UI.ProgressSearchAccessibleName"]=L.T("搜项目或对话","Find a project or chat");
            strings["UI.ProgressMoreContent"]=L.T("加载更早对话","Earlier chats");
            strings["UI.ActivityNameText"]=L.T("对话 / 最近更新","Chat / Last update");
            strings["UI.ActivityNoteText"]=L.T("最近进展","Latest activity");
            strings["UI.ActivityStateText"]=L.T("任务状态","Status");
        }
    }
}
