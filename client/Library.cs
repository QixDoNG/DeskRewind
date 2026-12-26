using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskRewind
{
    internal sealed partial class Chat
    {
        internal int SavedCaret=-1,SavedSelection;
        internal double DraftScroll;
    }

    internal sealed partial class Studio
    {
        private bool starting;
        private string savedView="";
        private async Task Connect()
        {
            if(starting||shutting)return;
            // A reconnect without reconciling active turns could duplicate a send.
            if(pipe!=null&&tabs.Count>0){Message(L.T("连接中断，请先复制草稿并重启工作台，再核对历史记录。","Connection lost. Copy your drafts, restart DeskRewind and check chat history before resending."));return;}
            starting=true;B("Refresh").IsEnabled=false;
            LoadFocus(null);
            Ui<StackPanel>("Library").IsEnabled=false;
            Ui<TextBox>("Search").IsEnabled=false;
            try
            {
                if(pipe!=null){
                    var prev=pipe;pipe=null;prev.Dispose();
                    catalog.Clear();recent.Clear();warm.Clear();fragments.Clear();nextIndex=null;progressIndex.Clear();
                    prefs=new ViewState();settings=null;restoreWarning=()=>"";savedView="";RenderLibrary();
                }
                if(!preview)Directory.CreateDirectory(ViewState.Root);
                string exe=Pipe.FindExecutable();
                if(exe==null){Offline(L.State("未发现官方 Codex CLI。请先安装并登录，再点左侧刷新。","Codex CLI not found. Install it and sign in, then refresh the sidebar."));return;}
                var session=new Pipe(exe,preview?Environment.CurrentDirectory:ViewState.Root);
                pipe=session;
                session.Incoming+=packet=>Root.Dispatcher.BeginInvoke(new Action(delegate{
                    if(!shutting&&pipe==session)ProcessEvent(packet);
                }));
                session.Disconnected+=()=>Root.Dispatcher.BeginInvoke(new Action(delegate{
                    if(!shutting&&pipe==session)Offline(L.State("与 Codex 的连接已断开，请先核对任务状态。","Disconnected from Codex. Check your tasks before continuing."));
                }));
                await Api.Begin(session);
                if(shutting)return;
                var auth=await pipe.Call("account/read",new {refreshToken=false});
                var account=auth.M("account");
                loggedIn=account!=null;
                string plan=account.S("planType");
                string identity=account.S("email");
                BindSidebarIdentity(account);
                // Never persist raw account identifiers.
                settings=preview?null:ViewState.PathFor(identity);
                LoadFocus(settings);
                if(settings!=null)
                {
                    try{prefs=ViewState.Load(settings);}
                    catch{settings=null;Message(L.T("未能解密阅读进度。原文件已保留。","Couldn’t unlock your saved reading positions. The original file is intact."));}
                }
                connected=true;
                string accountType=account.S("type");
                accountLabel=()=>accountType=="chatgpt"?"ChatGPT  ·  "+(plan!=""?Char.ToUpperInvariant(plan[0])+plan.Substring(1):L.T("已登录","Signed in")):
                    loggedIn?"Codex  ·  "+accountType:L.T("尚未登录 Codex","Sign in to Codex");
                Txt("Account").Text=accountLabel();
                accountSummary=()=>accountLabel()+L.T("\n当前引擎    ","\nEngine    ")+(exe.EndsWith(@"\app\resources\codex.exe",StringComparison.OrdinalIgnoreCase)?L.T("桌面版内置 Codex","Bundled with the Codex app"):L.T("独立安装的 Codex CLI","Standalone Codex CLI"));
                Ui<System.Windows.Shapes.Ellipse>("LED").Fill=Paint(loggedIn?"#23AC85":"#D98C32");
                Message(loggedIn?L.T("已连接本机 Codex  ·  点击对话读取历史，发送时才接手","Connected to Codex. Open a chat to read it. You’ll be asked before sending."):L.T("仅浏览本机历史。请在官方 CLI 登录后重新启动。","Read-only history. Sign in with the Codex CLI and restart DeskRewind."));
                StartQuota(session,account.S("type"));
                ModelInfo(session);SkillsInfo(session);McpInfo(session);
                var restore=prefs.Tabs.ToArray();var last=prefs.Current;
                if(!await RefreshProjects())throw new IOException("No thread index");
                if(shutting||pipe!=session||active!=null)return;
                // Explicitly pinned views can fall off the most recent page.
                await Task.WhenAll(restore.Take(6).Where(k=>!catalog.ContainsKey(k)).Select(k=>RecoverTab(session,k)));
                if(shutting||pipe!=session||active!=null)return;
                foreach(string key in restore.Take(6)){
                    Chat item;
                    if(catalog.TryGetValue(key,out item)&&!tabs.Contains(item))tabs.Add(item);
                }
                if(tabs.Count<restore.Length){
                    settings=null;
                    restoreWarning=()=>L.T(" 部分旧工位暂不可访问，已暂停保存，保留旧记录。"," Some tabs couldn’t be restored. Saving is paused to keep your previous session intact.");
                }
                starting=false;
                if(tabs.Count>0)Select(tabs.FirstOrDefault(t=>t.Id==last)??tabs[0]);
                else Repaint();
            }
            catch(Exception e){settings=null;Offline(Json.Error(e));if(pipe!=null)pipe.Dispose();}
            finally{
                starting=false;B("Refresh").IsEnabled=true;
                Ui<StackPanel>("Library").IsEnabled=true;
                Ui<TextBox>("Search").IsEnabled=true;
            }
        }
        private async Task RecoverTab(Pipe session,string id)
        {
            try{
                var r=await session.Call("thread/read",new {threadId=id,includeTurns=false},6500);
                var t=r.M("thread");
                if(!shutting&&session==pipe&&t.S("id")==id&&!catalog.ContainsKey(id))
                    catalog[id]=new Chat(id,Json.Title(t)){Folder=t.S("cwd"),ServerProject=t.S("projectId"),Independent=prefs.Independent.ContainsKey(id)};
            }catch{ /* No title-based fallback for an unavailable thread. */ }
        }
        private void Offline(string reason)
        {
            ClearCloudSession();
            connected=false;loggedIn=false;foreach(var x in tabs)PauseQueue(x);
            ClearQuota(L.State("尚未连接","Not connected"));
            Txt("Account").Text=L.T("未连接","Offline");accountSummary=()=>L.Relabel(reason);Txt("Health").Text=L.T("请检查官方 Codex CLI","Check your Codex CLI installation");
            Ui<System.Windows.Shapes.Ellipse>("LED").Fill=Paint("#DA804F");
            Message(reason);Repaint();
        }
        private void Health(){if(connected)Txt("Health").Text=skillsSummary()+"   ·   "+mcpSummary();}
        private async void SkillsInfo(Pipe current)
        {
            try{
                var r=await current.Call("skills/list",new {forceReload=false});
                int count=r.Rows("data").SelectMany(row=>row.Rows("skills")).Count();
                if(pipe==current)skillsSummary=()=>L.Count(count," 项技能","skill");
            }catch{if(pipe==current)skillsSummary=()=>L.T("技能未确认","Skills unavailable");}
            Health();
        }
        private async void McpInfo(Pipe current)
        {
            try{
                var r=await current.Call("mcpServerStatus/list",new {limit=64,detail="toolsAndAuthOnly"},45000);
                int count=r.Rows("data").Count();bool more=r.S("nextCursor")!="";
                if(pipe==current)mcpSummary=()=>more?count+"+"+L.T(" 个 MCP 服务"," MCP servers"):L.Count(count," 个 MCP 服务","MCP server");
            }catch{if(pipe==current)mcpSummary=()=>L.T("MCP 未确认","MCP unavailable");}
            Health();
        }
        private async Task<bool> LoadIndex(bool append)
        {
            int token=++indexGeneration;
            explicitIndexToken=token;
            try{
                var r=await Api.Index(pipe,append?nextIndex:null,Query);
                if(token!=indexGeneration||shutting)return false;
                localIndexPaged=append;
                if(!append)recent.Clear();
                nextIndex=r.S("nextCursor");
                foreach(var item in r.Rows("data"))
                {
                    Chat t=IndexChat(item);
                    if(t!=null&&!recent.Contains(t))recent.Add(t);
                }
                if(Query!=""){
                    string term=Query;
                    foreach(var entry in catalog.Values.Where(x=>prefs.Aliases.ContainsKey(x.Id)))
                        if(Label(entry).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0&&!recent.Contains(entry))recent.Add(entry);
                }
                Repaint();return true;
            }catch(Exception e){if(token==indexGeneration)Message(Json.Error(e));return false;}
            finally{if(explicitIndexToken==token)explicitIndexToken=0;}
        }
        private void Remember(Chat t)
        {
            if(t!=null&&t.Ready&&t.View!=null&&!t.New&&!t.Reading)
                prefs.Anchors[t.Id]=t.View.Anchor();
        }
        private void Persist()
        {
            if(settings==null||preview||starting)return;
            Remember(active);
            prefs.Tabs=tabs.Where(t=>!t.New).Select(t=>t.Id).ToList();
            prefs.Current=active==null||active.New?"":active.Id;
            string summary=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(prefs);
            if(savedView==summary)return;
            try{prefs.Save(settings);savedView=summary;}
            catch{Message(L.T("无法保存本地阅读位置。请检查目录权限。","Couldn’t save your reading position. Check folder permissions."));}
        }
        private bool MakeRoom()
        {
            if(tabs.Count<6)return true;
            var candidate=warm.Concat(tabs).FirstOrDefault(t=>tabs.Contains(t)&&t!=active&&!t.New&&!t.Busy&&!t.HasQueue&&!Pasting(t)&&!t.Reading&&!t.HasDraft&&t.Notice=="");
            if(candidate==null){Message(L.T("六个工位都有任务或草稿。请先收起一个空闲工位。","All six tabs have work in progress or drafts. Close an idle tab first."));return false;}
            tabs.Remove(candidate);return true;
        }
        private readonly List<KeyValuePair<Chat,Transcript.Fragment>> fragments=new List<KeyValuePair<Chat,Transcript.Fragment>>();
        private void Touch(Chat t)
        {
            warm.Remove(t);warm.Add(t);
            while(warm.Count>8)
            {
                var victim=warm.FirstOrDefault(x=>!tabs.Contains(x)&&!x.Busy&&!x.Reading);
                if(victim==null)break;
                if(victim.Ready&&!victim.New&&victim.View!=null){
                    Remember(victim);
                    var slice=victim.View.Excerpt();
                    if(slice!=null){
                        fragments.Add(new KeyValuePair<Chat,Transcript.Fragment>(victim,slice));
                        if(fragments.Count>16)fragments.RemoveAt(0);
                    }
                }
                victim.View=null;victim.Ready=false;victim.More=null;warm.Remove(victim);
            }
            int index=fragments.FindIndex(x=>x.Key==t);
            if(index>=0){
                if(t.View==null&&!t.Ready)t.View=fragments[index].Value.Preview();
                fragments.RemoveAt(index);
            }
        }
        internal void Select(Chat t)
        {
            if(t==null||starting)return;
            var body=Ui<Border>("Body");
            if(!tabs.Contains(t)){if(!MakeRoom())return;tabs.Add(t);}
            CloseProgress();
            if(active!=t)Remember(active);
            if(active!=null){
                active.SavedCaret=Draft.SelectionStart;active.SavedSelection=Draft.SelectionLength;
                active.DraftScroll=Draft.VerticalOffset;
            }
            CloseMentions();active=t;t.Notice="";FollowProject(t);
            Touch(t);
            editing=true;Draft.Text=t.Draft;
            int caret=t.SavedCaret<0?Draft.Text.Length:Math.Min(t.SavedCaret,Draft.Text.Length);
            Draft.Select(caret,Math.Min(t.SavedSelection,Draft.Text.Length-caret));
            Draft.ScrollToVerticalOffset(t.DraftScroll);editing=false;
            if(t.View==null)t.View=new Transcript();
            body.Child=t.View;
            Repaint();
            if(!t.Ready&&!t.Reading&&!t.New&&connected&&!preview)ReadOnSelect(t);
            else Message(t.New?(t.Folder==""?L.T("直接输入即可。首次发送时按标题建文件夹，也可以点「用已有目录」。","Start typing. Your first message creates a folder named after the chat. Or choose Use folder."):L.T("选择的工作目录只用于这个新对话。首次发送会创建 Codex 会话。","This folder applies to this chat only. The first message creates the chat in Codex.")):
                t.Attached?L.T("本机 Codex   ·   草稿仅在本次运行中保留","Local Codex   ·   Drafts stay in memory until you quit"):L.T("已恢复阅读位置   ·   同一对话在多个客户端同时操作可能产生冲突","Reading position restored   ·   Send from one client at a time to avoid conflicts"));
        }
        private async void ReadOnSelect(Chat t){await Read(t,false);}
        private async Task Read(Chat t,bool older)
        {
            if(t.Reading||t.New||t.Busy||!connected)return;
            int rev=++t.Revision;
            string anchor;
            if(t.Ready)anchor=t.View.Anchor();else prefs.Anchors.TryGetValue(t.Id,out anchor);
            string goal=Transcript.AnchorKey(anchor);
            var previous=t.View;
            int previousNav=previous.Navigation;
            var service=pipe;
            t.Reading=true;t.Detail=older?L.State("读取上文…","Loading earlier messages…"):L.State("读取消息…","Loading chat…");
            if(t==active)Message(t.Detail);Header();
            try
            {
                var view=older?t.View:new Transcript();
                if(view.History==null)view.History=new HistoryReader(t.Id,(method,args)=>service.Call(method,args,60000));
                bool published=older;
                int nav=view.Navigation;
                bool serverBusy=false;
                if(t.Unknown){
                    var metadata=await pipe.Call("thread/read",new{threadId=t.Id,includeTurns=false});
                    string status=metadata.M("thread").M("status").S("type");
                    serverBusy=status!="idle"&&status!="notLoaded";
                }
                string cursor=older?t.More:null;
                int depth=0;
                do{
                    var packet=await view.History.Read(cursor);
                    if(t.Revision!=rev||shutting||pipe!=service)return;
                    var r=packet.Raw;
                    ReconcileDelivery(t,r);
                    if(depth==0&&!older)t.External=serverBusy||r.Rows("data").FirstOrDefault().S("status")=="inProgress";
                    if(!older&&depth==0)t.ObserveHistory(packet.Turns.LastOrDefault());
                    view.PrependTurns(packet.Turns,packet);
                    cursor=r.S("nextCursor");depth++;
                    if(!published){
                        bool moved=previous.Navigation!=previousNav;
                        if(moved){anchor=previous.Anchor();goal=Transcript.AnchorKey(anchor);}
                        // A saved excerpt or a visible prior view stays in place
                        // until we can put the same line back underneath it.
                        bool keep=goal!=null&&!view.ContainsKey(goal)&&previous.ContainsKey(goal);
                        if(keep&&depth<6&&cursor!="")continue;
                        if(keep&&moved){
                            t.Detail=L.State("已保留当前位置，点重新读取可重试","Reading position kept. Reload to retry.");
                            return;
                        }
                        view.Restore(anchor);nav=view.Navigation;
                        t.View=view;published=true;
                        if(t==active)Ui<Border>("Body").Child=view;
                    }
                    t.Ready=true;t.More=cursor;
                    if(older||goal==null||view.ContainsKey(goal))break;
                    // Yield to layout and input before fetching another page.
                    await Dispatcher.Yield(DispatcherPriority.Background);
                    if(view.Navigation!=nav){goal=null;break;}
                }while(cursor!=""&&depth<6);
                if(!older)
                {
                    if(!t.External){
                        if(t.Unknown)t.Attached=false;
                        t.Unknown=false;
                    }
                }
                bool pending=Transcript.AnchorKey(view.Anchor())!=null&&!view.ContainsKey(Transcript.AnchorKey(view.Anchor()));
                t.Detail=pending?(cursor!=""?L.State("点「加载上文」继续找回原位","Load earlier messages to find your saved position"):L.State("未找到旧位置，显示最新消息","Saved position unavailable. Showing latest messages.")):t.External?L.State("上次任务可能未结束","The last task may still be running"):"";
                if(t==active)Message(t.External?L.T("检测到未结束的记录。请核对原任务，发送前将确认并行风险。","This chat may still be active elsewhere. Check the task before sending. We’ll ask before you continue."):
                    older?L.T("已加载上文，阅读位置保留。","Earlier messages loaded. You’re still where you left off."):L.T("正在浏览本机历史   ·   首次发送前会确认是否接手","Browsing local history. We’ll ask before you send the first message from here."));
            }
            catch(Exception e){t.Detail=L.State("读取失败，可重试","Couldn’t load. Try again.");if(t==active)Message(Json.Error(e));}
            finally{t.Reading=false;Repaint();}
        }
        private void NewChat()
        {
            if(!connected||starting)return;
            CreateDraft("","");
        }
        private void CreateDraft(string folder,string projectId)
        {
                var project=projects.Find(projectId);
                if(projectId!=""&&(project==null||project.ServerId=="")){
                    Message(L.T("未能确认项目，请先刷新列表。","Refresh the list to verify this project."));return;
                }
                if(!MakeRoom())return;
                var t=new Chat("new-"+Guid.NewGuid().ToString("N"),""){Folder=folder,ParentFolder=DefaultParent,Ready=true,View=new Transcript()};
                t.DraftProject=project;
                t.View.AppendCaption("intro","system",()=>L.T("写下第一个任务，也可以把文件拖到这里。","Write your first message or drop files here."));
                Select(t);Draft.Focus();
        }
        private void Customize(Chat t)
        {
            var menu=new ContextMenu();
            var field=new TextBox{Text=Label(t),Width=210,MaxLength=60,Padding=new Thickness(5)};
            menu.Items.Add(field);
            Action apply=delegate{if(!String.IsNullOrWhiteSpace(field.Text))prefs.Aliases[t.Id]=field.Text.Trim();else prefs.Aliases.Remove(t.Id);if(t.New)t.DraftTitle=field.Text.Trim();menu.IsOpen=false;Repaint();Persist();};
            field.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){apply();e.Handled=true;}};
            var save=new MenuItem{Header=L.T("保存本地短名","Save tab name")};save.Click+=delegate{apply();};menu.Items.Add(save);
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(9,6,9,6)};
            for(int n=0;n<palette.Length;n++){
                int i=n;
                var chip=ButtonFor(i==ColorOf(t)?"✓":"",delegate{prefs.Colors[t.Id]=i;menu.IsOpen=false;Repaint();Persist();});
                chip.Width=27;chip.Height=25;chip.Background=Paint(palette[i]);chip.Foreground=System.Windows.Media.Brushes.White;
                chip.Margin=new Thickness(3);chip.Padding=new Thickness(3,1,3,1);
                row.Children.Add(chip);
            }
            menu.Items.Add(row);AddRoleMenu(menu,t);
            var end=new MenuItem{Header=L.T("回到最新消息","Jump to latest")};end.Click+=delegate{if(t.View!=null)t.View.Bottom();};menu.Items.Add(end);
            var hide=new MenuItem{Header=L.T("收起工位","Close tab"),IsEnabled=!t.Busy&&!t.HasQueue&&!t.Reading&&!Pasting(t)};
            hide.Click+=delegate{
                if(t.Busy||t.HasQueue||t.Reading||Pasting(t))return;
                if(t.HasDraft&&MessageBox.Show(window,L.T("收起将丢弃这份未发送的草稿。确定吗？","Closing this tab discards the unsent draft. Close it anyway?"),L.T("收起工位","Close tab"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                t.Draft="";t.Mentions.Clear();ClearAttachment(t);tabs.Remove(t);
                if(t==active){Remember(t);active=null;if(tabs.Any())Select(tabs.Last());else Welcome();}
                if(t.New){warm.Remove(t);prefs.Colors.Remove(t.Id);prefs.Roles.Remove(t.Id);prefs.LocalTeams.Remove(t.Id);prefs.Aliases.Remove(t.Id);}
                Repaint();Persist();
            };
            menu.Items.Add(hide);menu.IsOpen=true;
        }
    }
}
